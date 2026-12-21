"""연마대 숫돌 축 고정부(2026-12-21, 참고 UI/References/GrindStation/GrindStation_Reference.png): 기존 베어링 블록을 감싸는 금속 클램프 + 상판 밑판 + 볼트 4개.
좌표는 GrindStation 루트 로컬(Unity, m)로 잡고 블렌더로 바꿔 만든다(Unity (x, y, z) = 블렌더 (-x, -z, y)). 씬에선 GrindStation의 자식으로 위치·회전 0에 둔다.
  클램프: 축 방향 x0~x1, 블록 옆면(|z| block~outer)을 타고 밑판에서 올라와 축봉(반지름 rod) 위를 아치(inner~outer)로 감싼다.
  밑판: 상판(받침대) 윗면을 광선으로 찾아 그 위에 둔다. 금속 질감 = GrindCrank.glb 재질, 면마다 금속 판 UV 영역(PATCH)에 평면 투영.
실행(프로젝트 루트):
  blender -b --factory-startup --python Tools/BlenderEdit/grind_bracket.py -- <GrindStation.glb> <GrindCrank.glb> <out.glb>
"""
import sys, math
import bpy, bmesh
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
station_path, crank_path, dst = a[:3]

AXLE_Y, ROD = 0.66, 0.027            # 축 높이, 축봉 반지름 + 틈(축봉 0.025)
BLOCK_TOP, BLOCK_Z = 0.639, 0.045    # 기존 베어링 블록 윗면·반폭(grind_station_fix.py bearing)
OUTER = 0.058                        # 클램프 바깥 반지름(= 다리 바깥 |z|)
CLAMP_X = (0.775, 0.825)
PLATE_X, PLATE_Z, PLATE_T = (0.742, 0.858), 0.078, 0.012   # 받침대 끝 보(윗면 x 0.74~0.86, 양옆은 숫돌 홈·끝 바깥이라 빔) 안쪽
BOLTS = [(x, z) for x in (0.753, 0.847) for z in (-0.066, 0.066)]
PATCH = (0.45, 0.04, 0.85, 0.18)     # GrindCrank 기본색의 금속 판 영역(u0, v0, u1, v1)

def B(x, y, z): return Vector((-x, -z, y))   # Unity 루트 로컬 → 블렌더

bpy.ops.wm.read_factory_settings(use_empty=True)
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=station_path)
station = [o for o in bpy.data.objects if o not in before and o.type == "MESH"][0]
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=crank_path)
crank = [o for o in bpy.data.objects if o not in before and o.type == "MESH"][0]
material = crank.data.materials[0]
bpy.context.view_layer.update()

deps = bpy.context.evaluated_depsgraph_get()
tops = []
for x in PLATE_X:
    for z in (-PLATE_Z, PLATE_Z):
        hit, loc, *_ = bpy.context.scene.ray_cast(deps, B(x, 2.0, z), Vector((0, 0, -1)))
        if hit: tops.append(loc.z)
assert len(tops) == 4, "밑판 모서리가 받침대 밖: %s" % tops
base = max(tops) - 0.002   # 보 윗면이 조금 기울어 있어 살짝 묻는다
print("support top under plate:", ["%.3f" % t for t in tops], "-> plate bottom %.3f" % base)
plate_top = base + PLATE_T

bm = bmesh.new()
side_uv = {}   # 밀어 만든 옆면: 고리 둘레 길이·x를 이어 펴서 곡면 무늬가 끊기지 않게

