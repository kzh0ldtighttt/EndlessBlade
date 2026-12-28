"""광택 재질에서 빛을 돌려 가며 숨은 요철을 본다(블렌더 백그라운드). 텍스처·노멀 맵은 그대로, 금속 0.9·거칠기 0.3으로 바꿔 연마된 상태를 흉내 낸다.
실행: blender.exe -b --factory-startup --python Tools/ModelInspect/light_sweep.py -- <out.png> <가운데 y> <폭 m> <a.glb> [b.glb ...]
행 = 모델 × (앞, 뒤), 열 = 빛 방향 5개. 감상 모드의 대신은 아니며 사용자 확인을 돕는 용도.
"""
import sys, os, math, bpy, numpy as np
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index("--") + 1:]; out, cy, w = os.path.abspath(a[0]), float(a[1]), float(a[2]); rows = []; W, H = 560, 360
for path in a[3:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=os.path.abspath(path)); sc = bpy.context.scene
    for m in bpy.data.materials:
        b = m.node_tree.nodes["Principled BSDF"]
        for k, v in (("Metallic", .9), ("Roughness", .3)):
            for l in list(b.inputs[k].links): m.node_tree.links.remove(l)
            b.inputs[k].default_value = v
    sc.view_settings.view_transform = "Standard"; wd = bpy.data.worlds.new("w"); sc.world = wd; wd.use_nodes = True; wd.node_tree.nodes["Background"].inputs[0].default_value = (.3, .3, .3, 1)
    sc.render.resolution_x, sc.render.resolution_y = W, H; cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); cam.data.type = "ORTHO"; cam.data.ortho_scale = w; sc.collection.objects.link(cam); sc.camera = cam
    s = bpy.data.lights.new("s", "SUN"); s.energy = 5; s.angle = .15; so = bpy.data.objects.new("s", s); sc.collection.objects.link(so); Z = Vector((0, 0, 1))
    for u in (Vector((-1, 0, 0)), Vector((1, 0, 0))):
        k = Z.cross(u); cam.matrix_world = Matrix.Translation(Z * cy + k * 2) @ Matrix((Z, u, k)).transposed().to_4x4(); row = []
        for d in range(5):
            t = math.radians(d * 72); so.matrix_world = (k + (Z * math.cos(t) + u * math.sin(t)) * 1.1).to_track_quat("Z", "Y").to_matrix().to_4x4()
            sc.render.filepath = out + ".tmp.png"; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(out + ".tmp.png", check_existing=False); row.append(np.array(im.pixels[:]).reshape(H, W, 4)); bpy.data.images.remove(im)
        rows.append(np.concatenate(row, 1))
sheet = np.concatenate(rows[::-1], 0); im = bpy.data.images.new("o", sheet.shape[1], sheet.shape[0]); im.pixels = sheet.ravel().tolist(); im.filepath_raw = out; im.file_format = "PNG"; im.save(); os.remove(out + ".tmp.png")
