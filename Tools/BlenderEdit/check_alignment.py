"""완성 GLB에서 바깥 홈과 안쪽 홈 각도를 각각 텍스처에서 측정해 짝·차이(도)를 출력(면마다 자기 재질 이미지로 샘플).
실행: blender -b --factory-startup --python Tools/BlenderEdit/check_alignment.py -- <모델.glb>
정렬에 쓴 높이와 다른 높이(전체의 22·30·62·70%)로 잰다."""
import bpy, sys, math, json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
a = sys.argv[sys.argv.index("--")+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
o = [x for x in bpy.context.scene.objects if x.type=="MESH"][0]; me = o.data
imgs = []
for mat in me.materials:
    im = None
    for l in mat.node_tree.links:
        if l.to_socket.name == "Base Color":
            n = l.from_node
            while n.type != "TEX_IMAGE" and n.inputs and n.inputs[0].links: n = n.inputs[0].links[0].from_node
            if n.type == "TEX_IMAGE": im = n.image
    imgs.append((im.size[0], im.size[1], list(im.pixels)))
uvl = me.uv_layers.active.data; me.calc_loop_triangles()
verts = [v.co for v in me.vertices]
tris = [(t.vertices[:], t.loops[:], t.material_index) for t in me.loop_triangles]
bvh = BVHTree.FromPolygons(verts, [t[0] for t in tris])
top = max(v.z for v in verts)
def sample(p, d):
    loc, n, idx, dist = bvh.ray_cast(p, d)
    if loc is None: return None
    (ia, ib, ic), (la, lb, lc), mi = tris[idx]
    uv = barycentric_transform(loc, verts[ia], verts[ib], verts[ic], Vector((*uvl[la].uv, 0)), Vector((*uvl[lb].uv, 0)), Vector((*uvl[lc].uv, 0)))
    W, H, px = imgs[mi]; x = int((uv.x % 1) * W) % W; y = int((uv.y % 1) * H) % H
    i = (y * W + x) * 4; return px[i] + px[i+1] + px[i+2]
N = 720
def profile(inside, zs):
    pr = [0.0] * N
    for z in zs:
        for k in range(N):
            t = 2*math.pi*k/N; d = Vector((math.cos(t), math.sin(t), 0))
            s = sample(Vector((0, 0, z)), d) if inside else sample(Vector((0, 0, z)) + d, -d)
            pr[k] += s or 0
    sm = [sum(pr[(k+j) % N] for j in range(-1, 2)) / 3 for k in range(N)]
    mean = sum(sm) / N
    return [360*k/N for k in range(N) if sm[k] == min(sm[(k+j) % N] for j in range(-20, 21)) and sm[k] < mean*0.9]
zs = [top * f for f in (0.22, 0.30, 0.62, 0.70)]
out_g = profile(False, zs); in_g = profile(True, zs)
pairs = [min(((abs((g - h + 180) % 360 - 180)), h) for h in in_g) for g in out_g]
print("OUT", len(out_g), [round(x, 1) for x in out_g])
print("IN ", len(in_g), [round(x, 1) for x in in_g])
print("diff(deg) per outer groove", [round(p[0], 1) for p in pairs], "max", round(max(p[0] for p in pairs), 1))
