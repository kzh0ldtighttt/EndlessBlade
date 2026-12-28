"""GLB 메시 결함 검사(블렌더 백그라운드). UV 이음매로 나뉜 정점은 위치로 용접한 뒤 판정한다.
실행: blender.exe -b --factory-startup --python Tools/ModelInspect/mesh_defects.py -- <out.json> <a.glb> [b.glb ...]
검사: 고립 정점, 중복 면, 면적 0 면, 이음매 아닌 겹친 정점(가까운 정점), 열린 경계, 비다양체, 감김 불일치, 안쪽을 향한 면(광선 홀짝), 조각 수, 자기 교차 쌍, 접힌 면(180도 가까운 이웃), 정점 법선 반대, 평평한 엣지 비율.
"""
import sys, json, math, struct
import bpy, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

WELD = 1e-6
argv = sys.argv[sys.argv.index("--") + 1:]

def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path, merge_vertices=False)
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(obs) == 1, "메시 오브젝트가 1개여야 함"
    return obs[0]

def raw_faces(path):
    """GLB 인덱스에서 바로 센 삼각형 수·중복 면·정점이 겹쳐 접힌 면. 블렌더 불러오기는 이런 면을 말없이 버린다."""
    b = open(path, "rb").read(); n = struct.unpack_from("<I", b, 12)[0]; j = json.loads(b[20:20 + n]); body = b[28 + n:]; seen = set(); dup = flat = total = 0
    def read(i, t, w):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; assert v.get("byteStride", np.dtype(t).itemsize * w) == np.dtype(t).itemsize * w
        return np.frombuffer(body, t, a["count"] * w, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, w)
    for m in j["meshes"]:
        for p in m["primitives"]:
            pos = np.round(read(p["attributes"]["POSITION"], "<f4", 3) / WELD).astype(np.int64)
            for t in read(p["indices"], {5121: "<u1", 5123: "<u2", 5125: "<u4"}[j["accessors"][p["indices"]]["componentType"]], 1).reshape(-1, 3):
                k = frozenset(tuple(pos[i]) for i in t); total += 1
                if len(k) < 3: flat += 1
                elif k in seen: dup += 1
                seen.add(k)
    return total, dup, flat

def inside_out(bm, tree):
    """면마다 바깥쪽(+법선)으로 광선을 쏴 만난 면 수가 홀수면 안쪽을 향함. 세 방향 다수결."""
    bad = []
    for f in bm.faces:
        if f.calc_area() < 1e-12: continue
        c, votes = f.calc_center_median(), 0
        for j in (Vector((.013, .029, .017)), Vector((-.031, .011, -.023)), Vector((.019, -.027, .037))):
            d = (f.normal + j).normalized(); o = c + f.normal * 2e-6; n = 0
            while n < 60:
                hit = tree.ray_cast(o, d)
                if hit[0] is None: break
                n += 1; o = hit[0] + d * 2e-6
            votes += n % 2
        if votes >= 2: bad.append(f.index)
    return bad

def analyze(path):
    o = load(path); me = o.data
    r = {"file": path, "verts_raw": len(me.vertices), "tris": len(me.polygons)}
    r["images"] = {i.name: list(i.size) for i in bpy.data.images if i.size[0]}
    vn = np.array([v.vector for v in me.corner_normals]); lo = np.array([l.vertex_index for l in me.loops])
    r["normal_opposed_corners"] = int(sum(1 for p in me.polygons for l in p.loop_indices if p.area > 1e-10 and Vector(vn[l]).dot(p.normal) < -0.2))
    used = set(lo.tolist()); r["unused_verts"] = len(me.vertices) - len(used)
    bm = bmesh.new(); bm.from_mesh(me)
    r["tris"], r["duplicate_faces"], r["collapsed_faces"] = raw_faces(path)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=WELD); bm.verts.index_update(); bm.faces.index_update(); bm.normal_update()
    r["verts_welded"], r["tris_welded"] = len(bm.verts), len(bm.faces)
    r["zero_area_faces"] = [f.index for f in bm.faces if f.calc_area() < 1e-10]
    alt = lambda f: 2 * f.calc_area() / max(1e-12, max(e.calc_length() for e in f.edges))
    r["sliver_faces_lt_0.05mm"] = sum(alt(f) < 5e-5 for f in bm.faces)
    r["short_edges_lt_0.1mm"] = sum(e.calc_length() < 1e-4 for e in bm.edges)
    be = [e for e in bm.edges if e.is_boundary]; nm = [e for e in bm.edges if len(e.link_faces) > 2]
    r["open_edges"], r["nonmanifold_edges"] = len(be), len(nm)
    r["open_at"] = [[round(c, 4) for c in (e.verts[0].co + e.verts[1].co) / 2] for e in be][:40]
    r["nonmanifold_at"] = [[round(c, 4) for c in (e.verts[0].co + e.verts[1].co) / 2] for e in nm][:40]
    r["winding_mismatch_edges"] = sum(len(e.link_faces) == 2 and not e.is_contiguous for e in bm.edges)
    r["bowtie_verts"] = sum(not v.is_manifold and not any(len(e.link_faces) != 2 for e in v.link_edges) for v in bm.verts)
    todo, parts = set(bm.faces), []
    while todo:
        st, comp = [todo.pop()], []
        while st:
            f = st.pop(); comp.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g in todo: todo.discard(g); st.append(g)
        zs = [v.co for f in comp for v in f.verts]
        parts.append({"tris": len(comp), "volume_mm3": round(sum(f.verts[0].co.dot(f.verts[1].co.cross(f.verts[2].co)) for f in comp) / 6 * 1e9, 1),
                      "min": [round(min(p[i] for p in zs), 4) for i in range(3)], "max": [round(max(p[i] for p in zs), 4) for i in range(3)]})
    r["parts"] = sorted(parts, key=lambda p: -p["tris"])
    tree = BVHTree.FromBMesh(bm, epsilon=0.0)
    bm.faces.ensure_lookup_table()
    pairs = [(a, b) for a, b in tree.overlap(tree) if a < b and not set(bm.faces[a].verts) & set(bm.faces[b].verts)]
    r["self_intersect_pairs"] = len(pairs)
    sf = sorted({i for p in pairs for i in p}); r["self_intersect_faces"] = len(sf)
    r["self_intersect_z"] = np.histogram([bm.faces[i].calc_center_median().z for i in sf], bins=10, range=(-.505, .505))[0].tolist()
    bad = inside_out(bm, tree); r["inward_faces"] = len(bad)
    r["inward_area_mm2"] = round(sum(bm.faces[i].calc_area() for i in bad) * 1e6, 2)
    r["inward_at"] = [[round(c, 4) for c in bm.faces[i].calc_center_median()] for i in bad][:25]
    ang = [math.degrees(e.calc_face_angle(0)) for e in bm.edges if len(e.link_faces) == 2]
    r["folded_edges_gt_150deg"] = sum(a > 150 for a in ang)
    r["flat_edges_lt_0.5deg_pct"] = round(100 * sum(a < .5 for a in ang) / len(ang), 1)
    r["flat_edges_lt_2deg_pct"] = round(100 * sum(a < 2 for a in ang) / len(ang), 1)
    bm.free(); return r

res = [analyze(p) for p in argv[1:]]
json.dump(res, open(argv[0], "w", encoding="utf-8"), ensure_ascii=False, indent=1)
for r in res: print("DEFECTS", json.dumps(r, ensure_ascii=False))
