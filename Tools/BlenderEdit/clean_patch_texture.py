"""clean_blades.py가 새로 메운 면(<이름>_patch.json)의 텍스처를, 같은 앞면의 깨끗한 구간을 길이 방향으로 옮겨 다시 칠한다(색·노멀 맵).
메운 자리의 텍셀에는 지운 덩어리의 음영이 구워져 있기 때문. 다른 면이 쓰는 텍셀은 건드리지 않는다. 실행: python Tools/BlenderEdit/clean_patch_texture.py <Blade.glb> <patch.json>
"""
import sys, json, io, numpy as np
from PIL import Image, ImageDraw, ImageFilter
from glbmesh import Glb
g = Glb(sys.argv[1]); info = json.load(open(sys.argv[2])); S = 1024
def mask(tris):
    m = Image.new("L", (S, S)); d = ImageDraw.Draw(m)
    for t in tris: d.polygon([(u * S - .5, v * S - .5) for u, v in t], fill=255)
    return m
grow = lambda m, n: m.filter(ImageFilter.MaxFilter(2 * n + 1)); arr = lambda m: np.array(m) > 127
patch = {}
for p in info["patch"]: patch.setdefault(p["plane"], []).append(p["uv"])
pk = {tuple(np.round(np.sort(np.array(p["uv"]).ravel()), 5)) for p in info["patch"]}
uv = g.uv[g.tri]; kept = np.array([tuple(np.round(np.sort(t.ravel()), 5)) not in pk for t in uv]); print("kept", kept.sum(), "patch", (~kept).sum())
P = g.pos[g.tri]; n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); n /= np.linalg.norm(n, axis=1)[:, None]
used = arr(grow(mask(uv[kept]), 1)); cols = [np.array(Image.open(io.BytesIO(g.image(g.tex(k)))).convert("RGB")) for k in ("color", "normal")]; new = [c.copy() for c in cols]
NZ = {0: (0, 1), 1: (.655, .755), 2: (-.655, .755)}
for w, tris in patch.items():
    m = mask(tris); todo = arr(grow(m, 3)) & ~(used & ~arr(m))
    same = kept & (n[:, 0] * NZ[w][0] + n[:, 2] * NZ[w][1] > .99) & (P[:, :, 1].mean(1) > -.36) & (P[:, :, 1].mean(1) < .33)
    ok = arr(mask(uv[same]).filter(ImageFilter.MinFilter(5))); ys, xs = np.nonzero(todo); done = np.zeros(len(ys), bool)
    def valid(dy, dx):
        y2, x2 = ys + dy, xs + dx; k = (x2 >= 0) & (x2 < S) & (y2 >= 0) & (y2 < S) & ~done; k[k] = ok[y2[k], x2[k]]; return k
    for dy in sorted(range(-14, 15), key=abs):   # 같은 줄에서 먼저, 섬 가장자리라 원본이 없으면 가까운 줄에서. 한 번에 가장 넓게 덮는 이동량을 써서 무늬가 반복되지 않게
        while not done.all():
            step = max((s for s in range(-900, 901, 4) if abs(s) > 40), key=lambda s: valid(dy, s).sum()); good = valid(dy, step)
            if not good.any(): break
            for c, o in zip(new, cols): c[ys[good], xs[good]] = o[ys[good] + dy, xs[good] + step]
            done |= good
    left = ~done
    if left.any():   # 깨끗한 원본이 없는 텍셀: 그 면 평균색, 평평한 노멀
        new[0][ys[left], xs[left]] = np.median(cols[0][ok], axis=0); new[1][ys[left], xs[left]] = (128, 128, 255)
    print("plane", w, "texels", len(ys), "no source", int(left.sum()))
def png(a):
    b = io.BytesIO(); Image.fromarray(a).save(b, "PNG", optimize=True); return b.getvalue()
g.save(sys.argv[1], {g.tex("color"): png(new[0]), g.tex("normal"): png(new[1])})
