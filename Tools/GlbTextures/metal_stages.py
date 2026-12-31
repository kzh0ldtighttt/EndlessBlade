"""쇠 소품 21개의 단계 색 텍스처(구리·금)를 만든다. 철 단계와 ORM·노멀은 현재 GLB 것을 그대로 쓴다.

  python Tools/GlbTextures/metal_stages.py <임시 폴더> [이름 ...] [--render]    (이름 생략 = metal_pass.PARTS 전부)

구리·금 = 현재 baseColor에서 쇠 마스크만 그 색의 계조로 바꾼 것(마스크 밖은 철과 같은 픽셀). 금속화 전 GLB(git ORIGIN)는 마스크를 만드는 데만 쓴다.
마스크는 metal_pass.PARTS를 ORIGIN GLB에 적용하고, 현재 ORM의 metallic과 맞는지 검사한다.
결과: SourceArt/MetalPass/stages/<모델>_<재질 인덱스>_{Copper,Gold}.png, index.json. --render는 stages/review/<모델>.png(구리 / 철 / 금)도 만든다.
"""
import io, json, os, subprocess, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_textures as gt
import metal_pass as mp
from metal_map import bake, texture
from split_dye import to_linear, to_srgb

ORIGIN = "71a122f"
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../.."))
MODELS, OUT = "Assets/_Project/Art/Models/", os.path.join(ROOT, "SourceArt/MetalPass/stages")
BLENDER = "C:/Program Files/Blender Foundation/Blender 5.1/blender.exe"
GOLD = np.array((1.0, 0.50, 0.065))   # 선형. 흰 조명·밝은 반사에서도 옅어지지 않게 실제 금(1.0, 0.71, 0.29)보다 짙게
COPPER = np.array((0.95, 0.30, 0.13))   # 선형. 원래 색은 어두운 회갈색이라 철과 구분되지 않았음
ORM_BASED = ("Refinement/AssemblyStation/AsmIron", "Refinement/AssemblyStation/AsmRest", "Refinement/DyeStation/DyeIron")   # 처음부터 금속으로 만든 모델: 마스크 = 자기 ORM의 metallic, 구리만
TONE = (0, 5, 50, 95, 100), (0.14, 0.34, 0.50, 0.78, 0.90)   # 기준 쇠 밝기의 백분위 → 구리·금 밝기(사이는 sRGB 밝기로 이음)
LUMA = (0.2126, 0.7152, 0.0722)


def metal_mask(doc, bin_, name):
    """metal_pass.convert와 같은 마스크: (쇠 텍셀, 섬 덮임, 부드러운 가중치 k)."""
    prim = next(p for p in doc["meshes"][0]["primitives"] if p.get("material", 0) == 0)
    rgb = texture(doc, bin_, doc["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"]) / 255.0; size = rgb.shape[0]
    pos, nor, cov = bake(doc, bin_, prim, size); base = os.path.basename(name)
    warm = mp.local_mean((rgb[..., 0] - rgb[..., 2]) / np.maximum(rgb.sum(-1), 0.05), cov, 1.5)
    iron = mp.PARTS[name](*np.moveaxis(pos, -1, 0), nor, warm, to_linear(rgb) @ LUMA) & cov
    if base in mp.COLOR_BASED:
        near = np.maximum(mp.blur(cov.astype(float), 3), 1e-3)
        iron = mp.blur(iron.astype(float), 3) > 0.35 * near
        iron = (mp.blur((iron & cov).astype(float), 3) > 0.6 * near) & cov
    if base in mp.FLAT_UV_KEEP: iron &= ~mp.flat_uv(doc, bin_, prim, size)
    k = mp.local_mean(mp.spread(iron.astype(float), cov), np.ones_like(cov), 0.7)
    k = np.where(cov, np.where(iron, np.maximum(k, 0.5), np.minimum(k, 0.5)), k).clip(0, 1)
    return iron, cov, np.where(k < 1 / 255, 0, k)


