"""벽 GLB에 아치형 개구부를 앞뒤로 관통해 뚫는다(2026-12-22, 창구 뒤 FlatWall). 재질·이름은 그대로라 원본 벽과 이어진다.

실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/cut_opening.py -- <in.glb> <out.glb> <이름> --half W --bottom B --spring S --top T [--center C]
  값은 모델 단위(m, 씬 배율로 나눈 값). 두께 = glTF x, 높이 = y, 길이 = z. 반폭 W, 아래 B, 아치 시작 S, 아치 꼭대기 T, 길이 방향 중심 C(기본 0).
  잘린 안쪽 면의 UV는 벽 앞면 가운데 돌 한 곳의 텍스처 밀도를 이어 쓴다. 끝에 열린 엣지 수를 출력한다.
"""
import math, sys
import bpy, bmesh
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
src, dst, name = a[:3]
opt = lambda k, d=None: float(a[a.index(k) + 1]) if k in a else d
half, bottom, spring, top, center = opt("--half"), opt("--bottom"), opt("--spring"), opt("--top"), opt("--center", 0.0)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
wall = next(o for o in bpy.context.scene.objects if o.type == "MESH")
wall.data.transform(wall.matrix_world); wall.parent = None; wall.matrix_world.identity()
ref = wall.copy(); ref.data = wall.data.copy(); bpy.context.scene.collection.objects.link(ref)   # 원본 법선(불리언·병합이 지움)
bm = bmesh.new(); bm.from_mesh(wall.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
open_before = sum(e.is_boundary for e in bm.edges)

# 블렌더 좌표: x 두께, -y 길이(glTF z), z 높이. 앞면 가운데 근처 가장 큰 면에서 텍스처 밀도와 기준 UV를 잰다
uv = bm.loops.layers.uv.active
near = [f for f in bm.faces if abs(f.normal.x) > 0.8 and (f.calc_center_median() - Vector((f.calc_center_median().x, -center, spring))).length < 0.25]
f = max(near, key=lambda f: f.calc_area())
l = f.loops
du = (l[1][uv].uv - l[0][uv].uv).length / max(1e-6, (l[1].vert.co - l[0].vert.co).length)
base = sum((x[uv].uv for x in l), Vector((0, 0))) / len(l)
bm.to_mesh(wall.data); bm.free()

ring = [(-half, bottom), (half, bottom), (half, spring)]
ring += [(half * math.cos(t), spring + (top - spring) * math.sin(t)) for t in (math.pi * i / 16 for i in range(1, 16))] + [(-half, spring)]
c = bpy.data.meshes.new("cut"); cb = bmesh.new()
A = [cb.verts.new((-1, y - center, z)) for y, z in ring]; B = [cb.verts.new((1, y - center, z)) for y, z in ring]
cb.faces.new(A); cb.faces.new(B[::-1])
for i in range(len(ring)): cb.faces.new((A[i], B[i], B[(i + 1) % len(ring)], A[(i + 1) % len(ring)]))
bmesh.ops.recalc_face_normals(cb, faces=cb.faces); cb.to_mesh(c); cb.free()
c.materials.append(wall.data.materials[0])
cutter = bpy.data.objects.new("cut", c); bpy.context.scene.collection.objects.link(cutter)
tag = wall.data.attributes.new("old", "BOOLEAN", "FACE"); tag.data.foreach_set("value", [True] * len(wall.data.polygons))
m = wall.modifiers.new("b", "BOOLEAN"); m.object = cutter; m.operation = "DIFFERENCE"; m.solver = "EXACT"
bpy.context.view_layer.objects.active = wall; wall.select_set(True)
bpy.ops.object.modifier_apply(modifier="b")
bpy.data.objects.remove(cutter)

bm = bmesh.new(); bm.from_mesh(wall.data); uv = bm.loops.layers.uv.active; old = bm.faces.layers.bool.get("old")
fold = lambda v, r: abs((v + r) % (4 * r) - 2 * r) - r   # 돌 한 곳 안에서 왕복
new = [f for f in bm.faces if not f[old]]
for f in new:
    up = abs(f.normal.z) > 0.7
    f.smooth = False
    for x in f.loops:
        p = x.vert.co
        x[uv].uv = base + Vector((fold(p.x, 0.04), fold(p.y if up else p.z, 0.04))) * du
bmesh.ops.triangulate(bm, faces=bm.faces)
print("안쪽 면", len(new), "열린 엣지", open_before, "->", sum(e.is_boundary for e in bm.edges), "삼각형", len(bm.faces))
bm.to_mesh(wall.data); bm.free()
t = wall.modifiers.new("n", "DATA_TRANSFER"); t.object = ref
t.use_loop_data = True; t.data_types_loops = {"CUSTOM_NORMAL"}; t.loop_mapping = "POLYINTERP_NEAREST"
bpy.ops.object.modifier_apply(modifier="n")
me = wall.data; n = [Vector(c.vector) for c in me.corner_normals]
for p, o in zip(me.polygons, me.attributes["old"].data):   # 새 안쪽 면만 평평하게
    if not o.value:
        for i in p.loop_indices: n[i] = p.normal.copy()
me.normals_split_custom_set(n)
me.attributes.remove(me.attributes["old"]); bpy.data.objects.remove(ref)
wall.name = wall.data.name = name
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
