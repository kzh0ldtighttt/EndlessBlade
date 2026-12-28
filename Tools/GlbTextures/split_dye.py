"""GLB 하나를 염색용 "Dye"와 원래 색 유지용 "Keep" 두 재질 슬롯으로 나눈다 (재사용, 시스템 파이썬 + PIL + numpy).

사용법 (프로젝트 루트에서, 원본은 바꾸지 않음):
  보라 보석만 Keep, 나머지는 Dye:
    python Tools/GlbTextures/split_dye.py Assets/_Project/Art/Models/Sword/Guard/GuardB.glb SourceArt/DyeParts/GuardB.glb --keep-purple
  세로 축(glTF Y) 손잡이에서 높이 구간 안의 가는 감개만 Dye, 더 굵은 링·마감과 나머지는 Keep:
    python Tools/GlbTextures/split_dye.py Assets/_Project/Art/Models/Sword/Handle/HandleB.glb SourceArt/DyeParts/HandleB.glb --dye-band=-0.352:0.22 --max-radius 0.0768 --swap 1200,1204,2010,2012,2013,2017,2020,2022,2023,2024,2025,2371,113,851,868,869,1286,1292,1308,2460,2468
      세 정점이 모두 축에서 --max-radius 안쪽이고 중심 높이가 구간 안인 면이 감개다. 링 경사면은 바깥 정점이 굵어서 빠진다.
      --swap: 렌더로 확인해 반대 영역으로 옮길 면 번호(원본 인덱스 순서). HandleB는 링 안쪽의 밝은 테 12면 → Keep, 마감 위·아래 링 밑 감개 9면 → Dye.
  --mean 0.45: 중립색 텍스처의 염색 영역 선형 휘도 평균 목표(올리면 색이 밝아지고 원본 명암과의 차이가 커짐)

결과: 메시 1개에 primitive 0=Dye(중립색 텍스처), 1=Keep(원본 baseColor). 정점·이름·노멀·금속성·거칠기는 원본 그대로, 2048 텍스처는 1024로.
출력의 dyeDefault = 곱하면 염색 영역 평균색이 원본과 같아지는 색(sRGB 0~1).
제한: 메시·primitive·재질 1개, 텍스처 내장 GLB만. 면을 자르지 않으므로 경계는 기존 모서리를 따른다.
"""
import argparse, copy, io, os
import numpy as np
from PIL import Image
import glb_textures as gt

DTYPE = {5126: "<f4", 5125: "<u4", 5123: "<u2"}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}
PURPLE_SHARE = 0.3   # 보석 면은 0.4 이상, 보석 색이 가장자리만 스친 테두리 면은 0.29 이하


def accessor(doc, bin_, i):
    a = doc["accessors"][i]; v = doc["bufferViews"][a["bufferView"]]
    n = WIDTH[a["type"]]
    if v.get("byteStride", 0) not in (0, n * np.dtype(DTYPE[a["componentType"]]).itemsize): raise ValueError("섞인 정점 버퍼는 지원 안 함")
    return np.frombuffer(bin_, DTYPE[a["componentType"]], a["count"] * n, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, n)


def to_linear(c): return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def to_srgb(c): return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 0) ** (1 / 2.4) - 0.055)


def purple(rgb):
    hi, lo = rgb.max(-1).astype(int), rgb.min(-1).astype(int)
    return (rgb[..., 2] == hi) & (hi - lo > 40) & (hi - lo > 0.3 * hi)


def purple_share(uv, tri, rgb, n=12):
    w = np.array([(a, b, n - a - b) for a in range(n + 1) for b in range(n + 1 - a)]) / n
    p = np.einsum("sk,tkc->tsc", w, uv[tri]) * (rgb.shape[1], rgb.shape[0])
    x, y = np.floor(p).astype(int).transpose(2, 0, 1)
    return purple(rgb[y % rgb.shape[0], x % rgb.shape[1]]).mean(1)


def neighbours(pos, tri):
    """면마다 모서리를 공유하는 면 목록. UV 이음매에서 갈라진 정점은 위치로 합친다."""
    _, weld = np.unique(pos.round(5), axis=0, return_inverse=True)
    edges, out = {}, [[] for _ in tri]
    for t, w in enumerate(weld.reshape(-1)[tri]):
        for k in range(3): edges.setdefault(frozenset((w[k], w[(k + 1) % 3])), []).append(t)
    for ts in edges.values():
        for a in ts: out[a] += [b for b in ts if b != a]
    return out


def remove_strays(dye, near):
    """세 이웃이 모두 반대 영역인 외톨이 면을 이웃 쪽으로 바꾼다."""
    flip = [t for t, n in enumerate(near) if n and all(dye[b] != dye[t] for b in n)]
    dye[flip] ^= True
    return len(flip)


