"""블렌더로 다시 내보낸 GLB의 메시 이름을 원본처럼 지우고 노드 이름을 맞춘다.
Unity glTFast 하위 에셋 fileID가 메시 이름에서 나오므로, 이름이 바뀌면(Mesh_0) 씬 MeshFilter 참조가 끊긴다.
실행: python Tools/BlenderEdit/glb_fix_names.py <파일.glb> [노드 이름=texture_mapping]"""
import json, struct, sys
f = sys.argv[1]; node = sys.argv[2] if len(sys.argv) > 2 else "texture_mapping"
b = open(f, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20+n])
for m in j["meshes"]: m.pop("name", None)
for x in j["nodes"]: x["name"] = node
s = json.dumps(j, separators=(",", ":")).encode(); s += b" " * ((4 - len(s) % 4) % 4)
rest = b[20+n:]
open(f, "wb").write(b[:8] + struct.pack("<I", 20 + len(s) + len(rest)) + struct.pack("<I", len(s)) + b"JSON" + s + rest)
assert json.loads(open(f, "rb").read()[20:20+len(s)])["nodes"][0]["name"] == node
print("ok", f, "materials", [m.get("name") for m in j["materials"]])
