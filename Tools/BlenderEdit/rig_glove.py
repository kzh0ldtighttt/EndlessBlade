"""장갑 GLB(정적 메시)에 손가락 뼈를 달아 스킨 GLB로 내보낸다.

사용: blender -b --factory-startup --python Tools/BlenderEdit/rig_glove.py -- in.glb out.glb [L|R] [pose_test.glb]
- 입력 손 좌표(블렌더): 손목 = 원점, 손가락 = +Y, 손등 = +Z. L은 엄지 +X, R은 엄지 -X(L의 대칭).
- 뼈: hand(손목) + cuff(소매, 손목에서 꺾임) + thumb/index/middle/ring/pinky 각 1~3마디 + 끝점 *_tip(변형 없음, 손끝 위치용).
- 손가락은 위에서부터 메시 연결 성분이 갈라지는 높이로 찾고(용접 후), 가중치는 손가락 축을 따라 관절마다 선형으로 섞는다.
- pose_test.glb를 주면 손가락을 굽힌 정적 복사본을 내보낸다 → Tools/ModelInspect/inspect_glb.py로 렌더해 가중치 확인.
"""
import bpy, bmesh, sys, math
from mathutils import Vector
from mathutils.kdtree import KDTree

argv = sys.argv[sys.argv.index('--') + 1:]
src, dst = argv[0], argv[1]
side = -1.0 if len(argv) > 2 and argv[2].upper() == 'R' else 1.0
pose_out = argv[3] if len(argv) > 3 else None
N = Vector((0, 0, 1))   # 손등 방향

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = ob
ob.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