def texel_mask(uv, tri, w, h):
    """삼각형이 덮는 텍셀(중심 기준)."""
    mask = np.zeros((h, w), bool)
    for a, b, c in uv[tri] * (w, h):
        d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        px, py = x + 0.5 - a[0], y + 0.5 - a[1]
        u = (px * (c[1] - a[1]) - (c[0] - a[0]) * py) / d
        v = ((b[0] - a[0]) * py - px * (b[1] - a[1])) / d
        m = (u >= 0) & (v >= 0) & (u + v <= 1)
        mask[y[m] % h, x[m] % w] = True
    return mask


def fill(lum, hole):
    """보석 텍셀을 주변 금속 밝기로 메운다(염색 면 가장자리에 보석 무늬가 남지 않게)."""
    lum, hole = np.where(hole, 0, lum), hole.copy()
    while hole.any():
        s = n = 0
        for ax in (0, 1):
            for d in (1, -1): s = s + np.roll(lum, d, ax); n = n + np.roll(~hole, d, ax)
        ready = hole & (n > 0)
        if not ready.any(): break
        lum[ready] = s[ready] / n[ready]; hole[ready] = False
    return lum


def neutral(lum, mask, mean):
    """밝기를 올리되 1 - exp(-k·x)로 눌러 하이라이트가 흰색으로 잘리지 않게 한다. k는 평균 목표에 맞춘다."""
    lo, hi = 0.0, 1000.0
    for _ in range(60):
        k = (lo + hi) / 2
        if (1 - np.exp(-k * lum[mask])).mean() < mean: lo = k
        else: hi = k
    return 1 - np.exp(-k * lum), k


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("src"); ap.add_argument("out")
    ap.add_argument("--keep-purple", action="store_true")
    ap.add_argument("--dye-band", metavar="LO:HI")
    ap.add_argument("--max-radius", type=float)
    ap.add_argument("--swap", default="", metavar="면,면,...")
    ap.add_argument("--mean", type=float, default=0.45)
    o = ap.parse_args()
    if o.keep_purple == bool(o.dye_band): ap.error("--keep-purple 와 --dye-band 중 하나만")
    if o.dye_band and o.max_radius is None: ap.error("--dye-band 에는 --max-radius 필요")
    if os.path.abspath(o.src) == os.path.abspath(o.out): ap.error("원본에 덮어쓸 수 없음")

    doc, bin_ = gt.read_glb(o.src)
    prims = doc["meshes"][0]["primitives"]
    if len(doc["meshes"]) != 1 or len(prims) != 1 or len(doc["materials"]) != 1: raise ValueError("메시·primitive·재질이 1개인 GLB만")
    prim = prims[0]
    pos = accessor(doc, bin_, prim["attributes"]["POSITION"]).astype(float)
    uv = accessor(doc, bin_, prim["attributes"]["TEXCOORD_0"]).astype(float)
    raw_idx = accessor(doc, bin_, prim["indices"]).reshape(-1, 3); tri = raw_idx.astype(int)
    img = Image.open(io.BytesIO(gt.image_bytes(doc, bin_, gt.base_color(doc))))
    rgb = np.asarray(img.convert("RGB"))

    if o.keep_purple: dye = purple_share(uv, tri, rgb) <= PURPLE_SHARE
    else:
        lo, hi = map(float, o.dye_band.split(":"))
        y = pos[tri][..., 1].mean(1)
        dye = (np.hypot(pos[:, 0], pos[:, 2])[tri].max(1) < o.max_radius) & (y > lo) & (y < hi)
    if o.swap: dye[[int(i) for i in o.swap.split(",")]] ^= True
    strays = remove_strays(dye, neighbours(pos, tri))
    if dye.all() or not dye.any(): raise ValueError("한쪽 영역이 비었음")

    # 중립색 텍스처와 기본색
    lin = to_linear(rgb / 255.0)
    hole = purple(rgb)
    for _ in range(2): hole = hole | np.roll(hole, 1, 0) | np.roll(hole, -1, 0) | np.roll(hole, 1, 1) | np.roll(hole, -1, 1)
    mask = texel_mask(uv, tri[dye], rgb.shape[1], rgb.shape[0])
    valid = mask & ~hole
    lum, gain = neutral(fill(lin @ (0.2126, 0.7152, 0.0722), hole), valid, o.mean)
    grey = np.round(to_srgb(lum) * 255).astype(np.uint8)
    buf = io.BytesIO(); out_img = Image.fromarray(np.repeat(grey[..., None], 3, 2))
    out_img.save(buf, "JPEG", quality=92, subsampling=0) if img.format == "JPEG" else out_img.save(buf, "PNG", optimize=True)
    lum = to_linear(grey / 255.0)
    default = lin[valid].mean(0) / lum[valid].mean()
    err = np.abs(to_srgb(lum[valid][:, None] * default) * 255 - rgb[valid]).max(1)

    # 인덱스: 같은 bufferView 안에서 Dye, Keep 순으로 재배열
    ia = doc["accessors"][prim["indices"]]; ia.pop("min", None); ia.pop("max", None)
    if ia.get("byteOffset", 0): raise ValueError("인덱스 오프셋은 지원 안 함")
    dye_idx, keep_idx = raw_idx[dye], raw_idx[~dye]
    keep_acc = {**ia, "count": keep_idx.size, "byteOffset": dye_idx.nbytes}
    ia["count"] = dye_idx.size
    doc["accessors"].append(keep_acc)
    keep_prim = {**copy.deepcopy(prim), "indices": len(doc["accessors"]) - 1, "material": 1}
    prims.append(keep_prim)
    # 재질: 이름과 Dye의 baseColor 텍스처만 다름
    keep_mat = doc["materials"][0]; dye_mat = copy.deepcopy(keep_mat)
    keep_mat["name"], dye_mat["name"] = "Keep", "Dye"
    base = keep_mat["pbrMetallicRoughness"]["baseColorTexture"]
    source = doc["textures"][base["index"]]
    doc["bufferViews"].append({"buffer": 0, "byteOffset": len(bin_), "byteLength": len(buf.getvalue())})
    doc["images"].append({"bufferView": len(doc["bufferViews"]) - 1, "mimeType": doc["images"][source["source"]]["mimeType"]})
    doc["textures"].append({**source, "source": len(doc["images"]) - 1})
    dye_mat["pbrMetallicRoughness"]["baseColorTexture"]["index"] = len(doc["textures"]) - 1
    doc["materials"] = [dye_mat, keep_mat]
    prim["material"] = 0

    replace = {ia["bufferView"]: dye_idx.tobytes() + keep_idx.tobytes(), len(doc["bufferViews"]) - 1: buf.getvalue()}
    bin_ = gt.rebuild(doc, bin_, replace)
    os.makedirs(os.path.dirname(os.path.abspath(o.out)), exist_ok=True)
    gt.write_glb(o.out, doc, bin_)
    gt.main(["downscale", o.out])
    check(o.src, o.out)

    fmt = lambda c: "(" + ", ".join(f"{v:.4f}" for v in c) + ")"
    print(f"삼각형 Dye={dye.sum()} Keep={(~dye).sum()} 합={len(tri)} 외톨이정리={strays}")
    print(f"원본 선형 평균={fmt(lin[valid].mean(0))} 중립색 선형 평균={lum[valid].mean():.3f} 배율={gain:.2f} 최대={lum[valid].max():.3f} 0.9초과={100 * (lum[valid] > 0.9).mean():.1f}%")
    print(f"dyeDefault sRGB={fmt(to_srgb(default))} 선형={fmt(default)}")
    print(f"기본색 오차(sRGB 0~255, 채널 최대) 평균={err.mean():.2f} 95%={np.percentile(err, 95):.1f} 최대={err.max():.1f}")


