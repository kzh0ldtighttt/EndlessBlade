"""칼날 GLB의 날만 폭(x) 방향으로 늘려 정면 투영 면적을 기준 칼날에 맞춘다(시스템 파이썬, numpy·PIL). 길이(y)·두께(z)·탱·UV·이름·재질은 그대로.
실행: python Tools/BlenderEdit/widen_blade.py <in.glb> <기준.glb> <out.glb> --root -0.42 --blend -0.43 -0.37
--root = 탱과 날의 경계(이 위만 면적을 잼), --blend = 배율이 1에서 최종 값으로 부드럽게 오르는 구간(y). 그 아래(탱)는 정점이 바뀌지 않는다.
"""
import argparse, os, sys, numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from glbmesh import Glb
PX = .0002

def widths(pos, tri):
    """0.2mm 줄마다 정면 실루엣의 폭(m)과 그 줄의 y."""
    lo = np.array([-.17, -.52]); im = Image.new("L", (int(.34 / PX), int(1.04 / PX))); d = ImageDraw.Draw(im)
    for t in (pos[tri][:, :, :2] - lo) / PX: d.polygon([tuple(p) for p in t], fill=255)
    m = np.array(im) > 0
    return m.sum(1) * PX, np.arange(m.shape[0]) * PX + lo[1]

def area(pos, tri, root):
    w, y = widths(pos, tri); return w[y >= root].sum() * PX * 1e4, w.sum() * PX * 1e4, w.max() * 1000

if __name__ == "__main__":
    a = argparse.ArgumentParser(); a.add_argument("src"); a.add_argument("ref"); a.add_argument("out")
    a.add_argument("--root", type=float, required=True); a.add_argument("--blend", type=float, nargs=2, required=True); a = a.parse_args()
    g, r = Glb(a.src), Glb(a.ref); goal = area(r.pos, r.tri, a.root)[0]; y0, y1 = a.blend
    u = np.clip((g.pos[:, 1] - y0) / (y1 - y0), 0, 1); e = u * u * (3 - 2 * u); de = 6 * u * (1 - u) / (y1 - y0)
    def wide(s):
        p = g.pos.copy(); p[:, 0] *= 1 + (s - 1) * e; return p
    lo, hi = 1., 2.
    for _ in range(16):
        s = (lo + hi) / 2
        if area(wide(s), g.tri, a.root)[0] < goal: lo = s
        else: hi = s
    k = 1 + (s - 1) * e; n = g.nrm.copy()   # 늘린 표면의 법선 = 변형 행렬의 역전치
    n[:, 0] /= k; n[:, 1] -= g.pos[:, 0] * (s - 1) * de * n[:, 0]; n /= np.linalg.norm(n, axis=1)[:, None]
    for name, pos, tri in (("전", g.pos, g.tri), ("기준", r.pos, r.tri), ("후", wide(s), g.tri)):
        print(name, "날 면적 %.1f cm2, 탱 포함 %.1f cm2, 최대 폭 %.1f mm" % area(pos, tri, a.root))
    g.pos, g.nrm = wide(s), n; g.save(a.out); print("배율 %.4f" % s, a.out)
