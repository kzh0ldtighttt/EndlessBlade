"""열린 통 구멍 검사: 안쪽 25개 지점에서 사방(아래 포함)으로 광선 14,400개 → 위쪽 입구가 아닌 곳으로 빠져나가면 구멍.
실행: blender -b --factory-startup --python Tools/BlenderEdit/check_holes.py -- <모델.glb>
열린 경계 엣지 0이어도 관통 틈(바닥 판자 사이 등)이 있을 수 있어 따로 돌린다."""
import bpy, sys, math, bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=sys.argv[sys.argv.index("--")+1])
o = [x for x in bpy.context.scene.objects if x.type=="MESH"][0]
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
vs = [v.co.copy() for v in bm.verts]
bvh = BVHTree.FromBMesh(bm)
top = max(v.z for v in vs)
# 입구 반지름: 맨 위 5% 꼭짓점 중 가장 안쪽
rim = min(math.hypot(v.x, v.y) for v in vs if v.z > top - 0.05*top)
print("top %.3f rim_inner %.3f" % (top, rim))
holes = []
N = 0
for pz in [0.15, 0.3, 0.45, 0.6, 0.72]:
    for px, py in [(0,0), (0.12,0), (-0.12,0), (0,0.12), (0,-0.12)]:
        p = Vector((px, py, pz*top))
        for i in range(48):
            for k in range(-8, 4):
                el = k * math.pi / 24; az = i * 2*math.pi/48
                d = Vector((math.cos(el)*math.cos(az), math.cos(el)*math.sin(az), math.sin(el)))
                N += 1
                hit = bvh.ray_cast(p, d)
                if hit[0] is None:
                    if d.z > 1e-6:
                        t = (top - p.z) / d.z; q = p + d*t
                        if math.hypot(q.x, q.y) < rim: continue
                    holes.append((p, d))
                    continue
                # 바깥을 향한 면을 안에서 맞히면(=뒷면) 표시만
print("rays", N, "escaped(holes)", len(holes))
# 구멍 방향을 벽 위치로 환산
from collections import Counter
c = Counter()
for p, d in holes:
    # 벽 반지름 0.3 지점 높이·각도
    a = d.x*d.x + d.y*d.y
    if a < 1e-9: c[("floor", round(p.z,2))] += 1; continue
    b = 2*(p.x*d.x + p.y*d.y); cc = p.x*p.x + p.y*p.y - 0.29**2
    t = (-b + math.sqrt(b*b - 4*a*cc)) / (2*a); q = p + d*t
    c[(round(q.z/0.05)*0.05, round(math.degrees(math.atan2(q.y,q.x))/30)*30)] += 1
for k, v in sorted(c.items(), key=lambda x: -x[1])[:25]: print("hole near z=%s ang=%s : %d" % (k[0], k[1], v))
