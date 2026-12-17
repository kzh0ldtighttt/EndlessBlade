"""FloorTile.glb -> 저폴리 타일(돌판 윗면 9개 평면 + V자 줄눈). 텍스처 없는 메시 GLB를 쓴다.
UV는 원본 아틀라스를 그대로 가리키므로 유니티에서 원본 FloorTile 머티리얼을 연결해 쓴다.

실행: python Tools/LowPolyTile/low_poly_tile.py <원본.glb> <출력.glb> [윤곽 허용오차 mm=4.5]
필요: numpy
"""
import json, pathlib, struct, sys, zlib
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent / 'GlbTextures'))
sys.dont_write_bytecode = True
from glb_textures import read_glb

SCALE = 2000.0            # 모델 1 = 2m(씬 스케일 2) -> mm
EDGE_DROP = 20.0          # 윗면에서 이만큼 내려간 높이로 잘라 돌판 윤곽을 잡는다(mm). 처진 모서리가 있어 작게 잡으면 윤곽이 파인다
INNER_DEPTH, OUTER_DEPTH = 62.0, 110.0   # 타일 안쪽 줄눈 / 타일끼리 만나는 줄눈 깊이(mm)
NEAR = 0.03               # 윤곽점이 돌판 옆선에서 이 안이면 그 옆의 줄눈으로 내려간다(모델 단위)
DT = {5121: 'u1', 5123: 'u2', 5125: 'u4', 5126: 'f4'}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}


def accessor(doc, blob, i):
    a = doc['accessors'][i]; v = doc['bufferViews'][a['bufferView']]; n = NC[a['type']]; dt = np.dtype(DT[a['componentType']])
    assert v.get('byteStride', n * dt.itemsize) == n * dt.itemsize, '인터리브 버퍼는 지원하지 않음'
    return np.frombuffer(blob, dt, a['count'] * n, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(a['count'], n)


def uv_charts(n, F):
    par = np.arange(n)
    def root(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for a, b, c in F: par[root(b)] = root(a); par[root(c)] = root(a)
    return np.array([root(a) for a in F[:, 0]])


def surface_points(P, UV, F, area, density):
    """면적에 비례해 표면 위 점을 뽑는다: 위치, uv, 삼각형 번호."""
    rng = np.random.default_rng(0)
    t = np.repeat(np.arange(len(F)), np.ceil(area * density).astype(int))
    r = np.sqrt(rng.random(len(t)))[:, None]; s = rng.random(len(t))[:, None]
    mix = lambda V: V[F[t, 0]] * (1 - r) + V[F[t, 1]] * r * (1 - s) + V[F[t, 2]] * r * s
    return mix(P), mix(UV), t


def simplify(pts, tol):
    """닫힌 윤곽선의 Douglas-Peucker."""
    def dp(a, b):
        if b - a < 2: return []
        d = pts[b % len(pts)] - pts[a]; q = pts[a + 1:b] - pts[a]
        e = np.abs(q[:, 0] * d[1] - q[:, 1] * d[0]) / max(np.hypot(*d), 1e-9); k = a + 1 + int(e.argmax())
        return dp(a, k) + [k] + dp(k, b) if e.max() > tol else []
    i = int(np.argmax(np.hypot(*pts.T))); pts = np.roll(pts, -i, 0)
    j = int(np.argmax(np.hypot(*(pts - pts[0]).T)))
    return pts[[0] + dp(0, j) + [j] + dp(j, len(pts))]


def outline(P, F, center, level, tol):
    """메시를 높이 level로 잘라, 돌판 중심에서 각도별로 처음 만나는 단면을 윤곽으로 잡고 단순화한다(x->z 방향)."""
    tri = P[F]; s = tri[:, :, 1] > level; tri = tri[s.any(1) & ~s.all(1)]; seg = []
    for t in tri:
        seg.append([(a + (b - a) * (level - a[1]) / (b[1] - a[1]))[[0, 2]] for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])) if (a[1] > level) != (b[1] > level)])
    seg = np.array(seg) - center; p, d = seg[:, 0], seg[:, 1] - seg[:, 0]; n = 240; pts = []
    for a in (np.arange(n) + .5) / n * 2 * np.pi:
        u = np.array([np.cos(a), np.sin(a)]); den = u[0] * d[:, 1] - u[1] * d[:, 0]; den = np.where(np.abs(den) < 1e-12, 1e-12, den)
        r = (p[:, 0] * d[:, 1] - p[:, 1] * d[:, 0]) / den; k = (p[:, 0] * u[1] - p[:, 1] * u[0]) / den
        pts.append(u * r[(r > .05) & (k >= -1e-6) & (k <= 1 + 1e-6)].min())
    return center + simplify(np.array(pts), tol)


