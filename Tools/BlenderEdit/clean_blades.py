"""기존 칼날 GLB의 실제 메시 흠만 정리(블렌더 백그라운드, 2026-12-28). 이름·재질·이미지·피벗·축은 그대로 두고 정점·인덱스만 바꾼다.
실행: blender.exe -b --factory-startup --python Tools/BlenderEdit/clean_blades.py -- <in 폴더> <out 폴더> <이름> ...
  BladeA = 균일 과분할 정리(simplify). BladeCleaver = 앞면에 솟은 덩어리를 지우고 원래 평면·모서리로 메움.
  BladeEstoc = 슴베(직육면체)에 솟은 혹을 상자 면으로 눌러 정리.
출력: <이름>.glb, Cleaver는 새로 메운 면을 <이름>_patch.json으로 남김(텍스처 정리용).
"""
import sys, os, json, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh, numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from glbmesh import Glb, weld

a = sys.argv[sys.argv.index("--") + 1:]; src, dst = a[:2]; os.makedirs(dst, exist_ok=True)

def to_bmesh(g):
    """위치로 용접한 bmesh. 모서리(loop)마다 UV와 원본 법선을 레이어로 들고 간다."""
    inv = weld(g.pos); first = np.zeros(inv.max() + 1, int); first[inv] = np.arange(len(inv))
    bm = bmesh.new(); vs = [bm.verts.new(g.pos[i]) for i in first]
    uv = bm.loops.layers.uv.new("uv"); nr = bm.loops.layers.float_vector.new("nrm")
    for t in g.tri:
        f = bm.faces.new([vs[inv[i]] for i in t]); f.smooth = True
        for l, i in zip(f.loops, t): l[uv].uv = g.uv[i]; l[nr] = g.nrm[i]
    bm.normal_update(); return bm, uv, nr

def from_bmesh(g, bm, uv, nr):
    key, pos, uvs, nrm, tri = {}, [], [], [], []
    for f in bm.faces:
        assert len(f.verts) == 3
        for l in f.loops:
            n = l[nr].normalized(); k = (l.vert.index, *(round(c, 6) for c in l[uv].uv), *(round(c, 3) for c in n))
            if k not in key: key[k] = len(pos); pos.append(l.vert.co[:]); uvs.append(l[uv].uv[:]); nrm.append(n[:])
            tri.append(key[k])
    g.pos, g.uv, g.nrm, g.tri = np.array(pos), np.array(uvs), np.array(nrm), np.array(tri).reshape(-1, 3)

