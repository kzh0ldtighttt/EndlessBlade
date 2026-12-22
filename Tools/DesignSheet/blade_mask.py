"""칼날 GLB의 정투영 실루엣 하나로 연마 HUD 마스크와 양피지 윤곽선을 함께 만든다(칼끝 오른쪽 가로 배치, 탱 끝까지) — 재사용.
완성 검 윤곽에서 자르면 가드·손잡이에 가려진 탱이 빠지므로 개별 칼날 모델(파츠 +y = 칼끝)을 두께 방향으로 눌러 그린다. 가드·손잡이는 모델에 없어 들어가지 않는다.

실행(프로젝트 루트, 시스템 파이썬 + numpy·PIL):
  python Tools/DesignSheet/blade_mask.py <Blade.glb> --mask BladeMask_X.png --line BladeOutline_X.png
  크기: --mask-size 360x44(HUD 아이콘 안쪽 180×22의 2배) --line-size 1024x768 --fill 0.85(윤곽선이 폭에서 차지하는 비율) --width 13(선 두께 px) --color 40,22,10,255
마스크 = 흰색 + 알파. 가장 왼쪽 열 = 탱 끝(연마 지도 길이 0), 가장 오른쪽 열 = 칼끝(1)이라 GrindIconMap이 고르게 나눈다.
"""
import argparse, json, struct
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

SS = 4   # 이 배율로 크게 그린 뒤 줄여 가장자리를 부드럽게 한다

def triangles(path):
    """메시의 (칼끝 방향, 옆 방향) 삼각형들. 옆 방향 부호는 예전 도안 윤곽과 같은 쪽을 보게 맞춘 것."""
    data = open(path, "rb").read()
    n = struct.unpack_from("<I", data, 12)[0]
    doc, body = json.loads(data[20:20 + n]), data[28 + n:]
    assert len(doc["meshes"]) == 1, "메시가 1개여야 함"
    assert not any(k in node for node in doc["nodes"] for k in ("matrix", "rotation", "scale", "translation")), "노드 변환이 있음"
    def read(i, kind, width):
        a = doc["accessors"][i]; v = doc["bufferViews"][a["bufferView"]]
        size = np.dtype(kind).itemsize * width; step = v.get("byteStride", size)
        raw = np.frombuffer(body, np.uint8, (a["count"] - 1) * step + size, v.get("byteOffset", 0) + a.get("byteOffset", 0))
        rows = np.lib.stride_tricks.as_strided(raw, (a["count"], size), (step, 1))
        return np.ascontiguousarray(rows).view(kind).reshape(-1, width)
    out = []
    for p in doc["meshes"][0]["primitives"]:
        pos = read(p["attributes"]["POSITION"], "<f4", 3)
        kind = {5121: "<u1", 5123: "<u2", 5125: "<u4"}[doc["accessors"][p["indices"]]["componentType"]]
        out.append(pos[read(p["indices"], kind, 1).reshape(-1, 3)][:, :, [1, 0]])
    return np.concatenate(out)

def silhouette(tris, size, length, pad):
    """캔버스(SS배) 가운데에 비율을 유지해 채운 실루엣. length = 폭에서 차지할 비율, pad = 가장자리 여백(px)."""
    w, h = size
    lo, hi = tris.min((0, 1)), tris.max((0, 1))
    s = min((w * length - 2 * pad) / (hi - lo)[0], (h - 2 * pad) / (hi - lo)[1]) * SS
    pts = (tris - (lo + hi) / 2) * s + (w * SS / 2, h * SS / 2)
    img = Image.new("L", (w * SS, h * SS), 0)
    d = ImageDraw.Draw(img)
    for t in pts: d.polygon([tuple(p) for p in t], fill=255)
    return img

def save(alpha, size, color, path):
    img = Image.new("RGBA", size, tuple(color[:3]) + (0,))
    img.putalpha(alpha.resize(size, Image.BOX).point(lambda v: v * color[3] // 255))
    img.save(path)
    print(path, size, "알파 범위", img.getchannel("A").getbbox())

pair = lambda v: tuple(map(int, v.split("x")))
a = argparse.ArgumentParser()
a.add_argument("glb"); a.add_argument("--mask", required=True); a.add_argument("--line", required=True)
a.add_argument("--mask-size", type=pair, default=(360, 44)); a.add_argument("--line-size", type=pair, default=(1024, 768))
a.add_argument("--fill", type=float, default=0.85); a.add_argument("--width", type=int, default=13)
a.add_argument("--color", type=lambda v: tuple(map(int, v.split(","))), default=(40, 22, 10, 255))
a = a.parse_args()
tris = triangles(a.glb)
save(silhouette(tris, a.mask_size, 1, 2), a.mask_size, (255, 255, 255, 255), a.mask)
solid = silhouette(tris, a.line_size, a.fill, a.width)
half = a.width * SS // 2
grow, shrink = solid, solid
for _ in range(half // 4): grow, shrink = grow.filter(ImageFilter.MaxFilter(9)), shrink.filter(ImageFilter.MinFilter(9))
save(ImageChops.subtract(grow, shrink).filter(ImageFilter.GaussianBlur(SS)), a.line_size, a.color, a.line)
