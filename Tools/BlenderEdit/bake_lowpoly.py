"""VARCO 고해상도 GLB를 저폴리로 감면하고 원본의 색·노멀을 새 UV에 구워 옮긴다(블렌더 백그라운드, 2026-12-28 BladeLeaf).
감면만 하면(reduce_glb.py) 법선이 뭉개져 광택에서 면이 얼룩지고 텍스처 직선이 물결칠 때 쓴다. 정점은 감면 결과 그대로이고 손으로 옮기지 않는다.
실행(절대 경로): blender.exe -b --factory-startup --python Tools/BlenderEdit/bake_lowpoly.py -- <in.glb> <out.glb> <이름> --tris N [--yaw 도] --size 폭 길이 두께 [--sharp 도] [--res 1024]
축·크기 규칙은 reduce_glb.py와 같고(--size = Unity x y z), 피벗은 부피 가운데. ORM은 굽지 않는다(색 + 노멀, metallic 0).
"""
import sys, math, os
import bpy, bmesh
from mathutils import Matrix, Vector

a = sys.argv[sys.argv.index("--") + 1:]; src, dst, name = a[:3]
opt = lambda k, d, n=1: [float(v) for v in a[a.index(k) + 1:][:n]] if k in a else d
tris, yaw, size, sharp, res = int(opt("--tris", [2900])[0]), opt("--yaw", [0])[0], opt("--size", None, 3), opt("--sharp", [25])[0], int(opt("--res", [1024])[0])
assert size and os.path.isabs(dst), "--size와 절대 경로 필요"
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
sc = bpy.context.scene; hi = [o for o in sc.objects if o.type == "MESH"]; assert len(hi) == 1; hi = hi[0]
hi.data.transform(Matrix.Rotation(math.radians(yaw), 4, "Z") @ hi.matrix_world); hi.parent = None; hi.matrix_world = Matrix()

def fit(o):
    v = [p.co for p in o.data.vertices]; lo, up = Vector(map(min, zip(*v))), Vector(map(max, zip(*v))); d = up - lo
    return Matrix.Diagonal((size[0] / d.x, size[2] / d.y, size[1] / d.z, 1)) @ Matrix.Translation(-(lo + up) / 2)
low = hi.copy(); low.data = hi.data.copy(); sc.collection.objects.link(low); low.name = low.data.name = name
bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.triangulate(bm, faces=bm.faces); n = len(bm.faces)
bm.to_mesh(low.data); bm.free()
if "custom_normal" in low.data.attributes: low.data.attributes.remove(low.data.attributes["custom_normal"])
def only(o): bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
only(low); m = low.modifiers.new("d", "DECIMATE"); m.ratio = tris / n; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier="d")
M = fit(low); low.data.transform(M); hi.data.transform(M)   # 두 모델에 같은 변환을 써야 굽기가 맞는다
low.data.shade_smooth(); low.data.set_sharp_from_angle(angle=math.radians(sharp))
w = low.modifiers.new("w", "WEIGHTED_NORMAL"); w.keep_sharp = True; w.weight = 100; bpy.ops.object.modifier_apply(modifier="w")
for u in list(low.data.uv_layers): low.data.uv_layers.remove(u)
low.data.uv_layers.new(name="UVMap"); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.006, area_weight=1); bpy.ops.object.mode_set(mode="OBJECT")

mat = bpy.data.materials.new("material_0"); mat.use_nodes = True; nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]; bsdf.inputs["Metallic"].default_value = 0
low.data.materials.clear(); low.data.materials.append(mat); T = {}
for k, cs in (("color", "sRGB"), ("normal", "Non-Color")):
    im = bpy.data.images.new(k, res, res); im.colorspace_settings.name = cs; t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; T[k] = t
hm = hi.data.materials[0]; hn = hm.node_tree; hb = hn.nodes["Principled BSDF"]; out = next(x for x in hn.nodes if x.type == "OUTPUT_MATERIAL")
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 16; sc.render.bake.margin = 12
only(low); hi.select_set(True)
def bake(kind, key):
    nt.nodes.active = T[key]; bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=.002, max_ray_distance=.006, margin=12)
bake("NORMAL", "normal")
e = hn.nodes.new("ShaderNodeEmission"); hn.links.new(hb.inputs["Base Color"].links[0].from_socket, e.inputs[0]); hn.links.new(e.outputs[0], out.inputs[0])   # 금속 재질은 DIFFUSE로 구우면 검게 나옴
bake("EMIT", "color")
nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(T["color"].outputs[0], bsdf.inputs["Base Color"]); nt.links.new(T["normal"].outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
for t in T.values(): t.image.pack()
only(low); print("BAKED", n, "->", len(low.data.polygons)); bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True, export_image_format="AUTO")
