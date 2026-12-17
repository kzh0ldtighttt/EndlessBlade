"""FloorTile.glb 윗면을 사각형 UV 한 장(Base Map·Normal Map)으로 굽는다. 2삼각형 평면 + 표준 URP Lit용.
씬 조명은 굽지 않는다: 색 = 원본 색 텍스처 × 형상에서만 계산한 홈 그늘(AO), 노멀 = 원본 메시 노멀 + 원본 노멀맵.
UV: u = glTF x + 0.5(유니티 x는 반대), v = z + 0.5. 노멀맵은 +Y가 +v인 유니티 방식.

실행: python Tools/LowPolyTile/bake_tile_top.py <원본.glb> <출력 폴더> [해상도=1024]
필요: numpy, pillow
"""
import io, pathlib, sys
import numpy as np
from PIL import Image
sys.path[:0] = [str(pathlib.Path(__file__).resolve().parent), str(pathlib.Path(__file__).resolve().parent.parent / 'GlbTextures')]
sys.dont_write_bytecode = True
from glb_textures import read_glb, image_bytes
from low_poly_tile import accessor, OUTER_DEPTH, SCALE

SS = 3                    # 가로·세로 초과 샘플링 배수
AO_REACH = 90.0           # 홈 그늘을 계산할 때 둘러보는 거리(mm)
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 0) ** (1 / 2.4) - .055)
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def raster(P, F, n):
    """위(+y)에서 본 깊이와 삼각형 번호. 행 = z(v), 열 = x(u)."""
    D = np.full((n, n), -np.inf); T = np.full((n, n), -1); X, Z = ((P[:, k] + .5) * n - .5 for k in (0, 2))
    for t, f in enumerate(F):
        x, z, y = X[f], Z[f], P[f, 1]; den = (z[1] - z[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (z[0] - z[2])
        x0, x1, z0, z1 = max(0, int(np.ceil(x.min()))), min(n - 1, int(x.max())), max(0, int(np.ceil(z.min()))), min(n - 1, int(z.max()))
        if abs(den) < 1e-12 or x1 < x0 or z1 < z0: continue
        gx, gz = np.meshgrid(np.arange(x0, x1 + 1), np.arange(z0, z1 + 1))
        a = ((z[1] - z[2]) * (gx - x[2]) + (x[2] - x[1]) * (gz - z[2])) / den; b = ((z[2] - z[0]) * (gx - x[2]) + (x[0] - x[2]) * (gz - z[2])) / den
        d = a * y[0] + b * y[1] + (1 - a - b) * y[2]; cur = D[z0:z1 + 1, x0:x1 + 1]; m = (a >= -1e-9) & (b >= -1e-9) & (a + b <= 1 + 1e-9) & (d > cur)
        cur[m] = d[m]; T[z0:z1 + 1, x0:x1 + 1][m] = t
    return D, T


def bilinear(img, uv):
    h, w = img.shape[:2]; x, y = uv[:, 0] * w - .5, uv[:, 1] * h - .5; i, j = np.floor(x).astype(int), np.floor(y).astype(int); fx, fy = (x - i)[:, None], (y - j)[:, None]
    g = lambda a, b: img[np.clip(b, 0, h - 1), np.clip(a, 0, w - 1)]
    return (g(i, j) * (1 - fx) + g(i + 1, j) * fx) * (1 - fy) + (g(i, j + 1) * (1 - fx) + g(i + 1, j + 1) * fx) * fy


def face_tangents(P, UV, F):
    a, b = P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]; p, q = UV[F[:, 1]] - UV[F[:, 0]], UV[F[:, 2]] - UV[F[:, 0]]
    d = p[:, 0] * q[:, 1] - p[:, 1] * q[:, 0]; d = np.where(np.abs(d) < 1e-12, 1e-12, d)[:, None]
    return (a * q[:, 1:] - b * p[:, 1:]) / d, -(b * p[:, :1] - a * q[:, :1]) / d    # glTF v는 아래로 증가 → 노멀맵 +Y는 -v


def shade(P, UV, N, F, T, base, normal):
    """픽셀마다 원본 색(선형)과 타일 공간 노멀(glTF x, y, z)."""
    n = len(T); col, nor = np.zeros((n, n, 3), 'f4'), np.zeros((n, n, 3), 'f4'); Tu, Bv = face_tangents(P, UV, F)
    for r in range(n):      # 한 줄씩: 메모리 절약
        c = np.where(T[r] >= 0)[0]
        if not len(c): continue
        t = T[r, c]; f = F[t]; A, B, C = P[f[:, 0]], P[f[:, 1]], P[f[:, 2]]; x, z = (c + .5) / n - .5, (r + .5) / n - .5
        den = (B[:, 2] - C[:, 2]) * (A[:, 0] - C[:, 0]) + (C[:, 0] - B[:, 0]) * (A[:, 2] - C[:, 2])
        w0 = ((B[:, 2] - C[:, 2]) * (x - C[:, 0]) + (C[:, 0] - B[:, 0]) * (z - C[:, 2])) / den; w1 = ((C[:, 2] - A[:, 2]) * (x - C[:, 0]) + (A[:, 0] - C[:, 0]) * (z - C[:, 2])) / den
        W = np.c_[w0, w1, 1 - w0 - w1][:, :, None]; uv = (UV[f] * W).sum(1); g = unit((N[f] * W).sum(1))
        tu = unit(Tu[t] - g * (g * Tu[t]).sum(1, keepdims=True)); bv = Bv[t]; bv = unit(bv - g * (g * bv).sum(1, keepdims=True) - tu * (tu * bv).sum(1, keepdims=True))
        s = bilinear(normal, uv) * 2 - 1; col[r, c] = bilinear(base, uv); nor[r, c] = unit(tu * s[:, :1] + bv * s[:, 1:2] + g * s[:, 2:])
    return col, nor


def shrink(a):
    n = len(a) // SS; return a.reshape(n, SS, n, SS, -1).mean((1, 3))


def occlusion(h, mm):
    """높이맵에서 하늘이 보이는 비율. 이웃 타일이 이어지므로 가장자리는 반대편으로 감는다."""
    vis = np.zeros_like(h); K = 16
    for a in np.arange(K) * 2 * np.pi / K:
        s = np.zeros_like(h)
        for d in np.unique(np.round(np.geomspace(1, AO_REACH / mm, 14)).astype(int)):
            dx, dz = int(round(np.cos(a) * d)), int(round(np.sin(a) * d)); L = np.hypot(dx, dz) * mm
            s = np.maximum(s, (np.roll(h, (-dz, -dx), (0, 1)) - h) / L)
        vis += 1 / (1 + s * s)      # cos^2(수평선 각)
    return vis / K


def check(nor, h):
    """돌판 9개의 네 변에서 노멀이 바깥(줄눈 쪽)으로 기우는지 확인한다. 줄눈의 가장 깊은 선부터 돌판 쪽만 본다."""
    n = len(h); c = n // 3; k = c // 6; m = slice(c // 4, -c // 4); bad = []; least = 1
    for r in range(3):
        for q in range(3):
            H, M = h[r*c:(r+1)*c, q*c:(q+1)*c], nor[r*c:(r+1)*c, q*c:(q+1)*c]
            for name, a, v in (('-x', H[m, :k], -M[m, :k, 0]), ('+x', H[m, ::-1][:, :k], M[m, ::-1, 0][:, :k]), ('-z', H[:k, m].T, -M[:k, m, 2].T), ('+z', H[::-1, m][:k].T, M[::-1, m, 2][:k].T)):
                own = np.arange(k)[None] > a.argmin(1)[:, None]; v = v[own & (a < -8) & (a > -60)]; s = v.mean() if len(v) else -1; least = min(least, s)
                if s < .3: bad.append((r, q, name, len(v), round(float(s), 2)))
    assert not bad, f'줄눈 경사 방향이 다름: {bad}'
    print(f'줄눈 경사 방향: 36변 모두 바깥쪽, 가장 약한 변 {least:.2f}')


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8'); out = pathlib.Path(sys.argv[2]); R = int(sys.argv[3]) if len(sys.argv) > 3 else 1024; out.mkdir(parents=True, exist_ok=True)
    doc, blob = read_glb(sys.argv[1]); pr = doc['meshes'][0]['primitives'][0]; mat = doc['materials'][pr['material']]
    P, N, UV = (accessor(doc, blob, pr['attributes'][k]).astype(float) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')); F = accessor(doc, blob, pr['indices']).reshape(-1, 3).astype(int)
    tex = lambda i: np.asarray(Image.open(io.BytesIO(image_bytes(doc, blob, doc['textures'][i]['source']))).convert('RGB')) / 255.0
    base, normal = lin(tex(mat['pbrMetallicRoughness']['baseColorTexture']['index'])), tex(mat['normalTexture']['index'])
    D, T = raster(P, F, R * SS); hit = T >= 0; col, nor = shade(P, UV, N, F, T, base, normal); top = np.median(D[hit])
    h = np.where(hit, (D - top) * SCALE, -OUTER_DEPTH).clip(-OUTER_DEPTH, None); nor[~hit] = (0, 1, 0)   # 뚫린 틈 = 깊고 검은 홈(원본에서도 아래 빈 공간이 검게 보임)
    col, h1, nor = shrink(col), shrink(h)[..., 0], unit(shrink(nor)); ao = occlusion(h1, SCALE / R); check(nor, h1)
    nor[..., 1] = np.maximum(nor[..., 1], .05); nor = unit(nor); save = lambda a, f: Image.fromarray((np.clip(a, 0, 1) * 255).round().astype('u1')[::-1]).save(out / f)   # PNG 첫 줄 = v 1
    save(srgb(col * ao[..., None]), 'FloorTileTop_Base.png'); save(np.dstack([nor[..., 0], nor[..., 2], nor[..., 1]]) * .5 + .5, 'FloorTileTop_Normal.png')
    flat = h1 > -5; print(f'{R}px, 윗면 y {top:.6f}(모델) = {top*SCALE-300:.1f}mm, 뚫린 틈 {100*(~hit).mean():.1f}%')
    print(f'AO 평균: 돌판 {ao[flat].mean():.3f}, 깊은 홈(-40mm 아래) {ao[h1 < -40].mean():.3f} / 돌판 평균 색(sRGB) {np.round(srgb(col[flat].mean(0)) * 255).astype(int)}')