def simplify(g, tol_mm=.2, tol_px=1.0, tol_deg=8):
    """불필요한 정점만 이웃 정점으로 접는다. 남는 정점은 원본 위치·UV·법선 그대로이고, 지운 자리의 원본 표본(정점·엣지 가운데·면 가운데)이
    새 면에서 거리 tol_mm, UV tol_px(1024 기준), 법선 tol_deg 안에 있을 때만 접는다(블렌더 Decimate는 UV를 보지 않아 텍스처 직선이 물결침).
    UV 이음매 위 정점, 뿌리·칼끝, 길이 구간마다 가장 바깥 정점(BladeProfile·집게 단면이 꼭짓점으로 재는 값)은 남긴다."""
    P, U, N, inv = g.pos, g.uv * 1024, g.nrm, weld(g.pos); T = {i: tuple(t) for i, t in enumerate(g.tri.tolist())}
    F = [set() for _ in P]; W = {}   # 정점 → 면, 용접 정점 → 원시 정점
    for i, t in T.items():
        for v in t: F[v].add(i)
    for v, w in enumerate(inv): W.setdefault(w, []).append(v)
    y = P[:, 1]; lo, hi = y.min(), y.max(); lock = np.array([len(W[w]) > 1 for w in inv]) | (y < lo + .06) | (y > hi - .02)
    slab = ((y - lo) / (hi - lo) * 95.99).astype(int)
    for s in range(96):
        i = np.nonzero(slab == s)[0]
        if len(i): lock[[i[f(P[i, a])] for a in (0, 2) for f in (np.argmin, np.argmax)]] = True
    smp = {}   # 면 → 그 면이 대신하는 원본 표본 (위치, UV, 법선)
    unit = lambda n: n / np.linalg.norm(n)
    for i, t in T.items():
        smp[i] = []
        for w in ((1, 0, 0), (0, 1, 0), (0, 0, 1), (.5, .5, 0), (0, .5, .5), (.5, 0, .5), (1/3, 1/3, 1/3)):
            w = np.array(w); t_ = list(t); smp[i].append((w @ P[t_], w @ U[t_], unit(w @ N[t_])))
    fn = lambda t: np.cross(P[t[1]] - P[t[0]], P[t[2]] - P[t[0]])
    ua = lambda t: (U[t[1], 0] - U[t[0], 0]) * (U[t[2], 1] - U[t[0], 1]) - (U[t[1], 1] - U[t[0], 1]) * (U[t[2], 0] - U[t[0], 0])
    cos = math.cos(math.radians(tol_deg))
    def attempt(v, u):
        ring = F[v]; gone = [i for i in ring if u in T[i]]
        if len(gone) != 2: return None
        nb = lambda a: {inv[x] for r in W[inv[a]] for i in F[r] for x in T[i]} - {inv[a]}
        if len(nb(v) & nb(u)) != 2: return None
        new = {i: tuple(u if x == v else x for x in T[i]) for i in ring if i not in gone}
        for i, t in new.items():
            a, b = fn(T[i]), fn(t); lb = np.linalg.norm(b)
            if lb < 2e-6 or a @ b < .9 * np.linalg.norm(a) * lb or ua(t) * ua(T[i]) <= 0: return None
            e = max(np.linalg.norm(P[t[k]] - P[t[k - 1]]) for k in range(3))
            if lb / e < .0004 or e > .05: return None   # 실처럼 가는 면, 5cm 넘는 긴 면(연마 지도·표면 굽기가 꼭짓점 간격을 씀) 방지
        S = [s for i in ring for s in smp[i]]; X = np.array([s[0] for s in S]); XU = np.array([s[1] for s in S]); XN = np.array([s[2] for s in S])
        best, own = np.full(len(S), np.inf), np.zeros(len(S), int); err = np.zeros((len(S), 2)); ids = list(new)
        for k, i in enumerate(ids):
            t = list(new[i]); a, b, c = P[t]; n = np.cross(b - a, c - a); nn = n @ n; ap = X - a
            q = np.cross(ap, c - a) @ n / nn; r = np.cross(b - a, ap) @ n / nn; B = np.clip(np.c_[1 - q - r, q, r], 0, None); B /= B.sum(1)[:, None]
            d = np.linalg.norm(B @ P[t] - X, axis=1); m = d < best; best[m] = d[m]; own[m] = k
            nm = B @ N[t]; nm /= np.linalg.norm(nm, axis=1)[:, None]; err[m] = np.c_[np.linalg.norm(B @ U[t] - XU, axis=1), (nm * XN).sum(1)][m]
        if best.max() * 1000 > tol_mm or err[:, 0].max() > tol_px or err[:, 1].min() < cos: return None
        return max(best.max() * 1000 / tol_mm, err[:, 0].max() / tol_px), new, gone, [[S[j] for j in np.nonzero(own == k)[0]] for k in range(len(ids))]
    order = [v for v in range(len(P)) if not lock[v]]
    for step in (.35, .7, 1.0):   # 오차가 작은 것부터
        again = True
        while again:
            again = False
            for v in order:
                if not F[v]: continue
                c = [r for u in {x for i in F[v] for x in T[i]} - {v} if (r := attempt(v, u)) and r[0] <= step]
                if not c: continue
                _, new, gone, own = min(c, key=lambda r: r[0]); again = True
                for i in list(F[v]):
                    for x in T[i]: F[x].discard(i)
                for i in gone: del T[i], smp[i]
                for (i, t), s in zip(new.items(), own):
                    T[i] = t; smp[i] = s
                    for x in t: F[x].add(i)
    tri = np.array(list(T.values())); use = np.unique(tri); m = np.zeros(len(P), int); m[use] = np.arange(len(use))
    print("locked", int(lock.sum()), "of", len(P)); g.pos, g.uv, g.nrm, g.tri = P[use], g.uv[use], N[use], m[tri]

def islands(bm, uv):
    """UV가 이어진 면 묶음 번호."""
    par = {f: f for f in bm.faces}
    def root(f):
        while par[f] is not f: par[f] = par[par[f]]; f = par[f]
        return f
    for e in bm.edges:
        if len(e.link_loops) != 2: continue
        p, q = e.link_loops
        if (p[uv].uv - q.link_loop_next[uv].uv).length < 1e-5 and (p.link_loop_next[uv].uv - q[uv].uv).length < 1e-5: par[root(p.face)] = root(q.face)
    out = {}
    for f in bm.faces: out.setdefault(root(f), []).append(f)
    return list(out.values())

