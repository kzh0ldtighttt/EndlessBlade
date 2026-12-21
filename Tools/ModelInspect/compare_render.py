"""여러 GLB를 같은 각도·조명·크기로 각각 렌더(블렌더 백그라운드). 칼날·파츠 후보 비교용.

실행:
  "C:/Program Files/Blender Foundation/Blender 5.1/blender.exe" -b --factory-startup --python Tools/ModelInspect/compare_render.py -- <out_dir> <a.glb> [b.glb ...] [--size 1024]

  --keep: 모델 방향 그대로(glTF 위 = 세로, 앞 +Z = 카메라 쪽), --transparent: 배경 투명 PNG(조립 비율 합성용, sword_mock.py).
각 모델: 가장 긴 축을 세로로, 가장 얇은 축을 카메라 쪽으로 돌린 뒤 가장 긴 길이를 1로 맞춤(같은 크기).
카메라 = 정투영 정면, 조명 = 같은 태양광 2개 + 회색 배경(EEVEE). 출력 = out_dir/<파일 이름>.png
나란히 붙이기는 compose_sheet.py(시스템 파이썬, PIL).
"""
import sys, os, math
import bpy
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
size = int(argv[argv.index("--size") + 1]) if "--size" in argv else 1024
if "--size" in argv:
    i = argv.index("--size"); del argv[i:i + 2]
keep = "--keep" in argv
transparent = "--transparent" in argv
argv = [a for a in argv if a not in ("--keep", "--transparent")]
out, srcs = argv[0], argv[1:]
os.makedirs(out, exist_ok=True)

def setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = size // 2, size
    sc.render.film_transparent = transparent
    if keep: sc.render.resolution_x = size
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.18, 0.18, 0.18, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    for rot, e in (((50, 0, 30), 3.0), ((-30, 0, -150), 1.2)):
        l = bpy.data.lights.new("sun", "SUN"); l.energy = e
        o = bpy.data.objects.new("sun", l); o.rotation_euler = [math.radians(a) for a in rot]; sc.collection.objects.link(o)
    cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"; cam.ortho_scale = 1.15
    co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
    co.location = (0, -5, 0); co.rotation_euler = (math.radians(90), 0, 0)
    return sc

for src in srcs:
    sc = setup()
    bpy.ops.import_scene.gltf(filepath=src)
    meshes = [o for o in sc.objects if o.type == "MESH"]
    root = bpy.data.objects.new("root", None); sc.collection.objects.link(root)
    for o in sc.objects:
        if o.parent is None and o is not root and o.type in ("MESH", "EMPTY"): o.parent = root
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
    dims = hi - lo
    order = sorted(range(3), key=lambda i: dims[i])   # 얇은, 중간, 긴
    axes = [Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))]
    # 새 좌표: x = 중간 축, y = 얇은 축(카메라 방향), z = 긴 축
    rot = Matrix((axes[order[1]], axes[order[0]], axes[order[2]]))
    if rot.determinant() < 0: rot[0] = -rot[0]
    if keep: rot = Matrix.Identity(3)
    s = 1.0 / dims[order[2]]
    c = (lo + hi) / 2
    root.matrix_world = Matrix.Scale(s, 4) @ rot.to_4x4() @ Matrix.Translation(-c)
    sc.render.filepath = os.path.join(out, os.path.splitext(os.path.basename(src))[0] + ".png")
    bpy.ops.render.render(write_still=True)
    print("rendered", sc.render.filepath, "dims", tuple(round(d, 3) for d in dims))