def ear_clip(p):
    idx = list(range(len(p))); out = []; cr = lambda a, b, c: (b[0]-a[0])*(c[1]-a[1]) - (b[1]-a[1])*(c[0]-a[0])
    while len(idx) > 3:
        best = None
        for k in range(len(idx)):
            i, j, l = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            if cr(p[i], p[j], p[l]) <= 1e-12: continue
            if any(cr(p[i], p[j], p[m]) >= 0 and cr(p[j], p[l], p[m]) >= 0 and cr(p[l], p[i], p[m]) >= 0 for m in idx if m not in (i, j, l)): continue
            d = np.hypot(*(p[i] - p[l]))
            if best is None or d < best[0]: best = (d, k, (i, j, l))
        assert best, '윤곽이 꼬여 있음'
        out.append(best[2]); idx.pop(best[1])
    return out + [tuple(idx)]


def affine(A, B):
    return np.linalg.lstsq(np.c_[A, np.ones(len(A))], B, rcond=None)[0]


def build(P, UV, F, tol_mm):
    e = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); L = np.linalg.norm(e, axis=1); fn = e / np.maximum(L, 1e-12)[:, None]
    chart = uv_charts(len(UV), F); S, SU, st = surface_points(P, UV, F, L / 2, 4e5); sn, sc = fn[st], chart[st]
    up = sn[:, 1] > .7; base = np.median(S[up, 1]); near = S[:, 1] > base - OUTER_DEPTH * 1.2 / SCALE
    V, N, T, I = [], [], [], []; stats = []
    def add(pos, nor, uv, tris):
        o = sum(map(len, V)); V.append(np.asarray(pos)); N.append(np.asarray(nor)); T.append(np.asarray(uv)); I.extend([[o + k for k in t] for t in tris])
    grid = [(r, c) for r in range(3) for c in range(3)]; tops, rings = {}, {}
    for r, c in grid:
        ctr = np.array([c - 1, r - 1]) / 3.0; tops[r, c] = np.median(S[up & (np.abs(S[:, [0, 2]] - ctr) < .13).all(1), 1])
        rings[r, c] = outline(P, F, ctr, tops[r, c] - EDGE_DROP / SCALE, tol_mm / SCALE)
    # 줄눈 중심선: 마주 보는 두 돌판 옆선의 가운데. 타일 경계는 ±0.5 고정.
    cols = lambda ax, g: [rings[q] for q in grid if q[1 - ax] == g]
    line = [[-.5] + [(np.mean([v[:, ax].max() for v in cols(ax, g)]) + np.mean([v[:, ax].min() for v in cols(ax, g + 1)])) / 2 for g in (0, 1)] + [.5] for ax in (0, 1)]
    for r in range(3):
        for c in range(3):
            ctr = np.array([c - 1, r - 1]) / 3.0; cell = (np.abs(S[:, [0, 2]] - ctr) < 1 / 6 + .012).all(1) & near
            m = cell & up; y = tops[r, c]; ring = rings[r, c]; k = len(ring)
            # 윗면: 돌판 UV 조각 하나에 맞춘 평면
            mm = m & (np.abs(S[:, [0, 2]] - ctr) < .14).all(1); main = np.bincount(sc[mm]).argmax(); mm = m & (sc == main) & (S[:, 1] > y - EDGE_DROP / SCALE)
            A = affine(S[mm][:, [0, 2]], SU[mm]); res = np.abs(np.c_[S[mm][:, [0, 2]], np.ones(mm.sum())] @ A - SU[mm]).max(1)
            # glTF는 오른손 좌표라 x->z로 도는 윤곽은 아래를 향한다: 뒤집어 위를 보게 한다.
            add(np.c_[ring[:, 0], np.full(k, y), ring[:, 1]], np.tile([0, 1, 0], (k, 1)), np.c_[ring, np.ones(k)] @ A, [t[::-1] for t in ear_clip(ring)])
            # 옆면: 윤곽에서 줄눈 중심선까지 내려간다. 이웃 돌판의 옆면과 같은 선에서 만나 틈이 없다.
            lo, hi = ring.min(0), ring.max(0); bot = ring.copy(); dep = np.full(k, np.inf)
            for ax, g in ((0, c), (1, r)):
                for side, sel in ((g, ring[:, ax] < lo[ax] + NEAR), (g + 1, ring[:, ax] > hi[ax] - NEAR)):
                    bot[sel, ax] = line[ax][side]; dep[sel] = np.minimum(dep[sel], OUTER_DEPTH if side in (0, 3) else INNER_DEPTH)
            assert np.isfinite(dep).all(), f'줄눈 쪽이 정해지지 않은 윤곽점 {(ring[~np.isfinite(dep)] - ctr) * SCALE}'
            top3 = np.c_[ring[:, 0], np.full(k, y), ring[:, 1]]; bot3 = np.c_[bot[:, 0], base - dep / SCALE, bot[:, 1]]
            pool = np.where(cell & ~(sn[:, 1] < -.5))[0]
            for i in range(k):
                j = (i + 1) % k; Q = np.array([top3[i], top3[j], bot3[j], bot3[i]])
                tris = [t for t in ((0, 1, 2), (0, 2, 3)) if np.linalg.norm(np.cross(Q[t[1]] - Q[t[0]], Q[t[2]] - Q[t[0]])) > 1e-7]
                nor = sum(np.cross(Q[t[1]] - Q[t[0]], Q[t[2]] - Q[t[0]]) for t in tris); nor /= np.linalg.norm(nor)
                if nor[[0, 2]] @ (ring[i] + ring[j] - 2 * ctr) < 0: nor = -nor; tris = [t[::-1] for t in tris]
                # 원본 옆면에서 가장 가까운 점들의 UV를 한 조각 안에서 맞춘다.
                g = np.array([(a, b) for a in (.1, .3, .5, .7, .9) for b in (.05, .25, .45, .65)])
                X = Q[0] * ((1-g[:, :1])*(1-g[:, 1:])) + Q[1] * (g[:, :1]*(1-g[:, 1:])) + Q[2] * (g[:, :1]*g[:, 1:]) + Q[3] * ((1-g[:, :1])*g[:, 1:])
                ok = pool[sn[pool] @ nor > .25]; d = ((X[:, None] - S[ok][None]) ** 2).sum(2); hit = ok[d.argmin(1)]
                best = np.bincount(sc[hit]).argmax(); w = sc[hit] == best
                same = ok[sc[ok] == best]; d = ((X[:, None] - S[same][None]) ** 2).sum(2); hit = same[d.argmin(1)]
                ex = Q[1] - Q[0]; ex /= np.linalg.norm(ex); ey = np.cross(nor, ex); loc = lambda Z: (Z - Q[0]) @ np.c_[ex, ey]
                M = affine(loc(S[hit]), SU[hit]); uv = np.c_[loc(Q), np.ones(4)] @ M
                a, b = SU[same].min(0), SU[same].max(0); stats.append((w.mean(), np.sqrt(d.min(1)).mean() * SCALE, np.maximum(a - uv, uv - b).max() * 1024))
                add(Q, np.tile(nor, (4, 1)), np.clip(uv, a, b), tris)
            print(f'돌판 {r},{c}: 윤곽점 {k}, 윗면 y {y*SCALE-300:.1f}mm, 윗면 UV 오차 중앙 {np.median(res)*1024:.2f}px 95% {np.percentile(res,95)*1024:.1f}px')
    s = np.array(stats); print(f'옆면 {len(s)}장: 대표 조각 비율 중앙 {np.median(s[:,0]):.2f}, 원본까지 거리 평균 {s[:,1].mean():.1f}mm, UV가 조각을 벗어난 양 95% {np.percentile(s[:,2],95):.1f}px')
    I = np.array(I); used, inv = np.unique(I, return_inverse=True)   # 줄눈 교차점에서 합쳐진 면이 남긴 안 쓰는 정점 제거
    return np.vstack(V)[used], np.vstack(N)[used], np.vstack(T)[used], inv.reshape(I.shape)