def cleaver(g):
    FLAT, TOL = .0246, .0005   # 앞 평면 높이(깨끗한 정점의 중앙값), 벗어남 허용
    bm, uv, nr = to_bmesh(g)
    clean = np.array([v.co for v in bm.verts if .02 < v.co.y < .28 and v.co.z > 0])
    def bevel(x0, x1):   # 앞 평면 양옆 빗면 z = kx + c (깨끗한 구간에서)
        b = clean[(clean[:, 0] > x0) & (clean[:, 0] < x1)]
        for _ in range(4): k, c = np.polyfit(b[:, 0], b[:, 2], 1); r = np.abs(b[:, 2] - k * b[:, 0] - c); b = b[r <= max(.0004, np.median(r) * 2)]
        return k, c
    planes = [(0, FLAT), bevel(.048, .0735), bevel(-.0735, -.046)]
    ridges = [(FLAT - c) / k for k, c in planes[1:]]; print("bevels", planes[1:], "ridges", ridges)
    which = lambda x: 1 if x > ridges[0] else 2 if x < ridges[1] else 0
    ideal = lambda x: planes[which(x)][0] * x + planes[which(x)][1]
    norm = [Vector((-k, 0, 1)).normalized() for k, _ in planes]
    isl = sorted(islands(bm, uv), key=lambda s: -sum(f.calc_area() for f in s)); front = {}
    for w, n in enumerate(norm): front[w] = max(isl, key=lambda s: sum(f.calc_area() for f in s if f.normal.dot(n) > .97))
    small = {f for s in isl if sum(f.calc_area() for f in s) < .0015 for f in s}
    def off(f):
        c = f.calc_center_median()
        if f in small and -.372 < c.y < .3 and -.05 < c.x < .072 and c.z > .012: return True
        for v in f.verts:
            x, y, z = v.co
            if abs(x) > .071 or z < .006: continue
            d = z - ideal(x)
            if d > TOL and -.368 < y < .28 or d < -TOL and -.366 < y < .28 or d > .0015 and .28 <= y and abs(x) < .04: return True   # 칼끝 경사면은 건드리지 않음
        return False
    bad = {f for f in bm.faces if off(f)}
    for _ in range(4): bad |= {f for f in bm.faces if f not in bad and sum(any(h in bad for h in e.link_faces) for e in f.edges) >= 2}
    uvs = {}
    for w, s in front.items():
        L = [l for f in s if f not in bad for l in f.loops]
        uvs[w] = (np.array([l.vert.co.xy for l in L]), np.array([l[uv].uv for l in L]), {l.vert: l[uv].uv.copy() for l in L})
    def map_uv(w, v):   # 그 면의 원래 UV 섬을 이어 씀: 경계 정점은 원래 UV, 나머지는 가까운 곳의 사상
        P, Q, own = uvs[w]
        if v in own: return own[v]
        p = np.array(v.co.xy); wt = 1 / (((P - p) ** 2).sum(1) + 1e-4)   # 1e-4 = (10 mm)^2
        A = np.c_[P - p, np.ones(len(P))]; M, *_ = np.linalg.lstsq(A * wt[:, None], Q * wt[:, None], rcond=None); return M[2]
    print("deleted faces", len(bad), "area cm2", sum(f.calc_area() for f in bad) * 1e4)
    bmesh.ops.delete(bm, geom=list(bad), context="FACES")
    edge = [e for e in bm.edges if e.is_boundary]; vs = list({v for e in edge for v in e.verts}); ix = {v: i for i, v in enumerate(vs)}
    far = sorted(((abs(v.co.z - ideal(v.co.x)) * 1000, [round(c * 1000, 1) for c in v.co]) for v in vs), reverse=True)[:12]
    print("hole edges", len(edge), "farthest from ideal", far)
    seg = np.array([[*e.verts[0].co.xy, *e.verts[1].co.xy] for e in edge])
    def inside(x, y):
        x1, y1, x2, y2 = seg.T; m = (y1 > y) != (y2 > y); return (np.sum(m & (x < (x2 - x1) * (y - y1) / np.where(m, y2 - y1, 1) + x1)) % 2) == 1
    pts = [v.co.xy.copy() for v in vs]; cons = [(ix[e.verts[0]], ix[e.verts[1]]) for e in edge]; z = [v.co.z for v in vs]
    A2, B2 = seg[:, :2], seg[:, 2:]; D2 = B2 - A2
    def gap(p):   # 구멍 가장자리까지 거리
        t = np.clip(((p - A2) * D2).sum(1) / (D2 * D2).sum(1), 0, 1); return np.linalg.norm(A2 + D2 * t[:, None] - p, axis=1).min()
    for r in ridges:   # 평면과 빗면이 만나는 모서리를 살린다: 구멍 안 모서리 위에 점을 넣고 이어 둠
        prev = None
        for y in np.arange(-.37, .3, .004):
            if not inside(r, y) or gap(np.array((r, y))) < .0012: prev = None; continue
            pts.append(Vector((r, y))); z.append(FLAT)
            if prev is not None: cons.append((prev, len(pts) - 1))
            prev = len(pts) - 1
    V, E, F, ov, *_ = delaunay_2d_cdt(pts, cons, [], 0, 1e-7)
    assert len(V) == len(pts), (len(V), len(pts))   # 구멍 가장자리에 새 점이 생기면 이웃 면과 벌어진다
    allv = vs + [bm.verts.new((p.x, p.y, h)) for p, h in zip(pts[len(vs):], z[len(vs):])]; patch = []
    for f in F:
        c3 = sum((V[i] for i in f), Vector((0, 0))) / 3
        if not inside(c3.x, c3.y): continue
        t = [allv[ov[i][0]] for i in f]
        if (t[1].co - t[0].co).cross(t[2].co - t[0].co).z < 0: t.reverse()
        nf = bm.faces.new(t); nf.smooth = True; nf.normal_update(); w = which(c3.x)
        for l in nf.loops: l[uv].uv = map_uv(w, l.vert); l[nr] = norm[w] if nf.normal.dot(norm[w]) > .995 else nf.normal
        patch.append({"plane": w, "uv": [list(l[uv].uv) for l in nf.loops], "dot": nf.normal.dot(norm[w])})
    print("patch faces", len(patch), "tilted", sum(p["dot"] < .995 for p in patch)); bm.verts.index_update(); bm.normal_update(); from_bmesh(g, bm, uv, nr); bm.free()
    return {"patch": patch}

