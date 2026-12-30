"""GLB의 쇠 부분만 금속으로 바꾼다: baseColor(중립 회색)와 ORM(R=AO, G=roughness, B=metallic)만 고치고 메시는 그대로.

  python Tools/GlbTextures/metal_pass.py <모델 폴더> <출력 폴더> [이름 ...]    (이름 생략 = PARTS 전부, 폴더 = Assets/_Project/Art/Models)

쇠 부위는 PARTS의 식으로 정한다: x·y·z = glTF 좌표(m, 좌표는 metal_map.py로 잼), n = 법선, warm = (R-B)/(R+G+B), lum = 밝기.
쇠의 색·거칠기는 기준(AsmIron, DyeIron) 텍스처의 밝기 분포에 순위로 맞춘다. 끝나면 정점·인덱스 바이트와 이름이 원본과 같은지 검사하고, 다르면 실패한다.
비교 렌더는 metal_review.py. 새 모델은 PARTS에 식 하나를 더한다.
"""
import io, os, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_textures as gt
from metal_map import bake, texture
from split_dye import accessor, to_linear, to_srgb

METALLIC = 0.9
between = lambda v, a, b: (v > a) & (v < b)
everything = lambda x, y, z, n, warm, lum: np.ones_like(x, bool)


def anvil(x, y, z, n, warm, lum):
    cap = (between(x, -1, -0.152) | (x > 0.286)) & (np.abs(z) > 0.167)
    notch = (n[..., 1] > 0.6) & (np.abs(z) < 0.222) & between(x, -0.2, 0.32)   # 모서리 덮개 안쪽 ㄱ자 홈 = 받침대 윗면
    return (y > 0.206) | (cap & ~notch)


def hammer(x, y, z, n, warm, lum):
    return (x < -0.313) | between(x, -0.281, -0.209) | (x > 0.392)


def grind_station(x, y, z, n, warm, lum):
    az = np.abs(z)
    front, back = (x < -0.69) & (az > 0.2), (x > 0.638) & (az > 0.2)
    long_side, end_l, end_r = between(x, -0.7, 0.645) & (az > 0.22), (x < -0.82) & (az <= 0.22), (x > 0.638) & (az <= 0.22)
    clasp = (front & (between(y, 0.342, 0.418) | between(y, 0.13, 0.232))) | (back & (between(y, 0.4, 0.472) | between(y, 0.13, 0.232)))
    strap = (long_side & (between(y, 0.402, 0.47) | between(y, 0.128, 0.2))) | (end_l & (between(y, 0.342, 0.405) | between(y, 0.128, 0.2))) | (end_r & (between(y, 0.4, 0.47) | between(y, 0.128, 0.2)))
    return clasp | strap | ((x < -0.65) & (y > 0.582) & (az > 0.17))   # 마지막 = 축 받침과 밑판


def barrel(x, y, z, n, warm, lum):
    rivet = np.zeros_like(x, bool)
    for deg in range(0, 360, 60):   # 테두리 판자의 리벳 6개
        a = np.radians(deg); rivet |= (np.hypot(x * np.cos(a) - z * np.sin(a), y - 0.827) < 0.02) & (x * np.sin(a) + z * np.cos(a) > 0.25)
    return between(y, 0.035, 0.134) | between(y, 0.346, 0.456) | between(y, 0.692, 0.768) | rivet


def workbench(x, y, z, n, warm, lum):
    ax, az = np.abs(x), np.abs(z)
    leg = (between(ax, 0.335, 1) & between(az, 0.115, 0.29)) | (between(ax, 0.095, 0.25) & (az > 0.325))
    strap = leg & (between(y, 0.259, 0.304) | between(y, 0.077, 0.127))
    return strap | (between(y, 0.131, 0.179) & ~leg & ~((ax > 0.3) & (az < 0.115)))


def lectern(x, y, z, n, warm, lum):
    ax = np.abs(x)
    band = between(y, 0.363, 0.437) & (ax < 0.12)
    top = (ax > 0.275) & (z < -0.112) & (y > 0.88) & (warm < 0.13)
    low = (ax > 0.275) & (z > 0.11) & (y < 0.735) & (warm < 0.11)
    front = y > 0.925 - (z + 0.095) * 0.775   # 기운 판의 앞면 쪽만
    tack = front & np.logical_or.reduce([np.hypot(x - cx, z - cz) < 0.021 for cx, cz in ((-0.241, -0.096), (0.251, -0.096), (-0.23, 0.15), (0.26, 0.153))])
    return band | top | low | tack