def box(x0, x1, y0, y1, z0, z1):
    vs = [bm.verts.new(B(x, y, z)) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
        bm.faces.new([vs[i] for i in f])

def extrude(profile, x0, x1):
    """profile = (z, y) 고리(한 방향). x0~x1로 밀어 닫힌 기둥을 만든다."""
    f0 = [bm.verts.new(B(x0, y, z)) for z, y in profile]
    f1 = [bm.verts.new(B(x1, y, z)) for z, y in profile]
    n = len(profile)
    bm.faces.new(f0)
    bm.faces.new(list(reversed(f1)))
    length = [0.0]
    for i in range(1, n + 1):
        length.append(length[-1] + (Vector(profile[i % n]) - Vector(profile[i - 1])).length)
    for i in range(n):
        j = (i + 1) % n
        f = bm.faces.new([f0[j], f0[i], f1[i], f1[j]])
        side_uv[f] = [(length[i + 1], 0.0), (length[i], 0.0), (length[i], x1 - x0), (length[i + 1], x1 - x0)], length[n]

def arc(r, a0, a1, steps=12):
    return [(r * math.cos(math.radians(a0 + (a1 - a0) * k / steps)), AXLE_Y + r * math.sin(math.radians(a0 + (a1 - a0) * k / steps))) for k in range(steps + 1)]

box(PLATE_X[0], PLATE_X[1], base, plate_top, -PLATE_Z, PLATE_Z)
clamp = [(OUTER, plate_top)] + arc(OUTER, 0, 180) + [(-OUTER, plate_top), (-BLOCK_Z, plate_top), (-BLOCK_Z, BLOCK_TOP), (-ROD, BLOCK_TOP)] \
        + arc(ROD, 180, 0) + [(ROD, BLOCK_TOP), (BLOCK_Z, BLOCK_TOP), (BLOCK_Z, plate_top)]
extrude(clamp, *CLAMP_X)
for x, z in BOLTS:   # 육각 볼트 머리
    hexa = [(z + 0.007 * math.cos(math.radians(60 * k)), 0) for k in range(6)]
    ring0 = [bm.verts.new(B(x + 0.007 * math.sin(math.radians(60 * k)), plate_top, z + 0.007 * math.cos(math.radians(60 * k)))) for k in range(6)]
    ring1 = [bm.verts.new(B(x + 0.007 * math.sin(math.radians(60 * k)), plate_top + 0.006, z + 0.007 * math.cos(math.radians(60 * k)))) for k in range(6)]
    bm.faces.new(list(reversed(ring0))); bm.faces.new(ring1)
    for k in range(6):
        j = (k + 1) % 6
        bm.faces.new([ring0[k], ring0[j], ring1[j], ring1[k]])

bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
uv = bm.loops.layers.uv.new("UVMap")
u0, v0, u1, v1 = PATCH
for f in bm.faces:   # 면마다 평면 투영: 긴 축 → u, 짧은 축 → v, 금속 판 영역에 비율 유지로 맞춤
    if f in side_uv:
        coords, total = side_uv[f]
        s = (u1 - u0) / total
        for l, (c, w) in zip(f.loops, coords): l[uv].uv = (u0 + c * s, v0 + w * s)
        continue
    n = f.normal
    axes = (1, 2) if abs(n.x) > 0.5 else (0, 2) if abs(n.y) > 0.5 else (0, 1)
    pts = [(l.vert.co[axes[0]], l.vert.co[axes[1]]) for l in f.loops]
    lo = [min(p[i] for p in pts) for i in (0, 1)]; ext = [max(1e-4, max(p[i] for p in pts) - lo[i]) for i in (0, 1)]
    long_first = ext[0] >= ext[1]
    s = min((u1 - u0) / max(ext), (v1 - v0) / min(ext))
    for l, p in zip(f.loops, pts):
        a2, b2 = (p[0] - lo[0], p[1] - lo[1]) if long_first else (p[1] - lo[1], p[0] - lo[0])
        l[uv].uv = (u0 + a2 * s, v0 + b2 * s)

mesh = bpy.data.meshes.new("GrindBracket")
bm.to_mesh(mesh); bm.free()
obj = bpy.data.objects.new("GrindBracket", mesh)
bpy.context.scene.collection.objects.link(obj)
mesh.materials.append(material)
for o in (station, crank): bpy.data.objects.remove(o)
for o in bpy.context.scene.objects: o.select_set(o == obj)
print("triangles", sum(len(p.vertices) - 2 for p in mesh.polygons))
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True, export_image_format="AUTO")
