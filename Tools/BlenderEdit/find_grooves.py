"""바깥 판자 홈(어두운 세로줄) 각도 찾기: 바깥에서 축으로 광선 → 맞은 면 UV → 색 텍스처 밝기의 지역 최소.
실행: blender -b --factory-startup --python Tools/BlenderEdit/find_grooves.py -- <모델.glb> <높이들(쉼표)> [펼친 밝기 json]
높이는 쇠띠를 피한 판자 구간으로. 세 번째 인자를 주면 각도×높이 밝기표를 저장 → README의 펼친 그림으로 눈 확인.
홈 간격이 비정상(반쪽·누락)이면 판자 구간 행만 골라 다시 찾을 것(README)."""
import bpy, sys, math, json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
a = sys.argv[sys.argv.index("--")+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
o = [x for x in bpy.context.scene.objects if x.type=="MESH"][0]
me = o.data
mat = me.materials[0]
img = None
for l in mat.node_tree.links:
    if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE": img = l.from_node.image
W, H = img.size; px = list(img.pixels)
uvl = me.uv_layers.active.data
me.calc_loop_triangles()
verts = [v.co for v in me.vertices]
tris = [(t.vertices[:], t.loops[:]) for t in me.loop_triangles]
bvh = BVHTree.FromPolygons(verts, [t[0] for t in tris])
def bright(u, v):
    x = int((u % 1) * W) % W; y = int((v % 1) * H) % H
    i = (y * W + x) * 4; return px[i] + px[i+1] + px[i+2]
N = 1440
heights = [float(h) for h in a[1].split(",")]
prof = [0.0] * N
for z in heights:
    for k in range(N):
        t = 2 * math.pi * k / N
        d = Vector((math.cos(t), math.sin(t), 0))
        loc, n, idx, dist = bvh.ray_cast(Vector((0, 0, z)) + d * 1.0, -d)
        if loc is None: continue
        (ia, ib, ic), (la, lb, lc) = tris[idx]
        uv = barycentric_transform(loc, verts[ia], verts[ib], verts[ic], Vector((*uvl[la].uv, 0)), Vector((*uvl[lb].uv, 0)), Vector((*uvl[lc].uv, 0)))
        prof[k] += bright(uv.x, uv.y)
if len(a) > 2:
    rows = []
    for zi in range(10, 96):
        z = zi / 100.0; row = []
        for k in range(0, N, 2):
            t = 2 * math.pi * k / N; d = Vector((math.cos(t), math.sin(t), 0))
            loc, n, idx, dist = bvh.ray_cast(Vector((0, 0, z)) + d * 1.0, -d)
            if loc is None: row.append(0); continue
            (ia, ib, ic), (la, lb, lc) = tris[idx]
            uv = barycentric_transform(loc, verts[ia], verts[ib], verts[ic], Vector((*uvl[la].uv, 0)), Vector((*uvl[lb].uv, 0)), Vector((*uvl[lc].uv, 0)))
            row.append(round(bright(uv.x, uv.y), 3))
        rows.append(row)
    json.dump(rows, open(a[2], "w"))
# 부드럽게 한 뒤 지역 최소(어두운 홈) 찾기
sm = [sum(prof[(k + j) % N] for j in range(-3, 4)) / 7 for k in range(N)]
mean = sum(sm) / N
mins = []
for k in range(N):
    w = 18   # 4.5도 창
    if sm[k] == min(sm[(k + j) % N] for j in range(-w, w + 1)) and sm[k] < mean * 0.85:
        mins.append(k)
ang = [360.0 * k / N for k in mins]
print("GROOVES", json.dumps([round(x, 2) for x in ang]))
print("count", len(ang), "gaps", [round((ang[(i+1) % len(ang)] - ang[i]) % 360, 1) for i in range(len(ang))])