def check(src, out):
    """저장된 파일을 다시 읽어 정점·삼각형·이름·재질 값이 원본과 같은지 확인한다."""
    (d0, b0), (d1, b1) = gt.read_glb(src), gt.read_glb(out)
    p0, (dye, keep) = d0["meshes"][0]["primitives"][0], d1["meshes"][0]["primitives"]
    assert dye["attributes"] == keep["attributes"] == p0["attributes"]
    for i in p0["attributes"].values(): assert (accessor(d0, b0, i) == accessor(d1, b1, i)).all()
    faces = lambda d, b, ps: sorted(map(tuple, np.concatenate([accessor(d, b, p["indices"]).reshape(-1, 3) for p in ps]).tolist()))
    assert faces(d0, b0, [p0]) == faces(d1, b1, [dye, keep])
    assert d0["nodes"] == d1["nodes"] and d0["scenes"] == d1["scenes"] and d0["meshes"][0].get("name") == d1["meshes"][0].get("name")
    strip = lambda m: {**m, "name": 0, "pbrMetallicRoughness": {**m["pbrMetallicRoughness"], "baseColorTexture": 0}}
    assert [m["name"] for m in d1["materials"]] == ["Dye", "Keep"]
    assert all(strip(m) == strip(d0["materials"][0]) for m in d1["materials"])
    assert all(max(r[2]) <= 1024 for r in gt.describe(d1, b1))
    print("검사 OK: 정점·삼각형·노드/씬/메시 이름·재질 값 동일, 텍스처 1024 이하")


if __name__ == "__main__":
    main()