def delivery(x, y, z, n, warm, lum):   # 뒷면 띠 3개는 갈색으로 구워져 색만으로는 나무와 안 갈림
    return (warm < 0.22) | ((n[..., 2] < -0.3) & (z < 0) & (between(y, -1, 0.126) | between(y, 0.428, 0.543) | between(y, 1.945, 2.058)))


cool = lambda t: lambda x, y, z, n, warm, lum: warm < t
R, W = "Refinement/", "Props/TradeWindow/"
PARTS = {
    R + "Anvil": anvil, R + "TongsArm": everything, R + "TongsRivet": everything, R + "GrindBracket": everything, R + "Chain": everything,
    R + "GrindCrank": lambda x, y, z, n, warm, lum: y < 0.0222,
    R + "Hammer": hammer, R + "GrindStation": grind_station, R + "CoalBarrel": barrel, R + "Workbench": workbench, R + "DesignLectern1": lectern,
    R + "ToolRack": cool(0.16), R + "WoodRack": cool(0.14), R + "PortFrame": everything, R + "PortLid": everything,
    W + "DeliveryBody": delivery, W + "ReceptionBody": cool(0.2), W + "NoticePanel": cool(0.15),
    W + "SwordRest": lambda x, y, z, n, warm, lum: (np.abs(x) > 0.255) & (y > 0.039) & ((y > 0.076) | (warm < 0.2)),
    W + "WindowLantern": lambda x, y, z, n, warm, lum: ~((warm > 0.4) & (lum > 0.2)),
    W + "ServiceBellBody": lambda x, y, z, n, warm, lum: y < 0.0188,
}
COLOR_BASED = {"ToolRack", "WoodRack", "DeliveryBody", "ReceptionBody", "NoticePanel", "SwordRest", "WindowLantern", "DesignLectern1"}

CONTRAST = {"GrindBracket": 0.15, "GrindCrank": 0.5}   # 텍스처가 늘어나거나 구운 음영이 큰 모델은 얼룩을 줄임(기본 1)
BUMP = {"GrindBracket": 0.1}   # UV가 늘어나 반사에 줄무늬가 지는 쇠는 노멀 맵을 눕힘(기본 1, 쇠 부분만). GrindCrank는 노멀 맵이 거친 정점 법선을 보정하고 있어 눕히면 더 나빠짐

FLAT_UV_KEEP = {"GrindStation"}   # 자른 단면이 텍스처 한 점의 색을 씀(cut_box.py, GrindSlot의 홈 벽·바닥도) → 그 점은 비금속으로 남김


def flat_uv(doc, bin_, prim, size, r=5):
    uv = accessor(doc, bin_, prim["attributes"]["TEXCOORD_0"]).astype(float)[accessor(doc, bin_, prim["indices"]).reshape(-1, 3).astype(int)]
    flat = np.unique(np.round(uv[np.ptp(uv, 1).max(-1) * size < 1.5].mean(1) * size - 0.5).astype(int), axis=0)
    mask, (yy, xx) = np.zeros((size, size), bool), np.mgrid[:size, :size]
    for u, v in flat: mask |= np.hypot(xx - u, yy - v) < r
    print(f"  한 점 UV {len(flat)}곳")
    return mask


def blur(a, s):
    f = np.fft.rfft2(a); h, w = a.shape
    return np.fft.irfft2(f * np.exp(-2 * (np.pi * s) ** 2 * (np.fft.fftfreq(h)[:, None] ** 2 + np.fft.rfftfreq(w) ** 2)), a.shape)


def local_mean(a, m, s): return blur(a * m, s) / np.maximum(blur(m.astype(float), s), 1e-4)


def spread(values, cov, steps=12):
    """UV 섬 밖 여백으로 가장자리 값을 번지게 한다(밉맵 이음매 방지)."""
    v, done = values.astype(float).copy(), cov.copy()
    for _ in range(steps):
        total, count = np.zeros_like(v), np.zeros(done.shape)
        for ax, d in ((0, 1), (0, -1), (1, 1), (1, -1)):
            q = np.roll(done, d, ax); total += np.roll(v, d, ax) * q.reshape(q.shape + (1,) * (v.ndim - 2)); count += q
        new = ~done & (count > 0)
        v[new] = total[new] / (count[new] if v.ndim == 2 else count[new][:, None]); done |= new
    return v


