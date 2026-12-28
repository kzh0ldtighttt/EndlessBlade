"""칼날 GLB의 색·노멀 텍스처에서 지정한 자리만 둘레 색으로 메운다(시스템 파이썬, numpy·PIL). 정점·UV·재질은 그대로. 2026-12-28 BladeKopis.
실행: python Tools/BlenderEdit/heal_texture.py <in.glb> <out.glb> [--poly color|both "x,y x,y ..."] [--box color|both x0 x1 y0 y1]
  --poly 텍스처 픽셀 다각형, --box 모델 좌표 상자(앞뒤 모두). 둘레에서 안으로 번지게 채운 뒤 주변과 같은 세기의 잔결을 얹는다.
"""
import sys, io, numpy as np
from PIL import Image, ImageDraw, ImageFilter
from glbmesh import Glb
av = sys.argv[1:]; g = Glb(av[0]); S = 1024; P, U = g.pos[g.tri], g.uv[g.tri] * S - .5; masks = {"color": [], "normal": []}; i = 2
def box(b):
    m = np.zeros((S, S), bool); x0, x1, y0, y1 = b
    for p, u in zip(P, U):
        if p[:, 0].max() < x0 or p[:, 0].min() > x1 or p[:, 1].max() < y0 or p[:, 1].min() > y1: continue
        lo, hi = np.floor(u.min(0)).astype(int) - 1, np.ceil(u.max(0)).astype(int) + 2; X, Y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        M = np.array([[*u[k], 1] for k in range(3)]).T
        if abs(np.linalg.det(M)) < 1e-6: continue
        w = np.linalg.solve(M, np.stack([X.ravel(), Y.ravel(), np.ones(X.size)])); q = w.T @ p
        ok = (w.min(0) > -.02) & (q[:, 0] >= x0) & (q[:, 0] <= x1) & (q[:, 1] >= y0) & (q[:, 1] <= y1); m[Y.ravel()[ok], X.ravel()[ok]] = True
    return m
while i < len(av):
    kind, where = av[i], av[i + 1]
    if kind == "--poly":
        im = Image.new("L", (S, S)); ImageDraw.Draw(im).polygon([tuple(map(float, q.split(","))) for q in av[i + 2].split()], fill=255); m = np.array(im) > 0; i += 3
    else: m = box(list(map(float, av[i + 2:i + 6]))); m = np.array(Image.fromarray(m.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(5))) > 0; i += 6
    for k in (("color",) if where == "color" else ("color", "normal")): masks[k].append(m)
im = Image.new("L", (S, S)); [ImageDraw.Draw(im).polygon([tuple(q) for q in u], fill=255) for u in U]; used = np.array(im) > 0   # 섬 밖 여백 색이 날끝으로 번지지 않게 근거에서 뺀다
rng = np.random.default_rng(0); out = {}
for k, ms in masks.items():
    if not ms: continue
    a = np.array(Image.open(io.BytesIO(g.image(g.tex(k)))).convert("RGB")).astype(float); m = np.any(ms, 0); ys, xs = np.nonzero(m); y0, y1, x0, x1 = max(ys.min() - 2, 0), ys.max() + 3, max(xs.min() - 2, 0), xs.max() + 3
    c, h = a[y0:y1, x0:x1].copy(), m[y0:y1, x0:x1]; ring = (np.array(Image.fromarray(h.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(3))) > 0) & ~h
    ring &= used[y0:y1, x0:x1]; c[h] = np.median(c[ring], axis=0); ok = np.pad((h | used[y0:y1, x0:x1]).astype(float), 1)[..., None]; near = lambda q: (q[2:, 1:-1], q[:-2, 1:-1], q[1:-1, 2:], q[1:-1, :-2]); wsum = np.maximum(sum(near(ok)), 1)
    for _ in range(6000):
        n = np.pad(c, ((1, 1), (1, 1), (0, 0))) * ok; c[h] = (sum(near(n)) / wsum)[h]
    if k == "color": c[h] += np.array(Image.fromarray((rng.normal(0, 1, h.shape) * 40 + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8))).astype(float)[h][:, None] / 14 - 128 / 14
    a[y0:y1, x0:x1] = c; b = io.BytesIO(); Image.fromarray(a.round().clip(0, 255).astype(np.uint8)).save(b, "PNG", optimize=True); out[g.tex(k)] = b.getvalue(); print(k, "healed texels", int(m.sum()))
g.save(av[1], out)
