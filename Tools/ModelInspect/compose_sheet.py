"""이미지 여러 장을 같은 높이로 나란히 붙인 비교판(시스템 파이썬 + PIL).

실행: python Tools/ModelInspect/compose_sheet.py <out.png> <a.png> [b.png ...] [--labels A,B,...] [--height 900]
각 이미지는 배경(왼쪽 위 픽셀 색)과 다른 부분만 잘라 같은 높이로 맞춘다(크기 비교용). 라벨은 아래에 작게.
"""
import sys
from PIL import Image, ImageChops, ImageDraw

args = sys.argv[1:]
def opt(name, default):
    if name in args:
        i = args.index(name); v = args[i + 1]; del args[i:i + 2]; return v
    return default
labels = opt("--labels", "").split(",") if "--labels" in args else []
height = int(opt("--height", "900"))
out, srcs = args[0], args[1:]
tiles = []
for p in srcs:
    im = Image.open(p).convert("RGB")
    bg = Image.new("RGB", im.size, im.getpixel((2, 2)))
    diff = ImageChops.difference(im, bg).convert("L").point(lambda v: 255 if v > 18 else 0)
    box = diff.getbbox() or (0, 0) + im.size
    im = im.crop(box)
    w = max(1, round(im.width * height / im.height))
    tiles.append(im.resize((w, height), Image.LANCZOS))
pad, lab = 60, 50
W = sum(t.width for t in tiles) + pad * (len(tiles) + 1)
sheet = Image.new("RGB", (W, height + pad * 2 + lab), (46, 46, 46))
d = ImageDraw.Draw(sheet)
x = pad
for i, t in enumerate(tiles):
    sheet.paste(t, (x, pad))
    if i < len(labels): d.text((x, height + pad + 10), labels[i], fill=(230, 230, 230))
    x += t.width + pad
sheet.save(out)
print("saved", out, sheet.size)
