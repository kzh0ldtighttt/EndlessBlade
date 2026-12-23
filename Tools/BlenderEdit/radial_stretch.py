"""GLB 메시 하나를 회전축에 수직인 방향으로만 키운다(축 방향 폭·축봉·UV·법선·이름 유지). 블렌더 없이 정점 값만 바꾼다.

실행: python Tools/BlenderEdit/radial_stretch.py <in.glb> <out.glb> --axis x|y|z --center X,Y,Z --hub R0 --to R1
  축은 GLB 메시 로컬에서 center를 지난다. 축에서 R0 안쪽(축봉·허브)은 그대로 두고, 바깥은 가장 먼 점이 R1이 되게 비례해 늘린다.
  둘레 면은 반지름 방향, 옆면은 축 방향 법선이라 법선은 그대로 맞다. 2026-12-23 연마대 숫돌(지름 360 → 500mm).
"""
import json, math, struct, sys

a = sys.argv[1:]
src, dst = a[0], a[1]
opt = lambda k: a[a.index(k) + 1]
axis, hub, to = "xyz".index(opt("--axis")), float(opt("--hub")), float(opt("--to"))
center = [float(v) for v in opt("--center").split(",")]

data = bytearray(open(src, "rb").read())
jlen = struct.unpack_from("<I", data, 12)[0]
doc = json.loads(data[20:20 + jlen])
body = bytearray(data[20 + jlen + 8:])
seen = set()
for mesh in doc["meshes"]:
    for prim in mesh["primitives"]:
        assert "KHR_draco_mesh_compression" not in prim.get("extensions", {}), "압축 GLB는 지원하지 않음"
        i = prim["attributes"]["POSITION"]
        if i in seen: continue
        seen.add(i)
        acc = doc["accessors"][i]; view = doc["bufferViews"][acc["bufferView"]]
        assert acc["componentType"] == 5126, "float 위치만 지원"
        start = view.get("byteOffset", 0) + acc.get("byteOffset", 0); step = view.get("byteStride", 12)
        pts = [list(struct.unpack_from("<3f", body, start + k * step)) for k in range(acc["count"])]
        side = [d for d in range(3) if d != axis]
        rad = lambda p: math.hypot(p[side[0]] - center[side[0]], p[side[1]] - center[side[1]])
        far = max(map(rad, pts)); k = (to - hub) / (far - hub)
        for n, p in enumerate(pts):
            r = rad(p)
            if r > hub:
                m = (hub + (r - hub) * k) / r
                for d in side: p[d] = center[d] + (p[d] - center[d]) * m
            struct.pack_into("<3f", body, start + n * step, *p)
        acc["min"] = [min(p[d] for p in pts) for d in range(3)]; acc["max"] = [max(p[d] for p in pts) for d in range(3)]
        print(mesh.get("name"), "반지름", round(far, 4), "->", round(max(map(rad, pts)), 4), "범위", acc["min"], acc["max"])
js = json.dumps(doc, ensure_ascii=False, separators=(",", ":")).encode(); js += b" " * (-len(js) % 4)
out = struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(body), 0x004E4942) + body
open(dst, "wb").write(struct.pack("<III", 0x46546C67, 2, 12 + len(out)) + out)
