"""SourceArt의 조수 원본을 게임용 프레임으로 맞춘다(512x800, 키 780px, 발바닥 y=796, 머리 가운데 x=256).
원본마다 캔버스와 크기가 달라 그대로 쓰면 방향·걷기/대기가 바뀔 때 키와 발 위치가 튄다.
- 걷기 4방향(Walk/*) → Walk{Side}_{i}.png, 대기 정면(Idle/Front) → IdleFront_{i}.png
- 앞면에 쓰는 프레임(앞·좌·우 걷기, 대기)마다 흰 두께 판용 실루엣 → Mask/{이름}.png(256x400, 흰색 + 알파)
- 표정(Expressions/Front) → Expr_{이름}.png 그대로 복사, placement.json의 대기 프레임별 위치를 맞춘 프레임 기준으로 바꿔 출력
  (center = 그림 가운데 기준 비율(-0.5~0.5, 위 +), size = 그림 크기 비율) → AssistantFace.centers / size에 넣는다.
실행(프로젝트 루트): python Tools/CharacterFrames/walk_frames.py
"""
import json
import shutil
from pathlib import Path
from PIL import Image

SRC = Path("SourceArt/Characters/BlacksmithAssistant")
DST = Path("Assets/_Project/Art/Characters/BlacksmithAssistant")
W, H, TALL, FEET = 512, 800, 780, 796
MASK = (256, 400)


def solid_box(im):
    return im.getchannel("A").point(lambda a: 255 if a > 128 else 0).getbbox()


def fit(path):
    """원본을 맞춘 프레임과, 원본 좌표 → 프레임 좌표 변환(crop 시작, 배율, 붙인 위치)."""
    im = Image.open(path).convert("RGBA")
    box = solid_box(im)
    im = im.crop(box)
    scale = TALL / im.height
    im = im.resize((round(im.width * scale), TALL), Image.LANCZOS)
    head = solid_box(im.crop((0, 0, im.width, TALL // 5)))
    x = W // 2 - (head[0] + head[2]) // 2
    assert x >= 0 and x + im.width <= W, f"{path}: 폭이 캔버스를 넘음"
    out = Image.new("RGBA", (W, H))
    out.paste(im, (x, FEET - TALL))
    return out, (box[0], box[1], scale, x, FEET - TALL)


def save(frame, name, mask):
    frame.save(DST / f"{name}.png")
    if mask:
        (DST / "Mask").mkdir(exist_ok=True)
        white = Image.new("RGBA", frame.size, (255, 255, 255, 255))
        white.putalpha(frame.getchannel("A"))
        white.resize(MASK, Image.LANCZOS).save(DST / "Mask" / f"{name}.png")
    print("->", name)


for side, mask in (("Front", True), ("Rear", False), ("Left", True), ("Right", True)):
    for i, path in enumerate(sorted((SRC / "Walk" / side).glob("*.png")), 1):
        save(fit(path)[0], f"Walk{side}_{i}", mask)

place = json.loads((SRC / "Expressions/Front/placement.json").read_text(encoding="utf-8"))
pw, ph = place["patchSize"]
for i, path in enumerate(sorted((SRC / "Idle/Front").glob("*.png")), 1):
    frame, (cx, cy, s, px, py) = fit(path)
    save(frame, f"IdleFront_{i}", True)
    left, top = place["topLeftByIdleFrame"][path.name]
    x0, y0 = (left - cx) * s + px, (top - cy) * s + py
    w, h = pw * s, ph * s
    print(f"face IdleFront_{i}: center=({(x0 + w / 2) / W - 0.5:.4f}, {0.5 - (y0 + h / 2) / H:.4f}) size=({w / W:.4f}, {h / H:.4f})")

for path in sorted((SRC / "Expressions/Front").glob("*.png")):
    shutil.copy(path, DST / f"Expr_{path.stem}.png")
    print("->", f"Expr_{path.stem}")
