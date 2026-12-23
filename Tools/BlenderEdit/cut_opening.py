"""벽 GLB에 아치형 개구부를 앞뒤로 관통해 뚫는다(2026-12-22, 창구 뒤 FlatWall). 재질·이름은 그대로라 원본 벽과 이어진다.

실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/cut_opening.py -- <in.glb> <out.glb> <이름> --half W --bottom B --spring S --top T [--center C]
  값은 모델 단위(m, 씬 배율로 나눈 값). 두께 = glTF x, 높이 = y, 길이 = z. 반폭 W, 아래 B, 아치 시작 S, 아치 꼭대기 T, 길이 방향 중심 C(기본 0).
  잘린 안쪽 면의 UV는 벽 윗면 띠(돌 줄눈이 이어지는 한 조각)를 쓴다: 옆면 → 아치 → 옆면을 한 줄로 편 길이를 띠 길이에, 벽 두께를 띠 폭에 그대로 대응해
  접히거나 끊기는 곳이 없다(이음매는 아래 두 모서리뿐). 바닥면은 같은 띠를 따로 쓴다. 끝에 띠 대비 늘어난 비율과 열린 엣지 수를 출력한다.
"""
import math, sys
import bpy, bmesh
import numpy as np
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

# 블렌더 좌표: x 두께, -y 길이(glTF z), z 높이. 윗면에서 UV로 이어진 가장 넓은 조각(띠)을 찾아 (x, y) → UV 일차식을 구한다
uv = bm.loops.layers.uv.active
height = max(v.co.z for v in bm.verts)
flat = {f for f in bm.faces if f.normal.z > 0.8 and f.calc_center_median().z > height * 0.9}
strips = []
while flat:
    todo, strip = [flat.pop()], []
    while todo:
        f = todo.pop(); strip.append(f)
        for l in f.loops:
            o = l.link_loop_radial_next
            if o.face in flat and (l[uv].uv - o.link_loop_next[uv].uv).length < 1e-4 and (l.link_loop_next[uv].uv - o[uv].uv).length < 1e-4:
                flat.discard(o.face); todo.append(o.face)
    strips.append(strip)
strip = max(strips, key=lambda s: sum(f.calc_area() for f in s))
pts = [(l.vert.co.x, l.vert.co.y, *l[uv].uv) for f in strip for l in f.loops]
P = np.array(pts); M, _, _, _ = np.linalg.lstsq(np.c_[P[:, :2], np.ones(len(P))], P[:, 2:], rcond=None)
strip_x, strip_y = (P[:, 0].min(), P[:, 0].max()), (P[:, 1].min(), P[:, 1].max())
print("띠 x", strip_x, "y", strip_y, "일차식 오차", float(np.abs(np.c_[P[:, :2], np.ones(len(P))] @ M - P[:, 2:]).max()))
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
new = [f for f in bm.faces if not f[old]]
path = [Vector((y - center, z)) for y, z in ring[1:] + ring[:1]]   # 오른쪽 아래 → 아치 → 왼쪽 아래
steps = [(b - a).length for a, b in zip(path, path[1:])]
total, mid = sum(steps), (strip_y[0] + strip_y[1]) / 2
use = (strip_y[1] - strip_y[0]) * 0.97   # 띠 가장자리 번짐을 피함
def along(p):
    """편 길이(0~1): 가장 가까운 단면 선분 위의 점까지."""
    best, at, done = 1e9, 0.0, 0.0
    for a, b, s in zip(path, path[1:], steps):
        t = max(0.0, min(1.0, (p - a).dot(b - a) / (s * s)))
        d = (a + (b - a) * t - p).length
        if d < best - 1e-7: best, at = d, done + s * t
        done += s
    return at / total
for f in new:
    floor = f.normal.z > 0.7 and abs(f.calc_center_median().z - bottom) < 1e-3
    f.smooth = False
    for x in f.loops:
        p = x.vert.co
        y = mid + (p.y + center if floor else (along(Vector((p.y, p.z))) - 0.5) * use)
        x[uv].uv = Vector(np.array((max(strip_x[0], min(strip_x[1], p.x)), y, 1.0)) @ M)
print("띠 대비 길이 배율 %.2f, 단면 깊이 %.3f / 띠 폭 %.3f" % (total / use, max(l.vert.co.x for f in new for l in f.loops) - min(l.vert.co.x for f in new for l in f.loops), strip_x[1] - strip_x[0]))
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
