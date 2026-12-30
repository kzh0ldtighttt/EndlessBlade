"""GLB 여러 개를 같은 조명·카메라로 나란히 렌더(블렌더 백그라운드). 금속 텍스처 보정의 전/후/기준 비교용.

실행:
  "C:/Program Files/Blender Foundation/Blender 5.1/blender.exe" -b --factory-startup --python Tools/GlbTextures/metal_review.py -- <out.png> <a.glb> [b.glb ...] [--views fl,br,top] [--cell 480] [--metal]

열 = 모델, 행 = 시점(fl 앞 왼쪽 위, br 뒤 오른쪽 위, front, back, top, low 아래에서). 모델마다 가장 긴 대각선을 같은 크기로 맞춘다.
반사는 블렌더 내장 interior.exr(실내)이고 태양광 2개. Unity 화면과 같지 않으니 재질끼리의 비교로만 쓴다.
--metal: 재질 대신 metallic 채널을 흰색으로 칠해 쇠 마스크를 확인한다.
"""
import sys, os, math
import bpy
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
def opt(name, default):
    if name not in argv: return default
    i = argv.index(name); v = argv[i + 1]; del argv[i:i + 2]
    return v
views, cell = opt("--views", "fl,br,top").split(","), int(opt("--cell", "480"))
metal = "--metal" in argv
out, *files = [a for a in argv if a != "--metal"]

turn = lambda yaw, tilt: Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Rotation(math.radians(yaw), 4, "Z")
VIEWS = {"fl": turn(35, 25), "br": turn(215, 25), "front": turn(0, 0), "back": turn(180, 0), "side": turn(90, 5), "top": turn(0, 80), "low": turn(35, -30)}

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE"
sc.view_settings.view_transform = "Standard"
models = []
for f in files:
    old = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=f)
    meshes = [o for o in set(bpy.data.objects) - old if o.type == "MESH"]
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    lo, hi = (Vector([fn(p[i] for p in pts) for i in range(3)]) for fn in (min, max))
    models.append(([(o, o.matrix_world.copy()) for o in meshes], (lo + hi) / 2, 0.98 / (hi - lo).length))
if metal:
    for m in bpy.data.materials:
        if not m.node_tree: continue
        nt = m.node_tree; b = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if not b: continue
        e = nt.nodes.new("ShaderNodeEmission"); s = b.inputs["Metallic"]
        if s.is_linked: nt.links.new(s.links[0].from_socket, e.inputs[0])
        else: e.inputs[0].default_value = (s.default_value,) * 3 + (1,)
        nt.links.new(e.outputs[0], next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL").inputs[0])

for r, view in enumerate(views):
    for c, (ms, mid, k) in enumerate(models):
        place = Matrix.Translation((c, 0, -r)) @ VIEWS[view] @ Matrix.Scale(k, 4) @ Matrix.Translation(-mid)
        for o, world in ms:
            d = bpy.data.objects.new(o.name, o.data); sc.collection.objects.link(d); d.matrix_world = place @ world
for ms, _, _ in models:
    for o, _ in ms: bpy.data.objects.remove(o)

w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
nt = w.node_tree; bg = nt.nodes["Background"]
env = nt.nodes.new("ShaderNodeTexEnvironment")
env.image = bpy.data.images.load(os.path.join(bpy.utils.system_resource("DATAFILES"), "studiolights", "world", "interior.exr"))
nt.links.new(env.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 0.8
sc.render.film_transparent = True
for rot, e in (((50, 0, 30), 2.5), ((60, 0, -60), 1)):
    l = bpy.data.lights.new("sun", "SUN"); l.energy = e; l.use_shadow = False   # 옆 칸 모델의 그림자가 지지 않게
    o = bpy.data.objects.new("sun", l); o.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(o)
cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"; cam.ortho_scale = max(len(files), len(views))
co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
co.location = ((len(files) - 1) / 2, -10, -(len(views) - 1) / 2); co.rotation_euler = (math.pi / 2, 0, 0)
sc.render.resolution_x, sc.render.resolution_y = cell * len(files), cell * len(views)
sc.render.filepath = os.path.abspath(out)
bpy.ops.render.render(write_still=True)
print("saved", out)
