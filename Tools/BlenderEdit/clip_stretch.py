"""GLB 하나에서 한 축 방향으로 튀어나온 군더더기(예: 숫돌 테두리에 붙어 나온 가짜 막대)를 잘라 막고, 다른 축 방향의 돌출부(예: 축)를 늘린다.

실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/clip_stretch.py -- <in.glb> <out.glb> [--clip x R] [--stretch y FROM K]
  --clip AXIS R: |AXIS| > R인 부분을 잘라 내고(bisect) 단면을 막는다. 막은 면 UV는 단면 가장자리 꼭짓점 UV를 그대로 쓴다.
  --stretch AXIS FROM K: |AXIS| > FROM인 꼭짓점을 FROM 바깥으로 K배 늘린다(가운데 몸통은 그대로).
  축은 블렌더 좌표(x, y, z = 위). 처리 전후 크기·삼각형·열린 엣지 수를 출력한다. 2026-12-18 연마대 숫돌(GrindWheel).
"""
import sys
import bpy, bmesh
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[0], a[1]
AX = {"x": 0, "y": 1, "z": 2}
clip = (AX[a[a.index("--clip") + 1]], float(a[a.index("--clip") + 2])) if "--clip" in a else None
stretch = (AX[a[a.index("--stretch") + 1]], float(a[a.index("--stretch") + 2]), float(a[a.index("--stretch") + 3])) if "--stretch" in a else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o = [x for x in bpy.context.scene.objects if x.type == "MESH"][0]
bm = bmesh.new(); bm.from_mesh(o.data)
bm.transform(o.matrix_world)
o.matrix_world.identity()
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)

def report(tag):
    vs = [v.co for v in bm.verts]
    lo = [min(v[i] for v in vs) for i in range(3)]; hi = [max(v[i] for v in vs) for i in range(3)]
    open_edges = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    print(tag, "size", [round(hi[i] - lo[i], 4) for i in range(3)], "tris~", sum(len(f.verts) - 2 for f in bm.faces), "open", open_edges)

report("BEFORE")
uv = bm.loops.layers.uv.active
if clip:
    axis, r = clip
    for sign in (1, -1):
        no = Vector((0, 0, 0)); no[axis] = sign
        co = Vector((0, 0, 0)); co[axis] = sign * r
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=True)
    boundary = [e for e in bm.edges if len(e.link_faces) == 1]
    uv_of = {}
    for e in boundary:
        for v in e.verts:
            for l in v.link_loops:
                uv_of.setdefault(v.index, l[uv].uv.copy())
    new = bmesh.ops.holes_fill(bm, edges=boundary, sides=0)["faces"]
    bmesh.ops.triangulate(bm, faces=new)
    for f in bm.faces:
        if any(len(e.link_faces) and f in e.link_faces for e in []): pass
    for f in new:
        if not f.is_valid: continue
        for l in f.loops:
            if l.vert.index in uv_of: l[uv].uv = uv_of[l.vert.index]
    bm.normal_update()
if stretch:
    axis, start, k = stretch
    for v in bm.verts:
        d = abs(v.co[axis])
        if d > start: v.co[axis] = (1 if v.co[axis] > 0 else -1) * (start + (d - start) * k)
report("AFTER")
bm.to_mesh(o.data); bm.free()
for m in o.data.materials: pass
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=False)
print("EXPORTED", dst)
