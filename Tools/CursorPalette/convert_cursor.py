"""커서 그림을 화면 효과(EndlessBladeTitlePalette.shader)와 같은 계산으로 변환한다. 하드웨어 커서는 화면 효과를 받지 못하기 때문.
값은 TitleRetroSettings.mat을 환경설정 선택지로 맞춘 기본값(도트 2, 색 32단계, 디더링 32, 색감 1). 환경설정을 바꿔도 커서는 따라 바뀌지 않는다.
메뉴 EndlessBlade/Setup Cursor로 커서를 다시 만들었으면 그 결과를 원본 자리에 두고 다시 실행한다.

준비: pip install pillow numpy
실행: python Tools/CursorPalette/convert_cursor.py <원본.png> <결과.png>
"""
import sys
import numpy as np
from PIL import Image

LUT = "Assets/_Project/Rendering/TitlePalette/Resources/EndlessBladeTitleLut.bytes"
CELL, LEVELS, DITHER = 2, 32, 32


def convert(rgb, lut):
    v = rgb.astype(np.float64) / 255
    t = np.clip((v.max(axis=2) - 0.04) / (0.38 - 0.04), 0, 1)
    v = np.clip(v - (1 - t * t * (3 - 2 * t))[..., None] * np.array([0.013, 0.026, 0.013]), 0, 1)
    v = np.round(v * (LEVELS - 1)) / (LEVELS - 1)
    y, x = np.indices(v.shape[:2]) // CELL
    threshold = np.modf(0.5 * (x & 1) + 0.75 * (y & 1))[0]
    i = np.floor(np.clip(v + ((threshold - 0.375) * DITHER / 255)[..., None], 0, 1) * 63 + 0.5).astype(int)
    return lut[i[..., 2], i[..., 1], i[..., 0], :3]


if __name__ == "__main__":
    lut = np.fromfile(LUT, np.uint8).reshape(64, 64, 64, 4)
    assert lut[60, 60, 60, :3].min() > lut[5, 5, 5, :3].max(), "팔레트 형식이 다름"
    image = np.array(Image.open(sys.argv[1]).convert("RGBA"))
    image[..., :3] = convert(image[..., :3], lut)   # 투명도(윤곽)는 그대로
    Image.fromarray(image).save(sys.argv[2])
    print(sys.argv[2], image.shape, len(np.unique(image[image[..., 3] > 0][:, :3], axis=0)), "색")
