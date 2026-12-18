"""연마대 모델 보정(2026-12-18, 초안 UI/연마대.png 기준 재조립).
  wheel  : 숫돌 두께(축 방향)를 scale배로 줄여 받침대 끝 홈(폭 0.09m)에 들어가게 하고, 안쪽(+y, Unity -z) 축봉을 숫돌 면에서 잘라 바깥쪽 축봉만 남긴다.
  bearing: 받침대 끝 받침(블렌더 x -0.86~-0.74, 윗면 z 0.56) 위에 축을 받칠 베어링 블록을 붙인다(윗면 = 축 높이 - 축 반지름).
실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/grind_station_fix.py -- wheel <in.glb> <out.glb> [--scale 0.75]
  blender -b --factory-startup --python Tools/BlenderEdit/grind_station_fix.py -- bearing <in.glb> <out.glb> [--axle-h 0.66]
내보낸 뒤 python Tools/BlenderEdit/glb_fix_names.py <out.glb> 로 이름을 맞추고 같은 이름으로 덮어써 GUID를 유지한다."""
import sys
import bpy, bmesh
from mathutils import Vector, Matrix

a = sys.argv[sys.argv.index("--") + 1:]
mode, src, dst = a[:3]
opt = lambda k, d: float(a[a.index(k) + 1]) if k in a else d

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = [x for x in bpy.context.scene.objects if x.type == "MESH"][0]
o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix()
bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)   # UV 이음매로 나뉜 꼭짓점을 합쳐야 자른 단면이 한 고리로 막힘

if mode == "wheel":
    s = opt("--scale", 0.75)
    stone = [v for v in bm.verts if ((v.co.x) ** 2 + (v.co.z - 0.18) ** 2) ** 0.5 > 0.12]
    lo, hi = min(v.co.y for v in stone), max(v.co.y for v in stone)
    c = (lo + hi) / 2
    for v in bm.verts: v.co.y = (v.co.y - c) * s
    face = (hi - c) * s + 0.002
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    r = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, face, 0), plane_no=(0, 1, 0), clear_outer=True)
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary])
    print("stone y %.3f..%.3f -> thickness %.3f, cut at %.3f" % (lo, hi, (hi - lo) * s, face))
elif mode == "bearing":
    h = opt("--axle-h", 0.66)
    deps = bpy.context.evaluated_depsgraph_get()
    hit, loc, n, idx, ob, m = bpy.context.scene.ray_cast(deps, Vector((-0.80, 0, 2)), Vector((0, 0, -1)))
    bm.faces.ensure_lookup_table()
    src_face = bm.faces[idx]
    uv = bm.loops.layers.uv.active
    us = [l[uv].uv for l in src_face.loops]
    u0, u1 = min(p.x for p in us), max(p.x for p in us); v0, v1 = min(p.y for p in us), max(p.y for p in us)
    top = h - 0.021
    x0, x1, y0, y1, z0 = -0.85, -0.75, -0.045, 0.045, loc.z - 0.005
    made = bmesh.ops.create_cube(bm, size=1.0)["verts"]
    for v in made:
        v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else top))
    new_faces = {f for v in made for f in v.link_faces}
    for f in new_faces:
        f.material_index = src_face.material_index
        nrm = f.normal
        for l in f.loops:   # 상자 투영: 면 방향에 맞는 두 축을 끝 받침 윗면 UV 범위에 넣는다
            p = l.vert.co
            a2 = (p.y, p.z) if abs(nrm.x) > 0.5 else (p.x, p.z) if abs(nrm.y) > 0.5 else (p.x, p.y)
            l[uv].uv = (u0 + (u1 - u0) * ((a2[0] + 0.9) % 0.1) / 0.1, v0 + (v1 - v0) * ((a2[1] + 0.9) % 0.1) / 0.1)
    bmesh.ops.recalc_face_normals(bm, faces=list(new_faces))
    print("bearing block top %.3f on base %.3f, uv %.3f-%.3f %.3f-%.3f" % (top, loc.z, u0, u1, v0, v1))

bm.to_mesh(o.data); bm.free()
print("triangles", sum(len(p.vertices) - 2 for p in o.data.polygons))
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO")
