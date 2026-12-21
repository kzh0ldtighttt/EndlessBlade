"""도안서 윤곽(Outline_*.png, 칼끝 오른쪽 가로 배치)에서 칼날 부분만 채운 마스크를 만든다 — 연마도 아이콘(GrindProgressHud)용, 재사용. 기본 크기 = HUD 아이콘 안쪽 180×22의 2배(같은 비율이라 늘어나지 않음).

실행(프로젝트 루트, 시스템 파이썬 + PIL):
  python Tools/DesignSheet/blade_mask.py <Outline_X.png> <out.png> [--size 360x44] [--margin 8] [--preview preview.png]
윤곽 안쪽을 채운 뒤, 왼쪽 55% 안에서 가장 높은 세로줄을 가드로 보고 그 오른쪽에서 높이가 가드의 75% 아래로 떨어지는 곳부터를 칼날로 자른다.
칼끝(가장 오른쪽 점)과 이어진 덩어리만 남겨(가드의 휜 날개 끝 제외) 가로세로 비율을 유지해 캔버스 가운데에 맞춘다(흰색 + 알파).
"""
import sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter

args = sys.argv[1:]
def opt(name, default):
    if name in args:
        i = args.index(name); v = args[i + 1]; del args[i:i + 2]; return v
    return default
W, H = map(int, opt("--size", "360x44").split("x"))
margin = int(opt("--margin", "8"))
preview = opt("--preview", None)
src, out = args[0], args[1]

line = Image.open(src).getchannel("A").point(lambda v: 255 if v > 40 else 0)
w, h = line.size
outside = line.copy()
ImageDraw.floodfill(outside, (0, 0), 128)
filled = outside.point(lambda v: 0 if v == 128 else 255)   # 선 + 안쪽
px = filled.load()
x0, y0, x1, y1 = filled.getbbox()
count = [sum(1 for y in range(y0, y1) if px[x, y]) for x in range(w)]
span = x1 - x0
guard = max(range(x0, x0 + int(span * 0.55)), key=lambda x: count[x])
start = guard
while start < x1 and count[start] >= count[guard] * 0.75:
    start += 1
start += margin
cut = Image.new("L", (w, h), 0)
cut.paste(filled.crop((start, 0, w, h)), (start, 0))
# 칼끝과 이어진 덩어리만
tip_x = x1 - 1
tip_y = next(y for y in range(h) if cut.getpixel((tip_x, y)))
blob = cut.copy()
ImageDraw.floodfill(blob, (tip_x, tip_y), 200)
blade = blob.point(lambda v: 255 if v == 200 else 0)
blade = blade.crop(blade.getbbox())
s = min((W - 2) / blade.width, (H - 2) / blade.height)
blade = blade.resize((max(1, round(blade.width * s)), max(1, round(blade.height * s))), Image.LANCZOS)
canvas = Image.new("L", (W, H), 0)
canvas.paste(blade, ((W - blade.width) // 2, (H - blade.height) // 2))
img = Image.new("RGBA", (W, H), (255, 255, 255, 0))
img.putalpha(canvas)
img.save(out)
print("saved", out, "guard x", guard, "blade from", start, "of", x0, x1, "size", blade.size)
if preview:
    p = Image.open(src).convert("RGBA")
    d = ImageDraw.Draw(p)
    d.line([(start, 0), (start, h)], fill=(255, 0, 0, 255), width=2)
    d.line([(guard, 0), (guard, h)], fill=(0, 0, 255, 255), width=2)
    big = Image.new("RGBA", (W * 2, H * 2), (60, 60, 60, 255))
    big.alpha_composite(Image.new("RGBA", (W * 2, H * 2), (200, 60, 50, 255)).resize((W * 2, H * 2)), (0, 0)) if False else None
    m = canvas.resize((W * 2, H * 2))
    big.paste((220, 70, 50, 255), (0, 0, W * 2, H * 2), m)
    sheet = Image.new("RGBA", (max(w, W * 2), h + H * 2 + 10), (40, 40, 40, 255))
    sheet.alpha_composite(Image.alpha_composite(Image.new("RGBA", (w, h), (230, 210, 170, 255)), p), (0, 0))
    sheet.alpha_composite(big, (0, h + 10))
    sheet.save(preview)
