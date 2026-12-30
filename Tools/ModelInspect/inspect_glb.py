"""GLB 모델 검수(블렌더 백그라운드). VARCO 3D 결과를 프로젝트에 넣기 전 수치 + 렌더로 확인한다.

실행:
  "C:/Program Files/Blender Foundation/Blender 5.1/blender.exe" -b --factory-startup --python Tools/ModelInspect/inspect_glb.py -- <input.glb> <out_dir> [--fit-height H] [--export fitted.glb]

출력(out_dir/report.txt + 렌더 PNG):
  - 오브젝트 수(1이어야 함), 삼각형 수, 크기(m), 바닥 높이, 이미지와 해상도
  - 열린 경계 엣지 수(구멍·찢어짐 후보, 0이 정상), 비다양체 엣지 수
  - 속 빈 통 검사: 위에서 가운데로 쏜 광선이 처음 닿는 높이(안쪽 바닥) / 가운데 중간 높이에서 옆으로 쏜 광선이 안쪽 벽에 닿는지
  - 바닥 접점: 최저점에서 길이의 0.8% 안에 있는 부분의 덩어리 수·면적 비율, 무게중심이 접점 안쪽인지(여유 m).
    접점 3곳 이상 + 안쪽이면 안정. 비율이 크면(대략 30% 이상) 밑면이 잘린 평판이라는 뜻
  - 렌더: 밝은 배경, Workbench STUDIO + cavity(요철 확인), 앞·뒤·좌·우·45도·위·밑(view_bottom)
  여러 모델을 같은 조명·배율로 나란히 비교하려면 lineup_views.py
  --fit-height: 바닥 가운데 피벗 + 균일 스케일로 높이를 H(m)에 맞춘 뒤 --export 경로로 GLB 저장
"""
import sys, math, os
import bpy, bmesh
from mathutils import Vector
from mathutils.geometry import convex_hull_2d

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
fit_h = float(argv[argv.index("--fit-height") + 1]) if "--fit-height" in argv else None
export = argv[argv.index("--export") + 1] if "--export" in argv else None
os.makedirs(out, exist_ok=True)
lines = []
log = lambda s: (lines.append(s), print(s))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
log(f"objects(mesh)={len(meshes)} all={len(bpy.context.scene.objects)}")

def world_bounds():
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi

if fit_h:
    lo, hi = world_bounds()
    s = fit_h / (hi.z - lo.z)
    for o in meshes:
        o.matrix_world = o.matrix_world.copy()
    c = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    for o in meshes:
        o.location = (o.location - c) * s
        o.scale = o.scale * s
    bpy.context.view_layer.update()
    for o in meshes:
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    log(f"fit: uniform scale={s:.4f}, pivot = bottom center")

lo, hi = world_bounds()
size = hi - lo
log(f"size(m) x={size.x:.3f} y(depth)={size.y:.3f} z(height)={size.z:.3f} bottom z={lo.z:.3f} center xy=({(lo.x+hi.x)/2:.3f},{(lo.y+hi.y)/2:.3f})")

tris = open_e = nonman = 0
for o in meshes:
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    tris += sum(len(f.verts) - 2 for f in bm.faces)
    open_e += sum(1 for e in bm.edges if e.is_boundary)
    nonman += sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
    bm.free()
log(f"triangles={tris} open_boundary_edges={open_e} non_manifold_edges={nonman}")
for img in bpy.data.images:
    if img.size[0]:
        log(f"image {img.name}: {img.size[0]}x{img.size[1]} channels={img.channels}")

# 속 빈 통 검사(Blender z = 위)
dg = bpy.context.evaluated_depsgraph_get()
cx, cy = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2
hit, loc, *_ = bpy.context.scene.ray_cast(dg, Vector((cx, cy, hi.z + 0.5)), Vector((0, 0, -1)))
log(f"ray from top center: first hit z={loc.z:.3f} ({(loc.z - lo.z) / size.z * 100:.0f}% of height)" if hit else "ray from top center: no hit")
mid = Vector((cx, cy, lo.z + size.z * 0.6))
for d in [Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((-1, 0, 0)), Vector((0, -1, 0))]:
    h, l, n, *_ = bpy.context.scene.ray_cast(dg, mid, d)
    log(f"ray sideways {tuple(d)} from inside: hit={h} dist={(l - mid).length if h else 0:.3f} facing_in={(n.dot(d) < 0) if h else None}")

# 바닥 접점: 아래에서 위로 격자 광선을 쏘아 바닥 가까이 있는 칸을 덩어리로 묶는다
step = max(size) / 150
tol = max(size) * 0.008
low, under = {}, 0
for i in range(int(size.x / step) + 1):
    for j in range(int(size.y / step) + 1):
        at = Vector((lo.x + (i + 0.5) * step, lo.y + (j + 0.5) * step, lo.z - 0.1))
        hit, l, *_ = bpy.context.scene.ray_cast(dg, at, Vector((0, 0, 1)))
        under += hit
        if hit and l.z - lo.z < tol: low[i, j] = l.to_2d()
patches, left = 0, set(low)
while left:
    patches += 1
    todo = [left.pop()]
    while todo:
        i, j = todo.pop()
        for n in [(i + a, j + b) for a in (-1, 0, 1) for b in (-1, 0, 1)]:
            if n in left: left.remove(n); todo.append(n)
vol, com = 0.0, Vector()
for o in meshes:
    o.data.calc_loop_triangles()
    for t in o.data.loop_triangles:
        a, b, c = (o.matrix_world @ o.data.vertices[k].co for k in t.vertices)
        v = a.dot(b.cross(c)); vol += v; com += (a + b + c) * v / 4
com = (com / vol).to_2d() if vol else Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2))
pts = list(low.values())
hull = [pts[k] for k in convex_hull_2d(pts)] if len(pts) > 2 else []
margin = min((((b - a).x * (com - a).y - (b - a).y * (com - a).x) / (b - a).length for a, b in zip(hull, hull[1:] + hull[:1]) if (b - a).length > 1e-9), default=-1.0)
log(f"contact patches={patches} (within {tol * 1000:.1f} mm of lowest point) area={len(low) / max(1, under) * 100:.0f}% of underside, center of mass inside by {margin:.4f} m")

# 렌더
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "TEXTURE"
scene.display.shading.show_cavity = True
scene.display.shading.background_type = "WORLD"
scene.render.resolution_x = scene.render.resolution_y = 640
world = bpy.data.worlds.new("w"); world.color = (0.85, 0.85, 0.85); scene.world = world   # 밝은 배경: 구멍과 그림자 구분
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
center = (lo + hi) / 2
r = size.length * 1.6
for name, az, el in [("front", 0, 10), ("back", 180, 10), ("left", 90, 10), ("right", -90, 10), ("q45", 45, 35), ("top", 0, 85), ("bottom", 0, -89)]:
    a, e = math.radians(az), math.radians(el)
    cam.location = center + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * r
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(out, f"view_{name}.png")
    bpy.ops.render.render(write_still=True)

if export:
    bpy.ops.export_scene.gltf(filepath=export, export_format="GLB", export_image_format="AUTO")
    log(f"exported {export}")
open(os.path.join(out, "report.txt"), "w", encoding="utf-8").write("\n".join(lines))
