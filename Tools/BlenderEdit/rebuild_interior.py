"""통·컵처럼 윗면이 열린 원통 모델의 안쪽 벽·바닥을 새로 만든다(VARCO 안쪽 이음매·바닥 틈 제거).
실행: blender -b --factory-startup --python Tools/BlenderEdit/rebuild_interior.py -- <원본.glb> <안쪽 타일 텍스처.png> <출력.glb>
모델마다 바꿀 값(파일 위 상수): TARGET(최종 삼각형 = 생성 결과의 1/2), R_CUT(안쪽/바깥 면 경계 반지름),
Z_KEEP·Z_FLOOR(테두리 보존 높이·새 바닥 높이), G(바깥 판자 홈 각도 — find_grooves.py 출력), TEX_PLANKS(타일 한 장의 판자 수).
값 정하는 법·검증 순서는 README.md."""
import bpy, bmesh, sys, math
from mathutils import Vector
a = sys.argv[sys.argv.index("--")+1:]
src, tex, dst = a[0], a[1], a[2]
TARGET, R_CUT, Z_KEEP, Z_FLOOR = 2000, 0.345, 0.95, 0.06
# 바깥 판자 홈 각도(도, grooves.py로 바깥 색 텍스처에서 찾음) — 안쪽 판자 홈을 같은 각도에 맞춤
G = [math.radians(x) for x in [0,16.5,41,57.5,73.5,90,106.5,123,139,163,180,197,221.5,237,253.5,270,286.5,303,319,343]]
NG = len(G); TEX_PLANKS = 8          # 안쪽 텍스처 한 장 = 판자 8개(홈 u = k/8)
ANG = [x for i in range(NG) for x in (G[i], (G[i] + ((G[(i+1) % NG] - G[i]) % (2*math.pi)) / 2))]
SEG = len(ANG)
def stave_of(t):
    t %= 2*math.pi
    for i in range(NG):
        w = (G[(i+1) % NG] - G[i]) % (2*math.pi)
        if (t - G[i]) % (2*math.pi) < w: return i
    return NG - 1
def u_in(t, i):   # 판자 i 안의 각도 t → 텍스처 u(판자 i = 텍스처 판자 i % 8)
    w = (G[(i+1) % NG] - G[i]) % (2*math.pi)
    d = (t - G[i]) % (2*math.pi)
    if d > math.pi: d -= 2*math.pi
    return ((i % TEX_PLANKS) + d / w) / TEX_PLANKS
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = [x for x in bpy.context.scene.objects if x.type=="MESH"][0]
bpy.context.view_layer.objects.active = o
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
def interior(f):
    c = f.calc_center_median(); r = math.hypot(c.x, c.y)
    if r >= R_CUT or c.z >= Z_KEEP: return False
    if f.normal.z < -0.6 and c.z < 0.02: return False      # 진짜 밑면
    if f.normal.z > 0.6 and c.z > 0.88: return False        # 테두리 윗면
    return True
# 안쪽 벽 반지름 프로필(원래 안쪽 면 중앙값) — 새 벽이 원래 두께를 따름
prof = {}
for f in bm.faces:
    if interior(f) and abs(f.normal.z) < 0.4:
        c = f.calc_center_median(); prof.setdefault(int(c.z / 0.1), []).append(math.hypot(c.x, c.y))
