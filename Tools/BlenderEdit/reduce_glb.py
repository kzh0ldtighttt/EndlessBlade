"""VARCO GLB 하나를 목표 삼각형 수로 감면하고 방향·크기·피벗(바닥 가운데)을 맞춰 새 GLB로 저장한다.

실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/reduce_glb.py -- <in.glb> <out.glb> <이름> --tris N [--yaw 도] [--size 폭 높이 길이]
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

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
assert len(meshes) == 1, f"오브젝트가 {len(meshes)}개"
o = meshes[0]
o.data.transform(Matrix.Rotation(math.radians(yaw), 4, "Z") @ o.matrix_world)
o.parent = None
o.matrix_world = Matrix()

bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)   # UV 이음매 꼭짓점을 합쳐야 감면 중 벌어지지 않는다
bmesh.ops.triangulate(bm, faces=bm.faces)
before = len(bm.faces)
bm.to_mesh(o.data); bm.free()

bpy.context.view_layer.objects.active = o
m = o.modifiers.new("d", "DECIMATE"); m.ratio = tris / before; m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier="d")

def bounds():
    v = [p.co for p in o.data.vertices]
    return Vector(map(min, zip(*v))), Vector(map(max, zip(*v)))
lo, hi = bounds()
c = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
s = Vector((1, 1, 1))
if size:
    d = hi - lo
    s = Vector((size[0] / d.x, size[2] / d.y, size[1] / d.z))   # Unity y·z = 블렌더 z·y
    print("scale relative to length: width %.3f height %.3f" % (s.x / s.y, s.z / s.y))
o.data.transform(Matrix.Diagonal((*s, 1)) @ Matrix.Translation(-c))
o.name = o.data.name = name
print(f"triangles {before} -> {len(o.data.polygons)}")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO")