def reference(root):
    """기준 쇠 두 개의 밝기 분포(선형, 101분위 평균)와 색조."""
    qs, tint = [], []
    for f in ("AssemblyStation/AsmIron", "DyeStation/DyeIron"):
        doc, b = gt.read_glb(os.path.join(root, R + f + ".glb"))
        cov = bake(doc, b, doc["meshes"][0]["primitives"][0], 1024)[2]
        c = to_linear(texture(doc, b, doc["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"])[cov] / 255.0)
        l = c @ (0.2126, 0.7152, 0.0722); qs.append(np.percentile(l, range(101))); tint.append(c.mean(0) / l.mean())
        print(f"기준 {f}: sRGB 밝기 5/50/95% = {to_srgb(np.percentile(l, [5, 50, 95])).round(2)}, 색조 {tint[-1].round(2)}")
    return np.mean(qs, 0), np.mean(tint, 0)


def png(a):
    f = io.BytesIO(); Image.fromarray(np.round(np.clip(a, 0, 1) * 255).astype(np.uint8)).save(f, "PNG", optimize=True); return f.getvalue()


def convert(src, out, name, ref_q, tint):
    doc, bin_ = gt.read_glb(src)
    mat = doc["materials"][0]; pbr = mat["pbrMetallicRoughness"]
    prim = next(p for p in doc["meshes"][0]["primitives"] if p.get("material", 0) == 0)
    rgb8 = texture(doc, bin_, pbr["baseColorTexture"]); size = rgb8.shape[0]
    pos, nor, cov = bake(doc, bin_, prim, size)
    rgb = rgb8 / 255.0; lin = to_linear(rgb); lum = lin @ (0.2126, 0.7152, 0.0722)
    warm = local_mean((rgb[..., 0] - rgb[..., 2]) / np.maximum(rgb.sum(-1), 0.05), cov, 1.5)
    iron = PARTS[name](*np.moveaxis(pos, -1, 0), nor, warm, lum) & cov
    if os.path.basename(name) in COLOR_BASED:   # 색으로 고른 마스크의 점·실선 정리: 닫기 → 다수결
        iron = blur(iron.astype(float), 3) > 0.35 * np.maximum(blur(cov.astype(float), 3), 1e-3)
        iron = (blur((iron & cov).astype(float), 3) > 0.6 * np.maximum(blur(cov.astype(float), 3), 1e-3)) & cov
    if os.path.basename(name) in FLAT_UV_KEEP: iron &= ~flat_uv(doc, bin_, prim, size)
    if not iron.any(): raise ValueError(f"{name}: 쇠 텍셀 없음")

    # 구워진 넓은 음영을 덜어낸 밝기의 순위 → 기준 밝기 분포
    l = np.log(lum + 0.004); d = l - 0.7 * local_mean(l, iron, 24)
    rank = np.zeros(cov.shape); order = np.sort(d[iron]); rank[iron] = np.searchsorted(order, d[iron]) / len(order)
    c = CONTRAST.get(os.path.basename(name), 1); rank[iron] = 0.5 + (rank[iron] - 0.5) * c
    grey = np.interp(rank * 100, np.arange(101), ref_q)[..., None] * tint
    soft = local_mean(rank, iron, 1.5)
    rough, ao = 0.64 - 0.26 * soft, 1 - 0.4 * np.clip(1 - soft / 0.15, 0, 1)

    had = "metallicRoughnessTexture" in pbr
    orm0 = texture(doc, bin_, pbr["metallicRoughnessTexture"]) / 255.0 if had else np.ones((size, size, 3))
    old_m = pbr.get("metallicFactor", 1.0) * (orm0[..., 2] if had else np.ones(cov.shape)); old_r = pbr.get("roughnessFactor", 1.0) * orm0[..., 1]
    k = local_mean(spread(iron.astype(float), cov), np.ones_like(cov), 0.7)[..., None]
    k = np.where(cov[..., None], np.where(iron[..., None], np.maximum(k, 0.5), np.minimum(k, 0.5)), k).clip(0, 1)
    other_m = np.where(warm > 0.3, old_m, 0) if name.endswith("ServiceBellBody") else np.zeros_like(old_m)   # 종의 놋쇠는 원래 값
    new = np.stack([orm0[..., 0] if had else ao, rough, np.full_like(ao, METALLIC)], -1)
    keep = np.stack([orm0[..., 0], old_r, other_m], -1)
    fill = lambda v: spread(v, iron)
    color = to_srgb((1 - k) * lin + k * fill(grey)); orm = (1 - k) * keep + k * fill(new)

    tex = doc["textures"]; replace = {doc["images"][tex[pbr["baseColorTexture"]["index"]]["source"]]["bufferView"]: png(color)}
    doc["images"][tex[pbr["baseColorTexture"]["index"]]["source"]]["mimeType"] = "image/png"
    if had: replace[doc["images"][tex[pbr["metallicRoughnessTexture"]["index"]]["source"]]["bufferView"]] = png(orm)
    else:
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(bin_), "byteLength": 0}); replace[len(doc["bufferViews"]) - 1] = png(orm)
        doc["images"].append({"bufferView": len(doc["bufferViews"]) - 1, "mimeType": "image/png"})
        tex.append({**tex[pbr["baseColorTexture"]["index"]], "source": len(doc["images"]) - 1})
        pbr["metallicRoughnessTexture"] = {"index": len(tex) - 1}; mat["occlusionTexture"] = {"index": len(tex) - 1}
    pbr["metallicFactor"] = pbr["roughnessFactor"] = 1.0
    if (bump := BUMP.get(os.path.basename(name))) is not None:
        im = doc["images"][tex[mat["normalTexture"]["index"]]["source"]]
        nrm = np.asarray(Image.open(io.BytesIO(gt.image_bytes(doc, bin_, doc["images"].index(im)))).convert("RGB").resize((size, size))) / 127.5 - 1
        s = 1 - (1 - bump) * spread(iron.astype(float), cov)[..., None]
        flat = np.concatenate([nrm[..., :2] * s, np.maximum(nrm[..., 2:], 0.05)], -1)
        replace[im["bufferView"]] = png(flat / np.linalg.norm(flat, axis=-1, keepdims=True) / 2 + 0.5); im["mimeType"] = "image/png"
    for i, im in enumerate(doc["images"]):   # 1K 제한(Hammer 노멀 2048)
        if im["bufferView"] not in replace and max(Image.open(io.BytesIO(gt.image_bytes(doc, bin_, i))).size) > 1024: replace[im["bufferView"]] = gt.resized(gt.image_bytes(doc, bin_, i), (1024, 1024))
    bin_ = gt.rebuild(doc, bin_, replace)
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True); gt.write_glb(out, doc, bin_)
    check(src, out)
    px, o8 = to_srgb(lin), np.round(orm * 255) / 255
    print(f"{os.path.basename(name)} | 쇠 {100 * iron.sum() / cov.sum():.0f}% | 전 M {old_m[iron].mean():.2f} R {old_r[iron].mean():.2f} 색 {px[iron].mean(0).round(2)} | 후 M {o8[..., 2][iron].mean():.2f} R {o8[..., 1][iron].mean():.2f} 색 {color[iron].mean(0).round(2)} | 비쇠 M {o8[..., 2][cov & ~iron].mean() if (cov & ~iron).any() else 0:.3f} | 메시 동일 OK")


