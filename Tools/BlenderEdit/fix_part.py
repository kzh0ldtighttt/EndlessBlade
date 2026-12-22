"""VARCO 부품 GLB의 자세·군더더기 보정(감면 전, 2026-12-22 창구 전등·안내 패널).

실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/fix_part.py -- <in.glb> <out.glb> [--upright] [--face-front] [--cut-back Y]
  --upright: 가장 긴 축을 수직으로 세운다(원래 위쪽이 위로). 기울어 생성된 전등처럼 긴 회전체에만.
  --face-front: 얇은 판을 위쪽 축으로만 돌려 넓은 면이 앞뒤(y)를 보게 한다. 비스듬히 생성된 게시판처럼.
  --cut-back Y: 블렌더 y가 Y보다 큰 뒤쪽(앞 = -y)을 잘라 내고 단면을 막는다.
"""
import sys
import bpy, bmesh
from mathutils import Matrix, Vector
import numpy as np

a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = next(x for x in bpy.context.scene.objects if x.type == "MESH")
o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix()
if "--upright" in a:
    v = np.array([p.co for p in o.data.vertices]); v -= v.mean(0)
    axis = Vector(np.linalg.eigh(v.T @ v)[1][:, 2])
    if axis.z < 0: axis.negate()
    print("기울기(도)", axis.angle(Vector((0, 0, 1))) * 57.2958)
    o.data.transform(axis.rotation_difference(Vector((0, 0, 1))).to_matrix().to_4x4())
if "--face-front" in a:
    v = np.array([p.co[:2] for p in o.data.vertices]); v -= v.mean(0)
    d = np.linalg.eigh(v.T @ v)[1][:, 1]; d = d if d[0] > 0 else -d
    yaw = float(np.arctan2(d[1], d[0])); print("돌아간 각도(도)", yaw * 57.2958)
    o.data.transform(Matrix.Rotation(-yaw, 4, "Z"))
if "--cut-back" in a:
    y = float(a[a.index("--cut-back") + 1])
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, y, 0), plane_no=(0, 1, 0), clear_outer=True)
    r = bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
    bmesh.ops.triangulate(bm, faces=r["faces"])
    print("막은 단면", len(r["faces"]), "열린 엣지", sum(e.is_boundary for e in bm.edges))
    bm.to_mesh(o.data); bm.free()
o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