def stages(name, tmp, ref_q):
    base = os.path.basename(name); origin = os.path.join(tmp, base + "_origin.glb")
    raw = subprocess.run(["git", "-C", ROOT, "show", f"{ORIGIN}:{MODELS}{name}.glb"], check=True, capture_output=True).stdout
    with open(origin, "wb") as f: f.write(raw)
    (d0, b0), (d1, b1) = gt.read_glb(origin), gt.read_glb(os.path.join(ROOT, MODELS, name + ".glb"))
    p0, p1 = (d["materials"][0]["pbrMetallicRoughness"] for d in (d0, d1))
    if p0.get("baseColorFactor") != p1.get("baseColorFactor"): print(f"  주의: {base} baseColorFactor {p0.get('baseColorFactor')} -> {p1.get('baseColorFactor')}")
    old = Image.open(io.BytesIO(gt.image_bytes(d0, b0, gt.base_color(d0))))
    now = Image.open(io.BytesIO(gt.image_bytes(d1, b1, gt.base_color(d1))))
    assert old.mode == now.mode == "RGB" and max(*old.size, *now.size) <= 1024, f"{base}: 알파 있음 또는 1024 초과 {old.mode} {old.size} {now.mode} {now.size}"
    iron, cov, k = metal_mask(d0, b0, name)

    orm = texture(d1, b1, p1["metallicRoughnessTexture"]) / 255.0
    check = iron & (k > 0.99) if base == "ServiceBellBody" else cov   # 종의 놋쇠는 원래 metallic을 가져 경계에서 섞임
    off = np.abs(orm[..., 2] - mp.METALLIC * k)[check].max()
    assert off < 0.01, f"{base}: 마스크가 현재 ORM과 다름 ({off:.3f})"

    new = np.asarray(now); lum = to_linear(new / 255.0) @ LUMA
    core = iron & (k > 0.99)   # 경계의 섞인 색은 빼고 안쪽 밝기를 번지게 함
    tone = np.interp(to_srgb(mp.spread(np.where(core, lum, lum[core].mean()), core)), to_srgb(ref_q[list(TONE[0])]), TONE[1])
    lin = to_linear(np.asarray(old) / 255.0)
    def paint(color):
        mixed = to_srgb((1 - k[..., None]) * lin + k[..., None] * tone[..., None] * color)
        return np.where(k[..., None] > 0, np.round(mixed.clip(0, 1) * 255), new).astype(np.uint8)
    painted = {"Copper": paint(COPPER), "Gold": paint(GOLD)}

    files = {s: f"{base}_0_{s}.png" for s in ("Copper", "Gold")}
    for s in files: Image.fromarray(painted[s]).save(os.path.join(OUT, files[s]), optimize=True)
    read = lambda s: np.asarray(Image.open(os.path.join(OUT, files[s])))
    for s in files: assert (read(s) == painted[s]).all() and (read(s)[k == 0] == new[k == 0]).all(), base
    for s in files:   # 렌더용: 현재 GLB에 색만 바꿔 끼움
        d, b = gt.read_glb(os.path.join(ROOT, MODELS, name + ".glb"))
        im = d["images"][gt.base_color(d)]; im["mimeType"] = "image/png"
        with open(os.path.join(OUT, files[s]), "rb") as f: b = gt.rebuild(d, b, {im["bufferView"]: f.read()})
        gt.write_glb(os.path.join(tmp, f"{base}_{s}.glb"), d, b)
    row = {"model": base, "materialIndex": 0, "materialName": d1["materials"][0]["name"], "copper": files["Copper"], "gold": files["Gold"],
           "metalMeanMetallic": round(float(orm[..., 2][iron].mean()), 3), "metalMeanRoughness": round(float(orm[..., 1][iron].mean()), 3), "metalAreaRatio": round(float(iron.sum() / cov.sum()), 3)}
    px = lambda a: (a[iron].mean(0)).round().astype(int).tolist()
    print(f"{base} | 쇠 {row['metalAreaRatio']:.0%} M {row['metalMeanMetallic']} R {row['metalMeanRoughness']} | 쇠 평균 sRGB 구리 {px(painted['Copper'])} 철 {px(new)} 금 {px(painted['Gold'])} | 검사 OK")
    return row


def copper_from_orm(name, ref_q):
    d, b = gt.read_glb(os.path.join(ROOT, MODELS, name + ".glb")); base = os.path.basename(name)
    now = np.asarray(Image.open(io.BytesIO(gt.image_bytes(d, b, gt.base_color(d)))).convert("RGB")); lin = to_linear(now / 255.0)
    metal = texture(d, b, d["materials"][0]["pbrMetallicRoughness"]["metallicRoughnessTexture"])[..., 2] / 255.0
    k = ((metal / metal.max() - 0.3) / 0.4).clip(0, 1)[..., None]; assert now.shape[:2] == metal.shape and (k > 0.99).mean() > 0.1, base
    tone = np.interp(to_srgb(lin @ LUMA), to_srgb(ref_q[list(TONE[0])]), TONE[1])[..., None]
    new = np.where(k > 0, np.round(to_srgb((1 - k) * lin + k * tone * COPPER).clip(0, 1) * 255), now).astype(np.uint8)
    Image.fromarray(new).save(os.path.join(OUT, base + "_0_Copper.png"), optimize=True)
    print(f"{base} | 쇠 {(k > 0.5).mean():.0%} | 쇠 평균 sRGB 구리 {new[k[..., 0] > 0.99].mean(0).round().astype(int).tolist()}")


if __name__ == "__main__":
    render = "--render" in sys.argv; tmp, *names = [a for a in sys.argv[1:] if a != "--render"]
    if unknown := [n for n in names if not any(p.endswith("/" + n) for p in (*mp.PARTS, *ORM_BASED))]: sys.exit(f"PARTS에 없음: {unknown}")
    os.makedirs(tmp, exist_ok=True); os.makedirs(os.path.join(OUT, "review"), exist_ok=True)
    index = os.path.join(OUT, "index.json"); rows = {}
    if names and os.path.exists(index):
        with open(index, encoding="utf-8") as f: rows = {r["model"]: r for r in json.load(f)}
    ref_q, _ = mp.reference(os.path.join(ROOT, MODELS))
    todo = [p for p in mp.PARTS if not names or os.path.basename(p) in names]
    for p in todo: rows[os.path.basename(p)] = stages(p, tmp, ref_q)
    for p in ORM_BASED:
        if not names or os.path.basename(p) in names: copper_from_orm(p, ref_q)
    with open(index, "w", encoding="utf-8") as f: json.dump(list(rows.values()), f, ensure_ascii=False, indent=1)
    if render:
        for p in todo:
            n = os.path.basename(p); out = os.path.join(OUT, "review", n + ".png")
            subprocess.run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "--python", os.path.join(ROOT, "Tools/GlbTextures/metal_review.py"), "--", out,
                            os.path.join(tmp, n + "_Copper.glb"), os.path.join(ROOT, MODELS, p + ".glb"), os.path.join(tmp, n + "_Gold.glb"), "--views", "fl,br", "--cell", "400"], check=True, stdout=subprocess.DEVNULL)
            print("렌더", n)
