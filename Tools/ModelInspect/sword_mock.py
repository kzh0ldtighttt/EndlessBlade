"""검 조립 비율 미리보기(2D 합성, 재사용): 칼날·가드·손잡이·장식 그림을 검 안의 실제 크기 비율로 겹쳐 한 장으로 만든다.
새 파츠 후보(VARCO 이미지)를 기존 칼날에 붙였을 때의 크기를 3D 생성 전에 확인하는 용도.

실행(시스템 파이썬 + PIL):
  python Tools/ModelInspect/sword_mock.py <out.png> --blade b.png --guard g.png --handle h.png [--gem j.png] [--label 글자]
        [--blade-len 1.4] [--guard-w 0.5] [--handle-len 0.35] [--gem-h 0.09] [--flip-handle] [--px 600]
  그림: 투명 PNG(compare_render.py --keep --transparent)이면 그대로, 아니면 테두리 색과 다른 부분을 잘라 씀(가장 큰 덩어리, 구멍 메움).
  배치(검 단위, PartDefinition 크기 = 메시 × scale): 칼날 바닥(탕 끝) = 가드 가운데 = 손잡이 위끝, 장식 = 가드 가운데.
  --flip-handle: 손잡이 그림의 위아래를 뒤집음(기존 HandleA·B 모델은 끝장식이 위쪽).
"""
import sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter

args = sys.argv[1:]
def opt(name, default=None):
    if name in args:
        i = args.index(name); v = args[i + 1]; del args[i:i + 2]; return v
    return default
flip = "--flip-handle" in args
args = [a for a in args if a != "--flip-handle"]
blade, guard, handle, gem = opt("--blade"), opt("--guard"), opt("--handle"), opt("--gem")
label = opt("--label", "")
L, GW, HL, JH = float(opt("--blade-len", 1.4)), float(opt("--guard-w", 0.5)), float(opt("--handle-len", 0.35)), float(opt("--gem-h", 0.09))
PX = int(opt("--px", 600))   # 검 단위 1 = PX 픽셀
out = args[0]

def cutout(path):
    im = Image.open(path).convert("RGBA")
    if im.getchannel("A").getextrema()[0] < 250:
        return im.crop(im.getchannel("A").getbbox())
    rgb = im.convert("RGB"); w, h = rgb.size
    border = [rgb.getpixel((x, y)) for x in range(0, w, 8) for y in (0, h - 1)] + [rgb.getpixel((x, y)) for y in range(0, h, 8) for x in (0, w - 1)]
    bg = tuple(sorted(c[i] for c in border)[len(border) // 2] for i in range(3))
    diff = ImageChops.difference(rgb, Image.new("RGB", (w, h), bg)).convert("L")
    thr = 20 if sum(bg) > 150 else 85   # 회색 배경은 짙은 금속과 차이가 작고, 어두운 비네트 배경은 크게
    m = diff.point(lambda v: 255 if v > thr else 0).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
    outside = m.copy(); ImageDraw.floodfill(outside, (0, 0), 128)
    m = outside.point(lambda v: 0 if v == 128 else 255)
    im.putalpha(m)
    return im.crop(m.getbbox())

def scaled(img, w=None, h=None):
    if w: return img.resize((max(1, round(w)), max(1, round(img.height * w / img.width))), Image.LANCZOS)
    return img.resize((max(1, round(img.width * h / img.height)), max(1, round(h))), Image.LANCZOS)

b = scaled(cutout(blade), h=L * PX)
g = scaled(cutout(guard), w=GW * PX)
hd = cutout(handle)
if flip: hd = hd.transpose(Image.FLIP_TOP_BOTTOM)
hd = scaled(hd, h=HL * PX)
W = max(b.width, g.width, hd.width) + 80
socket = 40 + b.height
H = socket + max(g.height // 2, hd.height) + 60
can = Image.new("RGBA", (W, H), (46, 46, 46, 255))
cx = W // 2
can.alpha_composite(hd, (cx - hd.width // 2, socket))
can.alpha_composite(b, (cx - b.width // 2, 40))
can.alpha_composite(g, (cx - g.width // 2, socket - g.height // 2))
if gem:
    j = scaled(cutout(gem), h=JH * PX)
    can.alpha_composite(j, (cx - j.width // 2, socket - j.height // 2))
if label:
    ImageDraw.Draw(can).text((10, H - 24), label, fill=(230, 230, 230, 255))
can.convert("RGB").save(out)
print("saved", out, can.size)
