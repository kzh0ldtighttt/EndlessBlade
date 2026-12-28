"""긴 엣지를 가운데서 나눠 꼭짓점 간격만 촘촘하게 한다(시스템 파이썬, numpy). 모양·UV·법선·이름은 그대로.
연마 지도·표면 계산이 칼날 꼭짓점 간격을 쓰므로, 평면으로 지은 칼날은 반입 전에 돌린다. 2026-12-28 BladeB.
실행: python Tools/BlenderEdit/split_long_edges.py <in.glb> <out.glb> [최대 길이 m=0.03]
"""
import sys, numpy as np
from glbmesh import Glb
g = Glb(sys.argv[1]); L = float(sys.argv[3]) if len(sys.argv) > 3 else .03
P, U, N, T = list(g.pos), list(g.uv), list(g.nrm), [tuple(t) for t in g.tri]; n0 = len(T)
while True:
    mid = {}; out = []
    def split(a, b):   # 길이만 보고 정하므로 이음매 양쪽이 같은 자리에서 나뉜다(틈 없음)
        if round(float(np.linalg.norm(P[a] - P[b])), 7) <= L: return None
        k = (min(a, b), max(a, b))
        if k not in mid:
            mid[k] = len(P); n = N[a] + N[b]; P.append((P[k[0]] + P[k[1]]) / 2); U.append((U[a] + U[b]) / 2); N.append(n / np.linalg.norm(n))
        return mid[k]
    for a, b, c in T:
        m = [split(a, b), split(b, c), split(c, a)]; k = sum(x is not None for x in m)
        if k == 0: out.append((a, b, c)); continue
        if k == 3: out += [(a, m[0], m[2]), (m[0], b, m[1]), (m[2], m[1], c), (m[0], m[1], m[2])]; continue
        while m[0] is None or (k == 2 and m[1] is None): a, b, c, m = b, c, a, m[1:] + m[:1]
        out += [(a, m[0], c), (m[0], b, c)] if k == 1 else [(m[0], b, m[1]), (a, m[0], m[1]), (a, m[1], c)]
    T = out
    if not mid: break
g.pos, g.uv, g.nrm, g.tri = np.array(P), np.array(U), np.array(N), np.array(T); g.save(sys.argv[2]); print("tris", n0, "->", len(T))
