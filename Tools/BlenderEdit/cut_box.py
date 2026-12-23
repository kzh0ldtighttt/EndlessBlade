"""GLB 하나에서 축 정렬 상자 모양 자리를 파내고 단면을 막는다(예: 커진 숫돌이 들어갈 연마대 홈). 원래 면의 UV·법선은 그대로, 새 단면은 평평한 법선에 sample 점 둘레 면들의 밝은 편 색 한 점(UV)으로 칠한다.

실행: blender -b --factory-startup --python Tools/BlenderEdit/cut_box.py -- <in.glb> <out.glb> --min x,y,z --max x,y,z --sample x,y,z
  좌표는 유니티 로컬(m, y = 위). 블렌더 = (-x, -z, y). 내보낸 뒤 glb_fix_names.py로 이름을 맞춘다. 2026-12-23 연마대 홈."""
import sys
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[:2]
def point(k):
    x, y, z = (float(v) for v in a[a.index(k) + 1].split(","))
    return Vector((-x, -z, y))
p, q, sample = point("--min"), point("--max"), point("--sample")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = [x for x in bpy.context.scene.objects if x.type == "MESH"][0]
o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix()
tris = lambda: sum(len(f.vertices) - 2 for f in o.data.polygons)
before = tris()
old = o.data.copy()
tree = BVHTree.FromPolygons([v.co for v in old.vertices], [f.vertices[:] for f in old.polygons])
uv = o.data.uv_layers.active
near = min(o.data.polygons, key=lambda f: (f.center - sample).length)
base = o.data.materials[near.material_index].node_tree.nodes["Principled BSDF"].inputs["Base Color"]
while base.links and base.links[0].from_node.type != "TEX_IMAGE": base = next(i for i in base.links[0].from_node.inputs if i.links)
image = base.links[0].from_node.image; pix = image.pixels[:]; w_px, h_px = image.size
def middle(f): return sum((uv.data[l].uv for l in f.loop_indices), Vector((0, 0))) / len(f.loop_indices)
def bright(t):
    i = (int(t.y % 1 * h_px) * w_px + int(t.x % 1 * w_px)) * 4
    return sum(pix[i:i + 3])
around = sorted(o.data.polygons, key=lambda f: (f.center - sample).length)[:60]
wall = sorted((middle(f) for f in around), key=bright)[int(len(around) * 0.8)]   # 이음 그림자가 아닌 돌 표면 색
print("WALL UV", wall, "밝기", bright(wall))

bpy.ops.mesh.primitive_cube_add(size=1, location=(p + q) / 2)
c = bpy.context.object
c.scale = [abs(v) for v in (q - p)]
bpy.ops.object.transform_apply(location=True, rotation=False, scale=True)
c.data.materials.append(o.data.materials[near.material_index])
layer = c.data.uv_layers.active or c.data.uv_layers.new()
layer.name = uv.name
for l in layer.data: l.uv = wall

bpy.context.view_layer.objects.active = o
m = o.modifiers.new("cut", "BOOLEAN")
m.operation, m.object, m.solver = "DIFFERENCE", c, "EXACT"
m.use_self = m.use_hole_tolerant = True
bpy.ops.object.modifier_apply(modifier=m.name)
bpy.data.objects.remove(c)

# 불리언이 버린 원래 법선을 가장 가까운 원래 면에서 옮긴다(안 하면 상판이 얼룩짐). 상자 면 위의 새 단면은 평평하게.
corner = [n.vector.copy() for n in old.corner_normals]
lo, hi = [min(p[i], q[i]) for i in range(3)], [max(p[i], q[i]) for i in range(3)]
def on_box(f):
    pts = [o.data.vertices[i].co for i in f.vertices]
    return any(all(abs(v[i] - s) < 2e-5 for v in pts) for i in range(3) for s in (lo[i], hi[i]))
normals = [None] * len(o.data.loops)
for f in o.data.polygons:
    flat = on_box(f)
    for li in f.loop_indices:
        n = f.normal.copy()
        if not flat:
            co = o.data.vertices[o.data.loops[li].vertex_index].co
            for loc, face_n, idx, dist in sorted(tree.find_nearest_range(co.lerp(f.center, 0.02), 0.004), key=lambda h: -h[1].dot(f.normal))[:1]:
                src_f = old.polygons[idx]
                w = poly_3d_calc([old.vertices[i].co for i in src_f.vertices], loc)
                n = sum((corner[l] * k for l, k in zip(src_f.loop_indices, w)), Vector()).normalized()
        normals[li] = n
o.data.shade_smooth()
o.data.normals_split_custom_set(normals)
vs = [v.co for v in o.data.vertices]
print("CUT 삼각형", before, "->", tris(), "범위", [round(min(v[i] for v in vs), 4) for i in range(3)], [round(max(v[i] for v in vs), 4) for i in range(3)], "재질", len(o.data.materials))
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO")
