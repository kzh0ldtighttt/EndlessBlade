"""칼날 한쪽 윤곽(+x)의 계단·물결만 고친다(블렌더 백그라운드). 구간 양옆의 깨끗한 윤곽에 매끈한 곡선을 맞춰 구간 안 날끝 정점을 옮기고,
안쪽 --ramp m까지만 줄어들며 따라가게 한다. UV·재질·이미지·피벗·나머지 정점은 그대로. 2026-12-28 BladeKopis.
실행: blender.exe -b --factory-startup --python Tools/BlenderEdit/smooth_outline.py -- <in.glb> <out.glb> --range y0 y1 --fit a0 a1 b0 b1 [--ramp .012] [--merge .003]
  --range 고칠 구간, --fit 기준으로 삼을 깨끗한 구간 두 개(아래·위). 뒤에 mesh_defects.py·mesh_diff.py로 확인.
"""
import sys, os, argparse
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh, numpy as np
from glbmesh import Glb, weld
p = argparse.ArgumentParser(); p.add_argument("src"); p.add_argument("dst"); p.add_argument("--range", type=float, nargs=2); p.add_argument("--fit", type=float, nargs=4)
p.add_argument("--ramp", type=float, default=.012); p.add_argument("--merge", type=float, default=.003); a = p.parse_args(sys.argv[sys.argv.index("--") + 1:])
g = Glb(a.src); T = g.pos[g.tri]; y0, y1 = a.range

def edge_x(y):
    A, B = T[:, [0, 1, 2]].reshape(-1, 3), T[:, [1, 2, 0]].reshape(-1, 3); m = (A[:, 1] > y) != (B[:, 1] > y); A, B = A[m], B[m]
    return (A[:, 0] + (B[:, 0] - A[:, 0]) * (y - A[:, 1]) / (B[:, 1] - A[:, 1])).max()

ys = np.concatenate([np.linspace(*a.fit[:2], 60), np.linspace(*a.fit[2:], 60)]); xs = np.array([edge_x(y) for y in ys]); mid = ys.mean()
C = np.polyfit(ys - mid, xs, 4); target = lambda y: np.polyval(C, y - mid)
print("fit residual mm max", round(np.abs(target(ys) - xs).max() * 1000, 2))
fade = lambda y: np.clip(min((y - y0) / .02, (y1 - y) / .02), 0, 1)   # 구간 끝은 원래 윤곽으로 이어짐
inv = weld(g.pos); first = np.zeros(inv.max() + 1, int); first[inv] = np.arange(len(inv))
bm = bmesh.new(); vs = [bm.verts.new(g.pos[i]) for i in first]; uv = bm.loops.layers.uv.new("uv"); nr = bm.loops.layers.float_vector.new("nrm")
for t in g.tri:
    f = bm.faces.new([vs[inv[i]] for i in t])
    for l, i in zip(f.loops, t): l[uv].uv = g.uv[i]; l[nr] = g.nrm[i]
bm.normal_update(); jump = []; moved = []
for v in bm.verts:
    x, y, z = v.co
    if not y0 < y < y1: continue
    e = max(edge_x(y - 1e-5), edge_x(y + 1e-5)); lo = min(edge_x(y - 1e-5), edge_x(y + 1e-5)); rim = any((h.link_faces[0].normal.z > 0) != (h.link_faces[1].normal.z > 0) for h in v.link_edges)
    if e - lo > .001 and x > lo - .001: w, d = 1, target(y) - x; jump.append(v)   # 턱의 두 정점은 같은 곡선 위로
    else: w = 1 if rim and e - x < .0015 else np.clip(1 - (e - x) / a.ramp, 0, 1); d = target(y) - e
    if w > 0: v.co.x += w * d * fade(y); moved.append(abs(w * d * fade(y)) * 1000)
print("moved", len(moved), "max mm", round(max(moved), 2), "step verts", len(jump))
rimv = [v for v in bm.verts if y0 < v.co.y < y1 and abs(v.co.x - target(v.co.y)) < .0015]
bmesh.ops.remove_doubles(bm, verts=rimv, dist=a.merge)
# 턱이 있던 자리의 법선에는 옛 단면이 남아 있어, 양옆 띠의 평균 법선으로 바꾼다
grid = np.arange(y0 + .01, y1 - .01, .0005); step = grid[np.argmax(np.abs(np.diff([edge_x(y) for y in grid])))]; print("step y", round(step, 4))
near = [(l, l[nr].z > 0, abs(l.vert.co.y - step), l[nr].copy()) for f in bm.faces for l in f.loops if target(l.vert.co.y) - l.vert.co.x < a.ramp and abs(l.vert.co.y - step) < .035 and abs(l[nr].z) > .3]
for side in (True, False):
    base = sum((n for _, s, d, n in near if s == side and d >= .012), start=near[0][3] * 0)
    for l, s, d, n in near:
        if s == side and d < .012: l[nr] = base.normalized()
# 합쳐진 날끝 정점: 양옆 날끝 정점의 평균 법선 하나로, 같은 섬(30px 안)에서 갈라진 UV도 하나로
tip = [v for v in bm.verts if abs(v.co.x - target(v.co.y)) < .002 and abs(v.co.y - step) < .035]
rim_n = sum((l[nr] for v in tip if abs(v.co.y - step) >= .004 for l in v.link_loops if abs(l[nr].z) <= .3), start=near[0][3] * 0).normalized()
for v in tip:
    if abs(v.co.y - step) >= .004: continue
    old = [(l, l[uv].uv.copy()) for l in v.link_loops]
    for l, u in old:
        same = [q for _, q in old if (q - u).length < 30 / 1024]; l[uv].uv = sum(same, start=u * 0) / len(same); l[nr] = rim_n
bm.normal_update(); bm.verts.index_update(); key, pos, uvs, nrm, tri = {}, [], [], [], []
for f in bm.faces:
    assert len(f.verts) == 3
    for l in f.loops:
        n = l[nr].normalized(); k = (l.vert.index, *(round(c, 6) for c in l[uv].uv), *(round(c, 3) for c in n))
        if k not in key: key[k] = len(pos); pos.append(l.vert.co[:]); uvs.append(l[uv].uv[:]); nrm.append(n[:])
        tri.append(key[k])
g.pos, g.uv, g.nrm, g.tri = np.array(pos), np.array(uvs), np.array(nrm), np.array(tri).reshape(-1, 3); g.save(a.dst); print("SAVED tris", len(g.tri))