bm = bmesh.new(); bm.from_mesh(ob.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bm.verts.ensure_lookup_table()
P = [v.co.copy() for v in bm.verts]
adj = [[e.other_vert(v).index for e in v.link_edges] for v in bm.verts]
kd = KDTree(len(P))
for i, p in enumerate(P): kd.insert(p, i)
kd.balance()
X = lambda p: p.x * side

def comp_of(seed, pred):
    if not pred(P[seed]): return set()
    seen = {seed}; st = [seed]
    while st:
        v = st.pop()
        for w in adj[v]:
            if w not in seen and pred(P[w]): seen.add(w); st.append(w)
    return seen

def comps(pred):
    left = set(i for i, p in enumerate(P) if pred(p)); out = []
    while left:
        c = comp_of(next(iter(left)), pred); left -= c; out.append(c)
    return out

top = sorted([c for c in comps(lambda p: p.y > 0.12 and X(p) < 0.07) if len(c) > 10], key=lambda c: sum(X(P[i]) for i in c) / len(c))
assert len(top) == 4, 'fingers found %d' % len(top)
ftips = [max(c, key=lambda i: P[i].y) for c in top]          # pinky, ring, middle, index
ttip = max(range(len(P)), key=lambda i: X(P[i]))
names = ['pinky', 'ring', 'middle', 'index']

def sweep(tip, others, pred_at, t, step, stop):
    best = None
    while True:
        c = comp_of(tip, pred_at(t))
        if any(o in c for o in others) or stop(c): break
        best = c; t -= step
    return best

sets = {}
for n, tip in zip(names, ftips):
    sets[n] = sweep(tip, [o for o in ftips if o != tip] + [ttip], lambda t: (lambda p: p.y > t), 0.12, 0.0025, lambda c: len(c) > 400)
sets['thumb'] = sweep(ttip, ftips, lambda t: (lambda p: X(p) > t), 0.10, 0.0025, lambda c: any(P[i].y > 0.13 or P[i].y < -0.01 for i in c))
tips = dict(zip(names, ftips)); tips['thumb'] = ttip

def axis(c, tip):
    T = P[tip]
    cen = sum((P[i] for i in c), Vector()) / len(c)
    d = (T - cen).normalized()
    for _ in range(2):
        s = [(P[i] - T).dot(d) for i in c]; smin = min(s)
        base = [P[i] for i, si in zip(c, s) if si < smin + 0.012]
        B = sum(base, Vector()) / len(base)
        d = (T - B).normalized()
    return B, T, d

chains = {}
for n in ['thumb', 'index', 'middle', 'ring', 'pinky']:
    B, T, d = axis(sets[n], tips[n])
    if n == 'thumb':
        O = B - d * 0.035; L = (T - O).length
        J = [O, B + d * 0.004, B + d * (T - B).length * 0.52, T - d * 0.003]; hw = [0.014, 0.008, 0.007]; lane = 0.03
    else:
        O = B - d * 0.012; L = (T - O).length
        J = [O, O + d * L * 0.42, O + d * L * 0.70, T - d * 0.003]; hw = [0.010, 0.007, 0.006]; lane = 0.024
    chains[n] = dict(O=O, d=d, J=J, js=[(j - O).dot(d) for j in J[:3]], hw=hw, lane=lane)
    print('chain', n, 'verts', len(sets[n]), 'joints', ' '.join('(%.3f,%.3f,%.3f)' % tuple(j) for j in J))

arm = bpy.data.armatures.new('GloveRig'); rig = bpy.data.objects.new('GloveRig', arm)
bpy.context.scene.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active = rig; rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.edit_bones
hand = eb.new('hand'); hand.head = (0, 0, 0); hand.tail = (0, 0.06, 0); hand.align_roll(N)
cuff = eb.new('cuff'); cuff.head = (0, 0, 0); cuff.tail = (0, -0.06, 0); cuff.parent = hand; cuff.align_roll(N)   # 팔뚝(소매): 손은 손잡이에 둔 채 손목에서 꺾임
for n, ch in chains.items():
    parent = hand
    for k in range(3):
        b = eb.new('%s%d' % (n, k + 1)); b.head = ch['J'][k]; b.tail = ch['J'][k + 1]; b.parent = parent; b.use_connect = k > 0; b.align_roll(N); parent = b
    t = eb.new(n + '_tip'); t.head = ch['J'][3]; t.tail = ch['J'][3] + ch['d'] * 0.01; t.parent = parent; t.use_connect = True; t.use_deform = False; t.align_roll(N)
bpy.ops.object.mode_set(mode='OBJECT')

owner = {}
for n, c in sets.items():
    for i in c: owner.setdefault(i, n)

def chain_weights(ch, s):
    p = [min(1.0, max(0.0, (s - j) / (2 * h) + 0.5)) for j, h in zip(ch['js'], ch['hw'])]
    return [1 - p[0], p[0] - p[1], p[1] - p[2], p[2]]

W = []
for i, p in enumerate(P):
    n = owner.get(i)
    if n is None:
        best = None
        for m, ch in chains.items():
            s = (p - ch['O']).dot(ch['d']); perp = (p - ch['O'] - ch['d'] * s).length
            if s > -ch['hw'][0] and perp < ch['lane'] and (best is None or perp < best[0]): best = (perp, m)
        n = best[1] if best else None
    if n is None: W.append({'hand': 1.0}); continue
    ch = chains[n]; s = (p - ch['O']).dot(ch['d']); w = chain_weights(ch, s)
    if n == 'thumb' and s < ch['js'][2]:   # 엄지 영역에 딸려 온 손바닥 가장자리(축에서 26~34mm 밖)는 손목 뼈에 맡겨, 엄지를 맞세워도 손바닥 안으로 끌려가지 않게
        keep = min(1.0, max(0.0, (0.034 - (p - ch['O'] - ch['d'] * s).length) / 0.008))
        w = [1 - keep * (1 - w[0])] + [keep * x for x in w[1:]]
    W.append({'hand': w[0], n + '1': w[1], n + '2': w[2], n + '3': w[3]})

for w, p in zip(W, P):   # 손목(원점) 앞뒤 2.5cm에 걸쳐 손 → 소매로 넘김
    c = min(1.0, max(0.0, 0.5 - p.y / 0.05))
    if c > 0 and w.get('hand'): w['cuff'] = w['hand'] * c; w['hand'] *= 1 - c

groups = {b.name: ob.vertex_groups.new(name=b.name) for b in arm.bones if b.use_deform}
for v in ob.data.vertices:
    for g, val in W[kd.find(v.co)[1]].items():
        if val > 1e-3: groups[g].add([v.index], val, 'REPLACE')
ob.parent = rig
ob.modifiers.new('Armature', 'ARMATURE').object = rig
counts = {g: sum(1 for w in W if w.get(g, 0) > 0.5) for g in groups}
print('weights', counts)

bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_image_format='AUTO', export_tangents=False, export_skins=True, export_def_bones=False, export_animations=False)
print('exported', dst)

if pose_out:   # 굽힌 자세 확인용 정적 복사본
    curl = {1: 55, 2: 75, 3: 50}
    for pb in rig.pose.bones:
        if pb.name[-1:] in '123' and not pb.name.endswith('_tip'):
            k = int(pb.name[-1]); pb.rotation_mode = 'XYZ'
            pb.rotation_euler.x = -math.radians(curl[k] * (0.6 if pb.name.startswith('thumb') else 1.0))
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    o2 = bpy.data.objects.new('GlovePosed', me2); bpy.context.scene.collection.objects.link(o2)
    bpy.ops.object.select_all(action='DESELECT'); o2.select_set(True)
    bpy.ops.export_scene.gltf(filepath=pose_out, export_format='GLB', export_image_format='AUTO', export_tangents=False, use_selection=True)
    print('posed', pose_out)