def estoc(g):
    lo, hi, end = Vector((-.00863, 0, -.00852)), Vector((.0081, 0, .0004)), -.4266
    bm, uv, nr = to_bmesh(g); moved = []
    for v in bm.verts:
        if v.co.y > end: continue
        p = v.co.copy()
        for i in (0, 2):
            p[i] = min(max(p[i], lo[i]), hi[i])
        if (p - v.co).length > .00012: moved.append((p - v.co).length)
        v.co = p
    # 혹이 눌린 자리의 남는 면: 상자 한 면 안에서 겹치거나 가늘어진 엣지를 접는다
    face = lambda v: {(i, s) for i, b in ((0, lo), (2, lo), (0, hi), (2, hi)) for s in ("lo" if b is lo else "hi",) if abs(v.co[i] - b[i]) < 2.5e-4}
    print("moved", len(moved), "max mm", max(moved) * 1000)
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if v.co.y < end], dist=4e-4)
    touched = [v for v in bm.verts if v.co.y < end and v.link_faces]
    for v in touched:
        if not v.is_valid: continue
        side = face(v)
        if len(side) != 1 or not all(side <= face(e.other_vert(v)) for e in v.link_edges): continue
        if len({tuple(round(c, 5) for c in l[uv].uv) for l in v.link_loops}) > 1: continue   # UV 이음매 위 정점은 남김
        bmesh.ops.dissolve_verts(bm, verts=[v])
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], ngon_method="EAR_CLIP")
    bm.normal_update(); bm.verts.index_update(); from_bmesh(g, bm, uv, nr); bm.free()

for name in a[2:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    g = Glb(f"{src}/{name}.glb"); before = len(g.tri); info = None
    if name == "BladeA": simplify(g)
    elif name == "BladeCleaver": info = cleaver(g)
    elif name == "BladeEstoc": estoc(g)
    g.save(f"{dst}/{name}.glb"); print("CLEAN", name, before, "->", len(g.tri), "verts", len(g.pos))
    if info: json.dump(info, open(f"{dst}/{name}_patch.json", "w"))