def check(P0, V, N, I):
    """자체 점검: 크기 유지, 퇴화 삼각형 없음, 면과 노멀 방향 일치, 아래를 보는 면 없음."""
    c = np.cross(V[I[:, 1]] - V[I[:, 0]], V[I[:, 2]] - V[I[:, 0]]); a = np.linalg.norm(c, axis=1)
    assert (a > 1e-8).all(), '퇴화 삼각형'; assert ((c * N[I[:, 0]]).sum(1) > 0).all(), '면과 노멀이 반대'
    assert (N[:, 1] > -1e-6).all(), '아래를 보는 면'; assert np.allclose(np.abs(V[:, [0, 2]]).max(0), .5), '타일 폭이 2m가 아님'
    assert V[:, 1].max() <= P0[:, 1].max(), '원본보다 높음'


def flat_normal_png():
    chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 1, 1, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(b'\0\x80\x80\xff')) + chunk(b'IEND', b'')


def write_glb(path, V, N, T, I):
    """1픽셀 노멀맵 재질을 넣어 glTFast가 원본처럼 탄젠트를 계산하게 한다(씬에서는 원본 머티리얼로 바꿔 쓴다).
    TANGENT를 직접 쓰면 glTFast 변환(z만 반전)에서 방향이 뒤집혀 요철 명암이 달라진다."""
    V, N, T = (x.astype('<f4') for x in (V, N, T)); idx = I.astype('<u2').ravel(); parts = [V.tobytes(), N.tobytes(), T.tobytes(), idx.tobytes(), flat_normal_png()]
    blob = b''; views = []
    for k, p in enumerate(parts): views.append({'buffer': 0, 'byteOffset': len(blob), 'byteLength': len(p), **({'target': 34963 if k == 3 else 34962} if k < 4 else {})}); blob += p + b'\0' * (-len(p) % 4)
    acc = [{'bufferView': k, 'componentType': 5126, 'count': len(V), 'type': t} for k, t in enumerate(('VEC3', 'VEC3', 'VEC2'))] + [{'bufferView': 3, 'componentType': 5123, 'count': len(idx), 'type': 'SCALAR'}]
    acc[0].update(min=V.min(0).tolist(), max=V.max(0).tolist())
    doc = {'asset': {'version': '2.0', 'generator': 'low_poly_tile.py'}, 'scene': 0, 'scenes': [{'nodes': [0]}], 'nodes': [{'mesh': 0, 'name': 'FloorTileLow'}], 'buffers': [{'byteLength': len(blob)}], 'bufferViews': views, 'accessors': acc,
           'images': [{'bufferView': 4, 'mimeType': 'image/png'}], 'textures': [{'source': 0}], 'materials': [{'name': 'TangentHelper', 'normalTexture': {'index': 0}}],
           'meshes': [{'name': 'FloorTileLow', 'primitives': [{'attributes': {'POSITION': 0, 'NORMAL': 1, 'TEXCOORD_0': 2}, 'indices': 3, 'material': 0}]}]}
    js = json.dumps(doc).encode(); js += b' ' * (-len(js) % 4)
    pathlib.Path(path).write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(js) + len(blob)) + struct.pack('<I4s', len(js), b'JSON') + js + struct.pack('<I4s', len(blob), b'BIN\0') + blob)


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    doc, blob = read_glb(sys.argv[1]); pr = doc['meshes'][0]['primitives'][0]
    P, UV = (accessor(doc, blob, pr['attributes'][k]).astype(float) for k in ('POSITION', 'TEXCOORD_0')); F = accessor(doc, blob, pr['indices']).reshape(-1, 3).astype(int)
    V, N, T, I = build(P, UV, F, float(sys.argv[3]) if len(sys.argv) > 3 else 4.5); check(P, V, N, I); write_glb(sys.argv[2], V, N, T, I)
    print(f'삼각형 {len(F)} -> {len(I)}, 정점 {len(P)} -> {len(V)}, {sys.argv[2]}')
