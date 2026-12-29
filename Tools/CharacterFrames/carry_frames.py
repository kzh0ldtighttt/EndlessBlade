"""조수의 운반·줍기 그림과 든 파츠 그림을 게임용으로 만든다(그림은 이미 512x800이라 크기는 바꾸지 않음).
- SourceArt/.../CarryWalk/{방향}/frame-0N.png → Carry/{방향}/Walk_N.png
- SourceArt/.../Pickup/{방향}/{ready,stand,half-kneel,floor-grab,bench-grab}.png → Carry/{방향}/{Ready,...}.png
- 발바닥이 걷기 그림과 같은 줄(y 795)에 오도록 위아래로만 몇 픽셀 옮긴다(자세가 바뀔 때 키가 튀지 않게).
- 두께 층 실루엣(Carry/{방향}/Mask/*.png, 256x400)은 최종 알파에서 walk_frames.py와 같은 방식으로 새로 만든다.
- 파츠: SourceArt/.../Parts/{파츠}.png(검수된 예시)가 있으면 그대로, 없으면 Parts/Raw(유니티 메뉴 EndlessBlade/조수 파츠 그림 원본 뽑기, 4배)를 줄여 같은 윤곽선을 입힌다 → Parts/{파츠}.png
새 그림에는 기존 걷기 그림의 임포트 설정(.meta)을 복사한다.
실행(프로젝트 루트): python Tools/CharacterFrames/carry_frames.py [parts]   (parts = 든 물건 그림만. 조수 자세 그림은 건드리지 않음)
"""
import re
import sys
import uuid
from pathlib import Path
import numpy as np
from PIL import Image, ImageChops

SRC = Path("SourceArt/Characters/BlacksmithAssistant")
DST = Path("Assets/_Project/Art/Characters/BlacksmithAssistant")
FEET = 795
POSES = {"ready": "Ready", "stand": "Stand", "half-kneel": "HalfKneel", "floor-grab": "FloorGrab", "bench-grab": "BenchGrab"}


def save(im, path, meta):
    path.parent.mkdir(parents=True, exist_ok=True)
    im.save(path)
    target = Path(f"{path}.meta")
    if not target.exists():
        target.write_text(re.sub(r"guid: \w+", f"guid: {uuid.uuid4().hex}", Path(f"{meta}.meta").read_text(encoding="utf-8"), count=1), encoding="utf-8", newline="\n")


def frame(src, side, name):
    im = Image.open(src).convert("RGBA")
    assert im.size == (512, 800), src
    bottom = np.where((np.array(im.getchannel("A")) > 128).any(axis=1))[0].max()
    out = Image.new("RGBA", im.size)
    out.paste(im, (0, FEET - int(bottom)))
    save(out, DST / "Carry" / side / f"{name}.png", DST / "WalkLeft_1.png")
    white = Image.new("RGBA", im.size, (255, 255, 255, 255))
    white.putalpha(out.getchannel("A"))
    save(white.resize((256, 400), Image.LANCZOS), DST / "Carry" / side / "Mask" / f"{name}.png", DST / "Mask/WalkLeft_1.png")
    print(side, name, "위아래", FEET - int(bottom))


def grow(alpha, radius):
    y, x = np.mgrid[-radius:radius + 1, -radius:radius + 1]
    out = alpha
    for dy, dx in zip(*(v.ravel() for v in (y, x))):
        if 0 < dx * dx + dy * dy <= radius * radius + 1:
            out = ImageChops.lighter(out, ImageChops.offset(alpha, int(dx), int(dy)))
    return out


def outlined(raw):
    """4배 원본에 어두운 선 1px, 흰 테두리 4px을 두르고 줄인다(검수된 예시와 같은 굵기)."""
    im = Image.open(raw).convert("RGBA")
    big = Image.new("RGBA", (im.width + 48, im.height + 48))
    big.paste(im, (24, 24))
    small = (round(big.width / 4), round(big.height / 4))
    big = big.resize((small[0] * 2, small[1] * 2), Image.LANCZOS)
    alpha = big.getchannel("A").point(lambda a: 255 if a > 128 else 0)
    out = Image.new("RGBA", big.size, (255, 255, 255, 0))
    out.putalpha(grow(alpha, 10))
    out.paste((22, 17, 22, 255), (0, 0), grow(alpha, 2))
    out.paste(big.convert("RGB"), (0, 0), alpha)
    out = out.resize(small, Image.LANCZOS)
    return out


for side in () if "parts" in sys.argv[1:] else ("Front", "Rear", "Left", "Right"):
    for i in range(1, 5):
        frame(SRC / "CarryWalk" / side / f"frame-0{i}.png", side, f"Walk_{i}")
    for file, name in POSES.items():
        frame(SRC / "Pickup" / side / f"{file}.png", side, name)

for raw in sorted((SRC / "Parts/Raw").glob("*.png")):
    given = SRC / "Parts" / raw.name
    im = Image.open(given).convert("RGBA") if given.exists() else outlined(raw)
    im = im.crop(im.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox())
    save(im, DST / "Parts" / raw.name, DST / "WalkLeft_1.png")
    print("Parts", raw.stem, im.size, "예시" if given.exists() else "추출")
