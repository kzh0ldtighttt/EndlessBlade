"""GLB 내장 텍스처 조회·축소 도구 (재사용).

사용법 (프로젝트 루트에서):
  python Tools/GlbTextures/glb_textures.py list <a.glb> [b.glb ...]
      이미지마다 번호·형식·크기·알파 사용 여부·바이트를 출력한다.
  python Tools/GlbTextures/glb_textures.py downscale <a.glb> [...] --from 2048 --to 1024 [--expect a.glb=2 ...] [--backup DIR]
      가로세로가 --from인 이미지만 --to로 줄여 같은 파일에 덮어쓴다. 형식(PNG/JPEG)과 알파 채널은 유지하고,
      JSON의 메시·UV·머티리얼·텍스처 연결은 그대로 두며 bufferView 오프셋/길이만 다시 계산한다.
      --expect 파일명=개수 가 주어지면 개수가 다를 때 아무 파일도 쓰지 않고 실패한다. .meta는 건드리지 않는다.
  python Tools/GlbTextures/glb_textures.py compare <원본.glb> <수정.glb>
      bufferView 위치·길이와 버퍼 길이를 뺀 JSON(메시·UV 접근자·머티리얼·텍스처 연결)이 같은지,
      이미지가 아닌 bufferView(정점·인덱스·UV 데이터)와 바뀌지 않은 이미지의 바이트가 같은지 검사한다.
  python Tools/GlbTextures/glb_textures.py match-color <대상.glb> --ref <기준.glb> [--backup DIR]
      대상의 baseColor 텍스처를 기준 baseColor의 RGB 채널별 평균·표준편차에 맞춰 덮어쓴다(거의 검은 여백은 통계 제외).
      노멀 맵·메시·UV는 그대로. 같은 세트인데 톤이 다르게 생성된 에셋을 맞출 때(2026-12-21 FlatWall ← ArchWall).
"""
import io, json, os, shutil, struct, sys
from PIL import Image

JSON_CHUNK, BIN_CHUNK = 0x4E4F534A, 0x004E4942


def read_glb(path):
    data = open(path, "rb").read()
    magic, version, length = struct.unpack_from("<III", data, 0)
    if magic != 0x46546C67 or version != 2 or length != len(data):
        raise ValueError(f"{path}: GLB v2 아님")
    off, doc, bin_ = 12, None, b""
    while off < length:
        clen, ctype = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + clen]
        if ctype == JSON_CHUNK: doc = json.loads(chunk.decode("utf-8"))
        elif ctype == BIN_CHUNK: bin_ = chunk
        off += 8 + clen
    return doc, bin_


def write_glb(path, doc, bin_):
    j = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    j += b" " * (-len(j) % 4)
    b = bin_ + b"\0" * (-len(bin_) % 4)
    total = 12 + 8 + len(j) + (8 + len(b) if b else 0)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, total))
        f.write(struct.pack("<II", len(j), JSON_CHUNK)); f.write(j)
        if b: f.write(struct.pack("<II", len(b), BIN_CHUNK)); f.write(b)


def image_bytes(doc, bin_, i):
    bv = doc["bufferViews"][doc["images"][i]["bufferView"]]
    o = bv.get("byteOffset", 0)
    return bin_[o: o + bv["byteLength"]]


def describe(doc, bin_):
    rows = []
    for i, im in enumerate(doc.get("images", [])):
        if "bufferView" not in im:
            rows.append((i, im.get("uri", "?"), None, None, None, 0)); continue
        raw = image_bytes(doc, bin_, i)
        img = Image.open(io.BytesIO(raw))
        alpha = img.mode in ("RGBA", "LA") or "transparency" in img.info
        used = alpha and img.getchannel("A").getextrema()[0] < 255 if img.mode in ("RGBA", "LA") else alpha
        rows.append((i, im.get("mimeType", img.format), img.size, img.mode, used, len(raw)))
    return rows


def resized(raw, size):
    img = Image.open(io.BytesIO(raw))
    fmt = img.format
    out = io.BytesIO()
    small = img.resize(size, Image.LANCZOS)   # 모드(RGBA 등) 그대로 → 알파 유지
    if fmt == "JPEG": small.save(out, "JPEG", quality=92, subsampling=0)
    else: small.save(out, "PNG", optimize=True)
    return out.getvalue()


def rebuild(doc, bin_, replace):
    """replace: {bufferView 번호: 새 바이트}. 모든 bufferView를 원래 순서로 다시 채운다(4바이트 정렬)."""
    views = doc["bufferViews"]
    order = sorted(range(len(views)), key=lambda k: views[k].get("byteOffset", 0))
    out = bytearray()
    for k in order:
        v = views[k]
        if v.get("buffer", 0) != 0: raise ValueError("외부 버퍼는 지원 안 함")
        o = v.get("byteOffset", 0)
        chunk = replace.get(k, bin_[o: o + v["byteLength"]])
        out += b"\0" * (-len(out) % 4)
        v["byteOffset"] = len(out)
        v["byteLength"] = len(chunk)
        out += chunk
    doc["buffers"][0]["byteLength"] = len(out)
    return bytes(out)


def base_color(doc):
    m = doc["materials"][0]["pbrMetallicRoughness"]
    return doc["textures"][m["baseColorTexture"]["index"]]["source"]


