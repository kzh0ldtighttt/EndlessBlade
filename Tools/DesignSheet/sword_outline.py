"""완성 검 이미지(단색 배경)에서 외형(바깥 윤곽)만 따서 투명 PNG로 저장한다. 도안서 양피지 위에 겹쳐 쓸 윤곽 그림(재사용).

실행(프로젝트 루트, 시스템 파이썬 + PIL):
  python Tools/DesignSheet/sword_outline.py <검 이미지.png> <out.png> --tip up|down [--size 1024x768] [--fill 0.85] [--line 13] [--color 40,22,10,255]
  --tip: 원본 이미지에서 칼끝이 향한 쪽. 결과는 칼끝이 오른쪽인 가로 배치, 가운데, 가로 fill 비율.
  미리보기: --preview <양피지.png> <preview.png> 를 주면 양피지 위에 합성한 그림도 저장한다.
배경 = 왼쪽 위 픽셀 색, 차이 > 18을 검으로 보고 구멍을 메운 뒤 바깥 테두리만 line 픽셀 두께로 남긴다(안쪽 무늬·색은 버림).
"""
import sys
from PIL import Image, ImageChops, ImageFilter, ImageDraw

args = sys.argv[1:]
def opt(name, default):
    if name in args:
        i = args.index(name); v = args[i + 1]; del args[i:i + 2]; return v
    return default
preview = None
if "--preview" in args:
    i = args.index("--preview"); preview = (args[i + 1], args[i + 2]); del args[i:i + 3]
tip = opt("--tip", "up")
W, H = map(int, opt("--size", "1024x768").split("x"))
fill = float(opt("--fill", "0.85"))
line = int(opt("--line", "13"))
color = tuple(int(v) for v in opt("--color", "40,22,10,255").split(","))
src, out = args[0], args[1]

im = Image.open(src).convert("RGB")
bg = Image.new("RGB", im.size, im.getpixel((2, 2)))
mask = ImageChops.difference(im, bg).convert("L").point(lambda v: 255 if v > 18 else 0)
mask = mask.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5))   # 틈 메우기
# 바깥에서 채워 닿지 않는 곳(구멍)은 검으로
outside = mask.copy()
ImageDraw.floodfill(outside, (0, 0), 128)
mask = outside.point(lambda v: 0 if v == 128 else 255)
mask = mask.crop(mask.getbbox())
mask = mask.rotate(-90 if tip == "up" else 90, expand=True)   # 칼끝 → 오른쪽
scale = min(W * fill / mask.width, H * 0.9 / mask.height)
mask = mask.resize((max(1, round(mask.width * scale)), max(1, round(mask.height * scale))), Image.LANCZOS).point(lambda v: 255 if v > 127 else 0)
canvas = Image.new("L", (W, H), 0)
canvas.paste(mask, ((W - mask.width) // 2, (H - mask.height) // 2))
edge = ImageChops.subtract(canvas, canvas.filter(ImageFilter.MinFilter(line | 1)))
edge = edge.filter(ImageFilter.GaussianBlur(0.8))
ink = Image.new("RGBA", (W, H), color[:3] + (0,))
ink.putalpha(edge.point(lambda v: v * color[3] // 255))
ink.save(out)
print("saved", out, mask.size)
if preview:
    paper = Image.open(preview[0]).convert("RGBA").resize((W, H), Image.LANCZOS)
    Image.alpha_composite(paper, ink).save(preview[1])
