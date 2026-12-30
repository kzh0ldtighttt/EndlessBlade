"""GLB의 UV 텍셀마다 메시 위치·법선을 구해 직교 투영 그림으로 보여 주는 공용 함수(metal_pass.py가 씀).

  python Tools/GlbTextures/metal_map.py <a.glb> <out.png> [--views front,back,left,right,top,bottom] [--px 700] [--mat 0] [--box x0,x1,y0,y1,z0,z1]
      색 텍스처를 그대로 입힌 직교 그림에 glTF 좌표 눈금(m)을 그린다. 쇠 부위의 좌표 상자를 잴 때 쓴다.
"""
import io, os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_textures as gt
from split_dye import accessor


def bake(doc, bin_, prim, size):
    """텍셀 → (위치 HxWx3, 법선 HxWx3, 덮임 HxW). UV가 겹치면 나중 삼각형."""
    P, N, T = (accessor(doc, bin_, prim["attributes"][k]).astype(float) for k in ("POSITION", "NORMAL", "TEXCOORD_0"))
    tri = accessor(doc, bin_, prim["indices"]).reshape(-1, 3).astype(int)
    pos, nor, cov = np.zeros((size, size, 3)), np.zeros((size, size, 3)), np.zeros((size, size), bool)
    for t in tri:
        uv = T[t] * size - 0.5
        lo, hi = np.floor(uv.min(0)).astype(int), np.ceil(uv.max(0)).astype(int)
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        a, b, c = uv; det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9: continue
        w1 = ((gx - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (gy - a[1])) / det
        w2 = ((b[0] - a[0]) * (gy - a[1]) - (gx - a[0]) * (b[1] - a[1])) / det
        w = np.stack([1 - w1 - w2, w1, w2], -1); inside = (w > -0.02).all(-1)
        x, y, w = gx[inside] % size, gy[inside] % size, w[inside]
        pos[y, x], nor[y, x], cov[y, x] = w @ P[t], w @ N[t], True
    return pos, nor, cov


def texture(doc, bin_, ref):
    return np.asarray(Image.open(io.BytesIO(gt.image_bytes(doc, bin_, doc["textures"][ref["index"]]["source"]))).convert("RGB"))


# 시점: (가로축, 가로 부호, 세로축, 깊이축, 깊이 부호)
VIEWS = {"front": (0, 1, 1, 2, 1), "back": (0, -1, 1, 2, -1), "right": (2, -1, 1, 0, 1), "left": (2, 1, 1, 0, -1), "top": (0, 1, 2, 1, 1), "bottom": (0, 1, 2, 1, -1)}


def project(pos, nor, cov, rgb, view, px, box=None):
    h, hs, v, d, ds = VIEWS[view]
    vs = -1 if view == "top" else 1
    ok = cov & (nor[..., d] * ds > 0.02)
    if box: 
        for i in range(3): ok = ok & (pos[..., i] >= box[2 * i]) & (pos[..., i] <= box[2 * i + 1])
    p, c = pos[ok], rgb[ok]
    if not len(p): return Image.new("RGB", (px, px), "white")
    lo, hi = p.min(0), p.max(0); k = (px - 60) / max(hi[h] - lo[h], hi[v] - lo[v])
    X = lambda a: 45 + (a - lo[h] if hs > 0 else hi[h] - a) * k
    Y = lambda a: 15 + (hi[v] - a if vs > 0 else a - lo[v]) * k
    order = np.argsort(p[:, d] * ds)
    a = np.full((px, px, 3), 255, np.uint8)
    x, y = X(p[order, h]).astype(int), Y(p[order, v]).astype(int)
    for dx in (0, 1):
        for dy in (0, 1): a[np.clip(y + dy, 0, px - 1), np.clip(x + dx, 0, px - 1)] = c[order]
    im = Image.fromarray(a); dr = ImageDraw.Draw(im)
    span = max(hi[h] - lo[h], hi[v] - lo[v]); step = min((s for s in (.005, .01, .02, .05, .1, .2, .5) if span / s < 16), default=.5)
    for q in np.arange(np.ceil(lo[h] / step), hi[h] / step + .01) * step:
        dr.line([X(q), 0, X(q), px], fill=(0, 200, 90)); dr.text((X(q) + 1, px - 12), f"{q:.3g}", fill=(200, 0, 0))
    for q in np.arange(np.ceil(lo[v] / step), hi[v] / step + .01) * step:
        dr.line([0, Y(q), px, Y(q)], fill=(0, 200, 90)); dr.text((1, Y(q)), f"{q:.3g}", fill=(200, 0, 0))
    dr.text((50, 1), f"{view} {'xyz'[h]}/{'xyz'[v]}", fill=(0, 0, 255))
    return im


def sheet(tiles, cols=3):
    w, h = tiles[0].size; rows = -(-len(tiles) // cols)
    out = Image.new("RGB", (w * min(cols, len(tiles)), h * rows), "white")
    for i, t in enumerate(tiles): out.paste(t, (i % cols * w, i // cols * h))
    return out


if __name__ == "__main__":
    a = sys.argv[1:]
    opt = lambda n, d: a[a.index(n) + 1] if n in a else d
    doc, bin_ = gt.read_glb(a[0]); m = int(opt("--mat", "0")); box = opt("--box", None)
    prim = next(p for p in doc["meshes"][0]["primitives"] if p.get("material", 0) == m)
    rgb = texture(doc, bin_, doc["materials"][m]["pbrMetallicRoughness"]["baseColorTexture"])
    baked = bake(doc, bin_, prim, rgb.shape[0])
    lit = np.clip((rgb / 255.0) ** 0.6 * 255, 0, 255).astype(np.uint8)
    sheet([project(*baked, lit, v, int(opt("--px", "700")), [float(x) for x in box.split(",")] if box else None) for v in opt("--views", "front,back,left,right,top,bottom").split(",")]).save(a[1])
