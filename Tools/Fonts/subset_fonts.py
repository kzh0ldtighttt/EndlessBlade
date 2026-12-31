"""번역 표(Resources/Localization/texts.txt)에 쓰인 글자만 담은 일본어·중국어 간체 글꼴을 만든다(빌드 크기: 전체 약 13MB → 수십 KB).
표의 문구를 바꾸면 다시 실행한다. 빠진 글자는 EditMode 테스트 LocalizationTests가 잡는다.

준비: pip install fonttools, 원본 = https://github.com/notofonts/noto-cjk 의 Sans/SubsetOTF/JP·SC (SIL OFL 1.1, Assets/_Project/Art/Fonts/NotoSansCJK-OFL.txt)
실행(프로젝트 루트): python Tools/Fonts/subset_fonts.py <NotoSansJP-Regular.otf> <NotoSansSC-Regular.otf>
"""
import os, sys
from fontTools import subset

ROOT = "Assets/_Project/Resources/Localization/"
rows = [line.split("\t") for line in open(ROOT + "texts.txt", encoding="utf-8").read().splitlines() if line]
for code, name, source in (("ja", "日本語", sys.argv[1]), ("zh-Hans", "简体中文", sys.argv[2])):
    column = rows[0].index(code)
    text = "".join(row[column] for row in rows[1:]) + name + "".join(map(chr, range(0x20, 0x7F))) + "↑…（）：×"
    options = subset.Options()
    options.layout_features = []
    options.hinting = False
    font = subset.load_font(source, options)
    s = subset.Subsetter(options)
    s.populate(text=text)
    s.subset(font)
    subset.save_font(font, ROOT + code + ".otf", options)
    print(code, len(set(text)), "글자", os.path.getsize(ROOT + code + ".otf") // 1024, "KB")
