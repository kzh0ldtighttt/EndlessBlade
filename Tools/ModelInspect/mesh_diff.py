"""같은 모델의 정리 전·후 GLB 비교(시스템 파이썬, numpy·PIL). 실행: python Tools/ModelInspect/mesh_diff.py <전.glb> <후.glb>
앞(xy)·옆(zy) 실루엣 외곽 편차 mm, 표면 거리 mm, UV 어긋남 px(1024 기준, 표면의 같은 자리), JSON(이름·재질·노드) 동일 여부, 이미지 크기,
런타임이 꼭짓점에서 재는 값: 집게 단면(뿌리+30mm±20), 길이 32구간 윤곽(BladeProfile), 연마 지도 64칸 × 2면(GrindGloss)의 빈 칸·면적, 두 면이 같은 텍셀을 쓰는 UV 겹침.
"""
import sys, os, io, json, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "BlenderEdit"))
from glbmesh import Glb
from PIL import Image, ImageDraw
PX = .0002
def outline(P, ax):
    lo = np.array([-.17, -.52]); size = (int(.34 / PX), int(1.04 / PX)); im = Image.new("L", size); d = ImageDraw.Draw(im)
    for t in (P[:, :, [ax, 1]] - lo) / PX: d.polygon([tuple(p) for p in t], fill=255)
    m = np.array(im) > 0; e = m & ~(np.roll(m, 1, 0) & np.roll(m, -1, 0) & np.roll(m, 1, 1) & np.roll(m, -1, 1))
    ys, xs = np.nonzero(e); return np.c_[xs, ys] * PX + lo
def far(A, B):
    d = np.concatenate([np.sqrt(((a[:, None] - B[None]) ** 2).sum(2).min(1)) for a in np.array_split(A, max(1, len(A) // 400))]); i = d.argmax(); return d[i] * 1000, np.round(A[i] * 1000, 1).tolist(), np.percentile(d, 99) * 1000
def closest(p, T):
    """점마다 가장 가까운 삼각형 위치(무게중심 좌표)."""
    a, b, c = T[:, 0], T[:, 1], T[:, 2]; ab, ac = b - a, c - a; best = np.full(len(T), np.inf); W = np.zeros((len(T), 3))
    n = np.cross(ab, ac); nn = (n * n).sum(1); ap = p - a
    v = (np.cross(ap, ac) * n).sum(1) / nn; w = (np.cross(ab, ap) * n).sum(1) / nn; u = 1 - v - w; ins = (u >= 0) & (v >= 0) & (w >= 0)
    best[ins] = ((ap * n).sum(1) ** 2 / nn)[ins]; W[ins] = np.c_[u, v, w][ins]
    for i, j in ((0, 1), (1, 2), (2, 0)):
        e = T[:, j] - T[:, i]; t = np.clip(((p - T[:, i]) * e).sum(1) / (e * e).sum(1), 0, 1); q = ((T[:, i] + e * t[:, None] - p) ** 2).sum(1); m = (q < best) & ~ins
        best[m] = q[m]; X = np.zeros((m.sum(), 3)); X[:, i] = 1 - t[m]; X[:, j] = t[m]; W[m] = X
    return best, W
def surface(A, B):
    """A 표면 표본에서 B까지: 거리(mm), 같은 방향을 보는 가장 가까운 면에서의 UV 차이(px)."""
    P, Q = A.pos[A.tri], B.pos[B.tri]; nm = lambda T: (lambda n: n / np.linalg.norm(n, axis=1)[:, None])(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]))
    nA, nB = nm(P), nm(Q); ua, ub = A.uv[A.tri], B.uv[B.tri]; D, U = [], []
    for k in range(len(P)):
        for w in ((1/3, 1/3, 1/3), (.7, .15, .15), (.15, .7, .15), (.15, .15, .7)):
            p = (P[k] * np.array(w)[:, None]).sum(0); d, W = closest(p, Q); D.append(np.sqrt(d.min()))
            uv = (ua[k] * np.array(w)[:, None]).sum(0); near = np.nonzero((d < (np.sqrt(d.min()) + 3e-4) ** 2) & (nB @ nA[k] > .5))[0]
            if len(near): U.append(min(np.linalg.norm((ub[i] * W[i][:, None]).sum(0) - uv) for i in near) * 1024)
    return np.array(D) * 1000, np.array(U)
def runtime(g):
    p = g.pos; y0, y1 = p[:, 1].min(), p[:, 1].max(); r = {}
    m = abs(p[:, 1] - (y0 + .03)) <= .02; r["hold center xz / thickness mm"] = np.round([(p[m, 0].min() + p[m, 0].max()) * 500, (p[m, 2].min() + p[m, 2].max()) * 500, np.ptp(p[m, 2]) * 1000], 2).tolist()
    i = np.minimum(31, ((p[:, 1] - y0) / (y1 - y0) * 32).astype(int)); r["profile"] = np.array([[f(p[i == k, a]) if (i == k).any() else np.nan for a in (0, 2) for f in (np.min, np.max)] for k in range(32)]) * 1000
    P = p[g.tri] * [1.4, 1.4, .3]; n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); L = np.linalg.norm(n, axis=1); nz = n[:, 2] / L; use = abs(nz) >= .3   # 파츠 크기(1.4,1.4,0.3) 적용 뒤 법선
    b = np.clip(((P[:, :, 1].mean(1) / 1.4 - y0) / (y1 - y0) * 64).astype(int), 0, 63); area = np.zeros((2, 64)); np.add.at(area, ((nz > 0).astype(int)[use], b[use]), L[use] / 2)
    r["grind area cm2 (-z, +z)"] = np.round(area.sum(1) * 1e4, 1).tolist(); r["grind empty bins (-z, +z)"] = (area == 0).sum(1).tolist()
    a, c = [], []
    cnt = np.zeros((512, 512), np.uint8)
    for t in g.uv[g.tri]:   # 텍셀 중심이 두 삼각형 안에 들면 겹침
        q = t * 512; lo = np.maximum(0, np.floor(q.min(0)).astype(int)); hi = np.minimum(511, np.floor(q.max(0)).astype(int)); X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1) + .5, np.arange(lo[1], hi[1] + 1) + .5)
        ar = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1])
        if abs(ar) < 1e-9: continue
        w0 = ((q[1, 0] - X) * (q[2, 1] - Y) - (q[2, 0] - X) * (q[1, 1] - Y)) / ar; w1 = ((q[2, 0] - X) * (q[0, 1] - Y) - (q[0, 0] - X) * (q[2, 1] - Y)) / ar
        cnt[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1] += (w0 > 1e-6) & (w1 > 1e-6) & (1 - w0 - w1 > 1e-6)
    r["uv overlap texels(512)"] = int((cnt > 1).sum()); r["uv out of 0..1"] = int(((g.uv < 0) | (g.uv > 1)).any(1).sum()); return r
