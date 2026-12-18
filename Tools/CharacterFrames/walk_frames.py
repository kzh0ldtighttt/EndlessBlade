"""SourceArt의 조수 원본을 게임용 프레임으로 맞춘다(512x800, 키 780px, 발바닥 y=796, 머리 가운데 x=256).
원본마다 캔버스와 크기가 달라 그대로 쓰면 방향·걷기/대기가 바뀔 때 키와 발 위치가 튄다.
- 걷기 4방향(Walk/*) → Walk{Side}_{i}.png, 대기 정면(Idle/Front) → IdleFront_{i}.png
- 대기 뒷모습(Idle/Rear) → IdleRear_{i}.png + Mask/IdleRear_{i}.png. 호흡 프레임끼리 크기가 튀지 않게 한 배율(가장 큰 키 기준)로 맞추고 발바닥·발 가운데를 고정
  (프레임마다 키를 780px로 늘리면 숨 쉴 때 몸 전체가 커졌다 작아짐)
- 앞면에 쓰는 프레임(앞·좌·우 걷기, 대기)마다 흰 두께 판용 실루엣 → Mask/{이름}.png(256x400, 흰색 + 알파)
- 표정(Expressions/Front) → Expr_{이름}.png 그대로 복사, placement.json의 대기 프레임별 위치를 맞춘 프레임 기준으로 바꿔 출력
  (center = 그림 가운데 기준 비율(-0.5~0.5, 위 +), size = 그림 크기 비율) → AssistantFace.centers / size에 넣는다.
실행(프로젝트 루트): python Tools/CharacterFrames/walk_frames.py           (전체)
                   python Tools/CharacterFrames/walk_frames.py rear-idle (대기 뒷모습만)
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


def fit_breathing(paths):
    """호흡 프레임 묶음: 같은 배율(가장 큰 키 = TALL), 발바닥 = FEET. 첫 프레임은 다른 프레임처럼 머리 가운데 = 캔버스 가운데(걷기와 바뀔 때 안 튐),
    나머지는 발 부분(아래 1/8) 가운데를 첫 프레임에 맞춘다(숨 쉴 때 발이 미끄러지지 않음)."""
    ims = [Image.open(p).convert("RGBA") for p in paths]
    boxes = [solid_box(im) for im in ims]
    scale = TALL / max(b[3] - b[1] for b in boxes)
    frames, anchor = [], None
    for path, im, box in zip(paths, ims, boxes):
        im = im.crop(box)
        im = im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)
        feet = solid_box(im.crop((0, im.height * 7 // 8, im.width, im.height)))
        feet_x = (feet[0] + feet[2]) // 2
        if anchor is None:
            head = solid_box(im.crop((0, 0, im.width, TALL // 5)))
            anchor = W // 2 - (head[0] + head[2]) // 2 + feet_x   # 첫 프레임 발 가운데의 캔버스 x
        x = anchor - feet_x
        assert x >= 0 and x + im.width <= W, f"{path}: 폭이 캔버스를 넘음"
        out = Image.new("RGBA", (W, H))
        out.paste(im, (x, FEET - im.height))
        frames.append(out)
    return frames


def rear_idle():
    for i, frame in enumerate(fit_breathing(sorted((SRC / "Idle/Rear").glob("*.png"))), 1):
        save(frame, f"IdleRear_{i}", True)


import sys
if sys.argv[1:] == ["rear-idle"]:
    rear_idle()
    sys.exit()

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

rear_idle()