prof = {k: sorted(v)[len(v)//2] for k, v in prof.items()}
def r_in(z):
    k = min(max(int(z / 0.1), min(prof)), max(prof)); return prof[k]
bmesh.ops.delete(bm, geom=[f for f in bm.faces if interior(f)], context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
bm.to_mesh(o.data); bm.free()
# 바깥면 감면(새 안쪽 몫 제외)
inner_tris = 0
zs_ring = None
m = o.modifiers.new("dec", "DECIMATE")
bm = bmesh.new(); bm.from_mesh(o.data)
# 경계 루프 찾기
def loops_of(bm):
    seen, out = set(), []
    for e in bm.edges:
        if not e.is_boundary or e in seen: continue
        loop, st = [], [e]
        while st:
            x = st.pop()
            if x in seen: continue
            seen.add(x); loop.append(x)
            for v in x.verts:
                for y in v.link_edges:
                    if y.is_boundary and y not in seen: st.append(y)
        out.append(loop)
    return out
lp = loops_of(bm)
top_loop = max(lp, key=lambda l: sum(v.co.z for e in l for v in e.verts) / (2*len(l)))
z_top_ring = min(v.co.z for e in top_loop for v in e.verts) - 0.03
rings_z = [Z_FLOOR + (z_top_ring - Z_FLOOR) * i / 8 for i in range(9)]
inner_tris = SEG * 2 * 8 + SEG + len(top_loop) + SEG + 64   # 벽 + 바닥 + 브리지 + 밑면(대략)
bm.free()
m.ratio = (TARGET - inner_tris) / len(o.data.polygons); m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier="dec")
# 새 재질(안쪽)
img = bpy.data.images.load(tex); img.scale(1024, 1024)
mat = bpy.data.materials.new("barrel_inner"); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]; bsdf.inputs["Roughness"].default_value = 1.0; bsdf.inputs["Metallic"].default_value = 0.0
tn = mat.node_tree.nodes.new("ShaderNodeTexImage"); tn.image = img
mat.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
o.data.materials.append(mat); mi = len(o.data.materials) - 1
bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.active
# 테두리 안쪽 입술면(남겨 둔 VARCO 면, 이음매가 비침) → 형태는 두고 안쪽 판자 재질·원통 UV로 교체
lip = 0
for f in bm.faces:
    c = f.calc_center_median(); r = math.hypot(c.x, c.y)
    if r < R_CUT and c.z > 0.85 and f.normal.z < 0.6 and (f.normal.x*c.x + f.normal.y*c.y) < 0:
        f.material_index = mi; lip += 1
        i = stave_of(math.atan2(c.y, c.x))
        for l in f.loops: l[uv].uv = (u_in(math.atan2(l.vert.co.y, l.vert.co.x), i), l.vert.co.z / (2*math.pi*0.32))
print("lip faces retextured", lip)
lp = loops_of(bm)
top_loop = max(lp, key=lambda l: sum(v.co.z for e in l for v in e.verts) / (2*len(l)))
bottoms = [l for l in lp if l is not top_loop]
print("loops", len(lp), "top", len(top_loop), "others", [len(l) for l in bottoms])
# 안쪽 벽 고리
rings = []
for z in rings_z:
    r = r_in(z)
    vs = [bm.verts.new((r*math.cos(ANG[k]), r*math.sin(ANG[k]), z)) for k in range(SEG)]
    rings.append(vs)
top_edges = [bm.edges.new((rings[-1][k], rings[-1][(k+1)%SEG])) for k in range(SEG)]
new_faces = []
def ang_u(v):  # 둘레 1바퀴 = u 0..1(텍스처 1장)
    return (math.atan2(v.co.y, v.co.x) % (2*math.pi)) / (2*math.pi)
V_SCALE = 1 / (2*math.pi*0.32)   # 판자 비율 유지
for i in range(8):
    lo, hi = rings[i], rings[i+1]
    for k in range(SEG):
        k2 = (k+1) % SEG
        f = bm.faces.new((lo[k], lo[k2], hi[k2], hi[k])); f.material_index = mi; new_faces.append(f)
        i, half = k // 2, k % 2
        for l in f.loops:
            right = (lo + hi).index(l.vert) % SEG == k2
            l[uv].uv = (((i % TEX_PLANKS) + (half + right) * 0.5) / TEX_PLANKS, l.vert.co.z * V_SCALE)
r = bmesh.ops.bridge_loops(bm, edges=top_loop + top_edges)
for f in r["faces"]:
    f.material_index = mi; new_faces.append(f)
    c = f.calc_center_median(); i = stave_of(math.atan2(c.y, c.x))
    for l in f.loops: l[uv].uv = (u_in(math.atan2(l.vert.co.y, l.vert.co.x), i), l.vert.co.z * V_SCALE)
# 바닥(위를 향함)
c = bm.verts.new((0, 0, Z_FLOOR))
for k in range(SEG):
    f = bm.faces.new((c, rings[0][(k+1)%SEG], rings[0][k])); f.material_index = mi; new_faces.append(f)
    for l in f.loops: l[uv].uv = (l.vert.co.x / 0.8 + 0.5, l.vert.co.y / 0.8 + 0.5)
# 밑면 구멍들 막기
for l in bottoms:
    res = bmesh.ops.holes_fill(bm, edges=l, sides=0)
    for f in res["faces"]:
        f.material_index = mi
        for lo_ in f.loops: lo_[uv].uv = (lo_.vert.co.x / 0.8 + 0.5, lo_.vert.co.y / 0.8 + 0.5)
bmesh.ops.triangulate(bm, faces=bm.faces)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(o.data); bm.free(); o.data.update()
print("tris", len(o.data.polygons))
for im in bpy.data.images:
    if im.size[0] > 1024: print("scale", im.name, tuple(im.size)); im.scale(1024, 1024)
o.name = "texture_mapping"
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO", export_tangents=False)
print("exported")