def names(g):
    j = json.loads(json.dumps(g.j)); [j.pop(k, 0) for k in ("accessors", "bufferViews", "buffers")]; [i.pop("bufferView") for i in j["images"]]; return j
if __name__ == "__main__":
    A, B = Glb(sys.argv[1]), Glb(sys.argv[2]); print("##", os.path.basename(sys.argv[2]), "tris", len(A.tri), "->", len(B.tri), "verts", len(A.pos), "->", len(B.pos))
    for n, ax in (("front", 0), ("side", 2)):
        a, b = outline(A.pos[A.tri], ax), outline(B.pos[B.tri], ax); f, h = far(a, b), far(b, a); print(f"silhouette {n}: max {max(f[0], h[0]):.2f} mm at {f[1] if f[0] > h[0] else h[1]}, p99 {max(f[2], h[2]):.2f}")
    for n, x, y in (("before->after", A, B), ("after->before", B, A)):
        d, u = surface(x, y); print(f"surface {n}: max {d.max():.2f} mm p99 {np.percentile(d, 99):.2f} mean {d.mean():.3f} | uv px p50 {np.median(u):.2f} p99 {np.percentile(u, 99):.2f} max {u.max():.1f}")
    print("json same:", names(A) == names(B), "| bounds before", np.round(np.r_[A.pos.min(0), A.pos.max(0)] * 1000, 2).tolist(), "after", np.round(np.r_[B.pos.min(0), B.pos.max(0)] * 1000, 2).tolist())
    print("images", [Image.open(io.BytesIO(g.image(i))).size for g in (A, B) for i in range(len(g.j["images"]))])
    ra, rb = runtime(A), runtime(B); d = np.abs(ra.pop("profile") - rb.pop("profile")); print("profile bins max diff mm x", np.nanmax(d[:, :2]).round(2), "z", np.nanmax(d[:, 2:]).round(2), "empty", int(np.isnan(d).any(1).sum()))
    for k in ra: print(" ", k, ra[k], "->", rb[k])
