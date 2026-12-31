"""여러 GLB를 같은 조명·배율로 나란히 렌더(블렌더 백그라운드): 정면·측면·사선·밑면 한 장. 광석처럼 여러 종이 서로 구분되는지, 교체 전후가 어떻게 다른지 볼 때.

실행(출력은 절대 경로):
  "C:/Program Files/Blender Foundation/Blender 5.1/blender.exe" -b --factory-startup --python Tools/ModelInspect/lineup_views.py -- <out.png> <a.glb> [b.glb ...] [--views front,side,q45,bottom] [--gray | --silhouette] [--no-normal] [--cell 420]

열 = 모델(적은 순서), 행 = 시점(--views 순서). 크기는 맞추지 않고 원본 배율 그대로라 크기 차이도 보인다.
  시점: front = 긴 축(glTF z) 끝에서, side = 긴 옆면, q45 = 플레이 때처럼 위 사선, top, bottom = 밑면
  --silhouette: 조명 없는 단색(윤곽만 비교), --gray: 재질 대신 회색(실루엣·요철만 비교), --no-normal: 노멀 맵을 끔(게임에서 노멀 맵을 쓰지 않는 원석용)
수치(접점 수·열린 엣지)는 inspect_glb.py.
"""
import sys, math
import bpy
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
def opt(name, default):
    if name not in argv: return default
    i = argv.index(name); v = argv[i + 1]; del argv[i:i + 2]
    return v
views = opt("--views", "front,side,q45,bottom").split(",")
cell = int(opt("--cell", "420"))
shape = "--silhouette" in argv
gray, flat = shape or "--gray" in argv, "--no-normal" in argv
out, *files = [a for a in argv if a not in ("--gray", "--silhouette", "--no-normal")]

# 모델을 돌리는 행렬(카메라 = -y에서 정면, 블렌더 y = 긴 축)
turn = lambda yaw, tilt: Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Rotation(math.radians(yaw), 4, "Z")
VIEWS = {"front": turn(0, 0), "side": turn(90, 0), "q45": turn(60, 30), "top": turn(90, 90), "bottom": turn(90, -90)}

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE"
sc.view_settings.view_transform = "Standard"
mat = bpy.data.materials.new("gray"); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]
bsdf.inputs["Base Color"].default_value = (0.45, 0.45, 0.45, 1); bsdf.inputs["Roughness"].default_value = 0.6
if shape:
    e = mat.node_tree.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (0.02, 0.02, 0.03, 1)
    mat.node_tree.links.new(e.outputs[0], mat.node_tree.nodes["Material Output"].inputs[0])

models, step = [], 0.0
for f in files:
    old = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=f)
    meshes = [o for o in set(bpy.data.objects) - old if o.type == "MESH"]
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    lo, hi = (Vector([fn(p[i] for p in pts) for i in range(3)]) for fn in (min, max))
    step = max(step, (hi - lo).length * 1.02)
    models.append(([(o, o.matrix_world.copy()) for o in meshes], (lo + hi) / 2))
if gray:
    for ms, _ in models:
        for o, _ in ms: o.data.materials.clear(); o.data.materials.append(mat)
if flat:
    for m in bpy.data.materials:
        for l in [l for l in m.node_tree.links if l.to_socket.name == "Normal"] if m.node_tree else []: m.node_tree.links.remove(l)

for r, view in enumerate(views):
    for c, (ms, mid) in enumerate(models):
        place = Matrix.Translation((c * step, 0, -r * step)) @ VIEWS[view] @ Matrix.Translation(-mid)
        for o, world in ms:
            d = bpy.data.objects.new(o.name, o.data); sc.collection.objects.link(d)
            d.matrix_world = place @ world
for ms, _ in models:
    for o, _ in ms: bpy.data.objects.remove(o)

w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.75, 0.78, 0.8, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.6
for rot, e in (((50, 0, 30), 3), ((60, 0, -60), 1)):
    l = bpy.data.lights.new("sun", "SUN"); l.energy = e; l.use_shadow = False   # 옆 칸 모델의 그림자가 지지 않게
    o = bpy.data.objects.new("sun", l); o.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(o)
cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"; cam.ortho_scale = step * max(len(files), len(views))
co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
co.location = ((len(files) - 1) * step / 2, -10 * step, -(len(views) - 1) * step / 2); co.rotation_euler = (math.pi / 2, 0, 0)
sc.render.resolution_x, sc.render.resolution_y = cell * len(files), cell * len(views)
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print("saved", out)