def color_stats(img):
    import numpy as np
    a = np.asarray(img.convert("RGB"), dtype=np.float32)
    px = a[a.max(axis=2) > 12]   # UV 여백(검정) 제외
    return px.mean(axis=0), px.std(axis=0)


def matched(raw, ref_raw):
    import numpy as np
    img = Image.open(io.BytesIO(raw)); fmt = img.format
    (m0, s0), (m1, s1) = color_stats(img), color_stats(Image.open(io.BytesIO(ref_raw)))
    rgb = np.asarray(img.convert("RGB"), dtype=np.float32)
    out_rgb = np.clip((rgb - m0) / np.maximum(s0, 1e-3) * s1 + m1, 0, 255).astype(np.uint8)
    out = Image.fromarray(out_rgb, "RGB")
    if img.mode == "RGBA": out.putalpha(img.getchannel("A"))
    buf = io.BytesIO()
    if fmt == "JPEG": out.save(buf, "JPEG", quality=92, subsampling=0)
    else: out.save(buf, "PNG", optimize=True)
    print(f"  mean {m0.round(1)} -> {m1.round(1)}, std {s0.round(1)} -> {s1.round(1)}")
    return buf.getvalue()


def main(argv):
    cmd, rest = argv[0], argv[1:]
    files = [a for a in rest if a.lower().endswith(".glb")]
    opt = dict(zip(rest[::2], rest[1::2])) if False else {}
    src = int(rest[rest.index("--from") + 1]) if "--from" in rest else 2048
    dst = int(rest[rest.index("--to") + 1]) if "--to" in rest else 1024
    expect = {}
    for i, a in enumerate(rest):
        if a == "--expect": name, n = rest[i + 1].split("="); expect[name] = int(n)
    backup = rest[rest.index("--backup") + 1] if "--backup" in rest else None
    files = [f for f in files if not any(f == rest[i + 1] for i, a in enumerate(rest[:-1]) if a in ("--expect", "--backup"))]

    if cmd == "list":
        for f in files:
            doc, bin_ = read_glb(f)
            print(f"{f}  ({os.path.getsize(f)} B)")
            for i, mime, size, mode, alpha, n in describe(doc, bin_):
                print(f"  image[{i}] {mime} {size} {mode} alpha_used={alpha} {n} B")
        return 0

    if cmd == "downscale":
        plan = {}
        for f in files:
            doc, bin_ = read_glb(f)
            hits = [r[0] for r in describe(doc, bin_) if r[2] == (src, src)]
            name = os.path.basename(f)
            if name in expect and expect[name] != len(hits):
                print(f"중단: {name} {src}px 이미지 {len(hits)}개 (기대 {expect[name]}개) — 아무 파일도 쓰지 않음"); return 2
            plan[f] = (doc, bin_, hits)
        for f, (doc, bin_, hits) in plan.items():
            if not hits: print(f"{f}: 대상 없음"); continue
            if backup:
                os.makedirs(backup, exist_ok=True); shutil.copy2(f, os.path.join(backup, os.path.basename(f)))
            before = os.path.getsize(f)
            rep = {doc["images"][i]["bufferView"]: resized(image_bytes(doc, bin_, i), (dst, dst)) for i in hits}
            write_glb(f, doc, rebuild(doc, bin_, rep))
            print(f"{f}: image{hits} {src}->{dst}, {before} -> {os.path.getsize(f)} B")
        return 0
    if cmd == "match-color":
        ref = rest[rest.index("--ref") + 1]
        f = [x for x in files if x != ref][0]
        doc, bin_ = read_glb(f); rdoc, rbin = read_glb(ref)
        i = base_color(doc)
        if backup:
            os.makedirs(backup, exist_ok=True); shutil.copy2(f, os.path.join(backup, os.path.basename(f)))
        rep = {doc["images"][i]["bufferView"]: matched(image_bytes(doc, bin_, i), image_bytes(rdoc, rbin, base_color(rdoc)))}
        write_glb(f, doc, rebuild(doc, bin_, rep))
        print(f"{f}: image[{i}] baseColor <- {os.path.basename(ref)}")
        return 0
    if cmd == "compare":
        (d0, b0), (d1, b1) = read_glb(files[0]), read_glb(files[1])
        img_views = {im["bufferView"] for im in d0.get("images", []) if "bufferView" in im}
        def strip(d):
            d = json.loads(json.dumps(d))
            for v in d.get("bufferViews", []): v.pop("byteOffset", None); v.pop("byteLength", None)
            for b in d.get("buffers", []): b.pop("byteLength", None)
            return d
        same_json = strip(d0) == strip(d1)
        def view(d, b, k):
            v = d["bufferViews"][k]; o = v.get("byteOffset", 0); return b[o:o + v["byteLength"]]
        geo_diff = [k for k in range(len(d0["bufferViews"])) if k not in img_views and view(d0, b0, k) != view(d1, b1, k)]
        img_changed = [i for i, im in enumerate(d0.get("images", [])) if view(d0, b0, im["bufferView"]) != view(d1, b1, im["bufferView"])]
        ok = same_json and not geo_diff
        print(f"{os.path.basename(files[1])}: JSON동일={same_json} 비이미지bufferView차이={geo_diff} 바뀐이미지={img_changed} -> {'OK' if ok else 'FAIL'}")
        return 0 if ok else 3
    print(__doc__); return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
