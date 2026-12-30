"""VARCO GLB 하나를 목표 삼각형 수로 감면하고 방향·크기·피벗(바닥 가운데)을 맞춰 새 GLB로 저장한다.

실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/reduce_glb.py -- <in.glb> <out.glb> <이름> --tris N [--yaw 도] [--size 폭 높이 길이] [--keep-normals] [--flatten-bottom 높이] [--sharp 도] [--tilt 앞뒤도 좌우도] [--rest 도] [--settle m]
  --keep-normals: 감면 전 법선을 감면 결과에 옮긴다(감면 뒤 면이 얼룩지게 반사될 때, 2026-12-21 FlatWall).
  --flatten-bottom: 바닥에서 이 높이(원본 단위) 아래 꼭짓점을 그 높이로 눌러 둥근 배를 평평하게(면·UV 유지, 2026-12-30 금 원석).
  --sharp: 이웃 면 각도가 이보다 크면 모서리를 나눠 각지게(실행 중 법선을 다시 계산해도 유지, 2026-12-30 자철석).
  --center: 피벗을 바닥 가운데 대신 부피 가운데로(칼날 파츠: BladeA·B와 같은 가운데 피벗, 2026-12-21).
  --tilt: yaw 뒤에 긴 축을 드는 각도·긴 축 둘레로 굴리는 각도(어느 면을 밑으로 둘지 고를 때).
  --rest: 이 각도 안에서 살짝 기울여, 바닥에 세 점이 닿고 무게중심이 그 안쪽에 가장 깊이 드는 자세로 놓는다(밑면을 깎지 않고 안정적으로 놓기, 2026-12-30 광석).
  --settle: --rest 뒤 바닥에서 이 높이(m) 아래 꼭짓점만 눌러 뾰족한 접점을 작은 면으로(1~2mm. 접점이 늘고 무게중심 여유가 커짐).
  --yaw: 위쪽 축 회전. --size: Unity 기준 x y z(m), 축마다 맞추므로 원본 비율에서 벗어난 정도를 출력한다.
"""
import sys, math
import bpy, bmesh
from mathutils import Matrix, Vector

a = sys.argv[sys.argv.index("--") + 1:]
src, dst, name = a[:3]
tris = int(a[a.index("--tris") + 1])
yaw = float(a[a.index("--yaw") + 1]) if "--yaw" in a else 0.0
size = [float(v) for v in a[a.index("--size") + 1:][:3]] if "--size" in a else None
pitch, roll = (float(v) for v in a[a.index("--tilt") + 1:][:2]) if "--tilt" in a else (0.0, 0.0)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
assert len(meshes) == 1, f"오브젝트가 {len(meshes)}개"
o = meshes[0]
o.data.transform(Matrix.Rotation(math.radians(pitch), 4, "X") @ Matrix.Rotation(math.radians(roll), 4, "Y") @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ o.matrix_world)
o.parent = None
o.matrix_world = Matrix()
ref = None
if "--keep-normals" in a:   # remove_doubles 전에 복사해야 원본 분할 법선이 남는다
    ref = o.copy(); ref.data = o.data.copy(); bpy.context.scene.collection.objects.link(ref)

bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)   # UV 이음매 꼭짓점을 합쳐야 감면 중 벌어지지 않는다
bmesh.ops.triangulate(bm, faces=bm.faces)
before = len(bm.faces)
if "--flatten-bottom" in a:
    cut = min(v.co.z for v in bm.verts) + float(a[a.index("--flatten-bottom") + 1])
    for v in bm.verts: v.co.z = max(v.co.z, cut)
bm.to_mesh(o.data); bm.free()

bpy.context.view_layer.objects.active = o
m = o.modifiers.new("d", "DECIMATE"); m.ratio = tris / before; m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier="d")
if ref:
    t = o.modifiers.new("n", "DATA_TRANSFER"); t.object = ref
    t.use_loop_data = True; t.data_types_loops = {"CUSTOM_NORMAL"}; t.loop_mapping = "POLYINTERP_NEAREST"
    bpy.ops.object.modifier_apply(modifier="n")
    bpy.data.objects.remove(ref)

if "--sharp" in a:
    if o.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    o.data.set_sharp_from_angle(angle=math.radians(float(a[a.index("--sharp") + 1])))

def bounds():
    v = [p.co for p in o.data.vertices]
    return Vector(map(min, zip(*v))), Vector(map(max, zip(*v)))
def fit():
    lo, hi = bounds()
    c = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2 if "--center" in a else lo.z))
    s = Vector((1, 1, 1))
    if size:
        d = hi - lo
        s = Vector((size[0] / d.x, size[2] / d.y, size[1] / d.z))   # Unity y·z = 블렌더 z·y
        print("scale relative to length: width %.3f height %.3f" % (s.x / s.y, s.z / s.y))
    o.data.transform(Matrix.Diagonal((*s, 1)) @ Matrix.Translation(-c))
def rest(limit):
    """볼록 껍질의 면 하나를 바닥에 대는 회전. 껍질 면은 꼭짓점 세 개라 접점도 세 곳이다."""
    vol, com = 0.0, Vector()
    o.data.calc_loop_triangles()
    for t in o.data.loop_triangles:
        p, q, r = (o.data.vertices[i].co for i in t.vertices)
        v = p.dot(q.cross(r)); vol += v; com += (p + q + r) * v / 4
    com /= vol
    bm = bmesh.new(); bm.from_mesh(o.data)
    hull = bmesh.ops.convex_hull(bm, input=bm.verts)["geom"]
    best = (0.0, None)
    for f in (g for g in hull if isinstance(g, bmesh.types.BMFace)):
        n = f.normal if (f.calc_center_median() - com).dot(f.normal) > 0 else -f.normal
        if n.angle(Vector((0, 0, -1))) > math.radians(limit): continue
        foot = com - n * (com - f.verts[0].co).dot(n)
        ps = [v.co for v in f.verts]; mid = sum(ps, Vector()) / 3
        margin = 1e9
        for p, q in zip(ps, ps[1:] + ps[:1]):
            side = (q - p).cross(n).normalized(); side = -side if side.dot(mid - p) < 0 else side
            margin = min(margin, side.dot(foot - p))
        if margin > best[0]: best = (margin, n.copy())
    bm.free()
    assert best[1], f"{limit}도 안에 안정된 자세가 없음"
    print("rest: tilt %.1f deg, center of mass inside by %.4f" % (math.degrees(best[1].angle(Vector((0, 0, -1)))), best[0]))
    return best[1].rotation_difference(Vector((0, 0, -1))).to_matrix().to_4x4()
fit()
if "--rest" in a:
    o.data.transform(rest(float(a[a.index("--rest") + 1])))
    fit()   # 돌린 뒤 크기·피벗을 다시 맞춤(축마다 늘려도 접점과 무게중심의 안팎은 그대로)
if "--settle" in a:
    cut = float(a[a.index("--settle") + 1])
    for v in o.data.vertices: v.co.z = max(v.co.z, cut)
    fit()
o.name = o.data.name = name
print(f"triangles {before} -> {len(o.data.polygons)}")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO")
