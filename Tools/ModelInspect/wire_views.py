"""GLB를 앞·옆·뿌리 근접에서 외형(재질)·음영(회색)·와이어프레임으로 렌더(블렌더 백그라운드, EEVEE). 전후 비교용으로 카메라·조명 고정.
실행: blender.exe -b --factory-startup --python Tools/ModelInspect/wire_views.py -- <out_dir> <a.glb> [b.glb ...]
--zoom <가운데 y> <폭 m>을 붙이면 그 구간을 앞뒤로 확대한 zoomfront/zoomback도 만든다.
길이 방향(glTF +y)이 화면 오른쪽. 출력 out_dir/<이름>_{front,back,side,root,tip}_{look,clay,wire}.png. 빨강 = 150도 넘게 접힌 엣지.
"""
import sys, os, math
import bpy, bmesh
from mathutils import Vector, Matrix
argv = sys.argv[sys.argv.index("--") + 1:]
zoom = None
if "--zoom" in argv: i = argv.index("--zoom"); zoom = tuple(map(float, argv[i + 1:i + 3])); del argv[i:i + 3]
out = os.path.abspath(argv[0]); os.makedirs(out, exist_ok=True)   # 상대 경로면 블렌더가 드라이브 루트에 저장함

def flat(name, color):
    m = bpy.data.materials.new(name); m.use_nodes = True; n = m.node_tree.nodes; n.clear()
    e = n.new("ShaderNodeEmission"); e.inputs[0].default_value = (*color, 1); o = n.new("ShaderNodeOutputMaterial")
    m.node_tree.links.new(e.outputs[0], o.inputs[0]); return m

for path in argv[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path, merge_vertices=False)
    sc = bpy.context.scene; ob = next(o for o in sc.objects if o.type == "MESH"); own = ob.data.materials[0]
    name = os.path.splitext(os.path.basename(path))[0]
    sc.render.engine = next(e for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE") if e in [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] or e == "BLENDER_EEVEE")
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.75, .75, .75, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .7
    clay = bpy.data.materials.new("clay"); clay.use_nodes = True; b = clay.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.45, .45, .45, 1); b.inputs["Roughness"].default_value = .45
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    red = bpy.data.curves.new("red", "CURVE"); red.dimensions = "3D"; red.bevel_depth = .0012
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(150):
            s = red.splines.new("POLY"); s.points.add(1)
            for p, v in zip(s.points, e.verts): p.co = (*v.co, 1)
    wm = bpy.data.meshes.new("wire"); bm.to_mesh(wm); bm.free()
    wire = bpy.data.objects.new("wire", wm); sc.collection.objects.link(wire); wire.matrix_world = ob.matrix_world
    mod = wire.modifiers.new("w", "WIREFRAME"); mod.thickness = .0007; mod.use_even_offset = False; mod.offset = 0
    wm.materials.clear(); wm.materials.append(flat("k", (0, 0, 0)))
    redo = bpy.data.objects.new("red", red); red.materials.append(flat("r", (1, 0, 0))); sc.collection.objects.link(redo); redo.matrix_world = ob.matrix_world
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); cam.data.type = "ORTHO"; sc.collection.objects.link(cam); sc.camera = cam
    suns = []
    for e in (2.5, 1.2):
        l = bpy.data.lights.new("s", "SUN"); l.energy = e; l.angle = .1; o = bpy.data.objects.new("s", l); sc.collection.objects.link(o); suns.append(o)
    lo = min((ob.matrix_world @ v.co).z for v in ob.data.vertices); hi = max((ob.matrix_world @ v.co).z for v in ob.data.vertices)
    X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
    # (이름, 오른쪽, 위, 가운데 z, 폭 m, 픽셀)
    for vn, r, u, z, width, px in (("front", Z, -X, 0, 1.04, (1600, 480)), ("back", Z, X, 0, 1.04, (1600, 480)), ("side", Z, -Y, 0, 1.04, (1600, 190)),
                                   ("root", Z, -X, lo + .11, .24, (900, 900)), ("tip", Z, -X, hi - .11, .24, (900, 900)),
                                   *((("zoomfront", Z, -X, *zoom, (1400, 900)), ("zoomback", Z, X, *zoom, (1400, 900))) if zoom else ())):
        k = r.cross(u); cam.matrix_world = Matrix.Translation(Z * z + k * 2) @ Matrix((r, u, k)).transposed().to_4x4()
        cam.data.ortho_scale = width; sc.render.resolution_x, sc.render.resolution_y = px
        for s, d in zip(suns, ((k + u * .9 - r * .6), (k * .5 - u + r * .8))): s.matrix_world = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
        for mode in ("look", "clay", "wire"):
            ob.data.materials[0] = own if mode == "look" else clay
            wire.hide_render = redo.hide_render = mode != "wire"
            sc.render.filepath = os.path.join(out, f"{name}_{vn}_{mode}.png"); bpy.ops.render.render(write_still=True)
print("DONE")
