"""GLB 메시의 뒤쪽(glTF·Unity +z, 장식이 가드에 붙는 쪽)을 일정 깊이부터 납작하게 누른다(재사용).
보석 뒷면 뾰족한 부분이 얇은 가드를 뚫고 나오지 않게 할 때(2026-12-21 OrnamentEmerald·OrnamentPear).

실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/flatten_back.py -- <in.glb> <out.glb> --from Z --scale S
  z > Z 인 꼭짓점만 z = Z + (z - Z) × S. 앞면·UV·텍스처는 그대로(뒷면만 눌림), 메시 이름 유지.
"""
import sys
import bpy

a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[:2]
start = float(a[a.index("--from") + 1])
scale = float(a[a.index("--scale") + 1])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
assert len(meshes) == 1, f"오브젝트가 {len(meshes)}개"
o = meshes[0]
assert o.matrix_world == o.matrix_world.Identity(4), "변환이 있는 메시는 먼저 reduce_glb로 굽기"
moved = 0
for v in o.data.vertices:
    z = -v.co.y   # 블렌더 y = -glTF z
    if z > start:
        v.co.y = -(start + (z - start) * scale); moved += 1
o.data.update()
print(f"flattened {moved}/{len(o.data.vertices)} verts beyond z {start}")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO")