def check(src, out):
    """저장된 파일을 다시 읽어 메시·노드·이름·접근자와 그 바이트가 원본과 같은지 확인한다."""
    (d0, b0), (d1, b1) = gt.read_glb(src), gt.read_glb(out)
    for k in ("asset", "scene", "scenes", "nodes", "meshes", "accessors", "extensionsUsed"): assert d0.get(k) == d1.get(k), k
    assert [m.get("name") for m in d0["materials"]] == [m.get("name") for m in d1["materials"]] and d0["materials"][1:] == d1["materials"][1:]
    view = lambda d, b, i: b[d["bufferViews"][i].get("byteOffset", 0):][:d["bufferViews"][i]["byteLength"]]
    for i in {a["bufferView"] for a in d0["accessors"]}:
        same = lambda v: {k: x for k, x in v.items() if k != "byteOffset"}
        assert view(d0, b0, i) == view(d1, b1, i) and same(d0["bufferViews"][i]) == same(d1["bufferViews"][i]), f"bufferView {i}"
    assert all(max(r[2]) <= 1024 for r in gt.describe(d1, b1)), "텍스처 1024 초과"


if __name__ == "__main__":
    root, out, *names = sys.argv[1:]
    if unknown := [n for n in names if not any(p.endswith("/" + n) for p in PARTS)]: sys.exit(f"PARTS에 없음: {unknown}")
    q, tint = reference(root)
    for p in PARTS:
        n = os.path.basename(p)
        if not names or n in names: convert(os.path.join(root, p + ".glb"), os.path.join(out, n + ".glb"), p, q, tint)
