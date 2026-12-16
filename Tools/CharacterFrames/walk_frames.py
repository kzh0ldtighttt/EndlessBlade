"""SourceArt의 조수 걷기 원본을 게임용 프레임으로 맞춘다(512x800, 키 780px, 발바닥 y=796, 머리 가운데 x=256).
원본마다 캔버스와 크기가 달라 그대로 쓰면 방향이 바뀔 때 키와 발 위치가 튄다.
실행(프로젝트 루트): python Tools/CharacterFrames/walk_frames.py
"""
from pathlib import Path
from PIL import Image

SRC = Path("SourceArt/Characters/BlacksmithAssistant/Walk")
DST = Path("Assets/_Project/Art/Characters/BlacksmithAssistant")
W, H, TALL, FEET = 512, 800, 780, 796


def solid_box(im):
    return im.getchannel("A").point(lambda a: 255 if a > 128 else 0).getbbox()


for side in ("Front", "Rear", "Left", "Right"):
    for i, path in enumerate(sorted((SRC / side).glob("*.png")), 1):
        im = Image.open(path).convert("RGBA")
        im = im.crop(solid_box(im))
        scale = TALL / im.height
        im = im.resize((round(im.width * scale), TALL), Image.LANCZOS)
        head = solid_box(im.crop((0, 0, im.width, TALL // 5)))
        x = W // 2 - (head[0] + head[2]) // 2
        assert x >= 0 and x + im.width <= W, f"{path}: 폭이 캔버스를 넘음"
        out = Image.new("RGBA", (W, H))
        out.paste(im, (x, FEET - TALL))
        out.save(DST / f"Walk{side}_{i}.png")
        print(path, "->", f"Walk{side}_{i}.png", im.size, x)
