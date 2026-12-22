"""타격음 검사: 파일마다 형식·타격 수·앞 무음·클리핑·길이를, 묶음끼리 음량·밝기·울림·유사도를 같은 기준으로 잰다(2026-12-22, 광석별 타격음).
python Tools/SfxLoop/check_hits.py <폴더 또는 wav...> [--groups] [--csv out.csv]
파일 이름 = <재질>_<hit|bonus>_<번호>.wav (hit = 일반음, bonus = 성공음). --groups = 묶음 비교까지(최종 세트용).
하나라도 기준에 못 미치면 종료 코드 1. 소리의 느낌은 재지 못하므로 최종 선택은 들어 보고 할 것. numpy만 사용."""
import sys, wave, csv, itertools
from pathlib import Path
import numpy as np

LENGTH = {"hit": (0.3, 0.4), "bonus": (0.6, 0.9)}   # 초
MAX_LEAD = 0.010        # 앞 무음(초): 최대 진폭의 5%를 처음 넘을 때까지
CLIP = 0.999            # 이 진폭 이상이 3표본 이어지면 클리핑
MAX_RMS_SPREAD = 3.0    # 같은 종류(일반음끼리·성공음끼리) 음량 차(dB)
ORE_RATIO = 1.25        # 재질 사이: 평균 밝기 또는 울림이 이 배율 이상 달라야 함
SAME = 0.9              # 정렬한 두 파형의 상관이 이 이상이면 사실상 같은 소리

def load(path):
    w = wave.open(str(path)); fmt = (w.getframerate(), w.getnchannels(), w.getsampwidth() * 8)
    raw = w.readframes(w.getnframes())
    if fmt[2] == 16: x = np.frombuffer(raw, np.int16) / 32768
    elif fmt[2] == 32: x = np.frombuffer(raw, np.int32) / 2 ** 31
    else: raise ValueError("%s: %dbit는 읽지 못함" % (path, fmt[2]))
    return fmt, x.reshape(-1, fmt[1]).mean(1)

def envelope(x, sr, seconds=0.005):
    n = max(1, int(sr * seconds)); return np.sqrt(np.convolve(x * x, np.ones(n) / n, "same"))

def onsets(x, sr):
    """타격 시각들: 5ms 음량이 20ms 안에 6dB 넘게 오르고 최대의 10%(-20dB)를 넘는 순간(80ms 안은 같은 타격)."""
    env = envelope(np.concatenate([np.zeros(int(sr * 0.03)), x]), sr)
    hop = int(sr * 0.005); e = env[::hop] + 1e-6; out = []
    for i in range(4, len(e)):
        if e[i] > e.max() * 0.1 and e[i] > 2 * e[i - 4:i].min() and (not out or i - out[-1] > 16): out.append(i)
    return [o * hop / sr - 0.03 for o in out]

def centroid(x, sr):
    p = np.abs(np.fft.rfft(x)) ** 2; f = np.fft.rfftfreq(len(x), 1 / sr); return float((p * f).sum() / max(1e-12, p.sum()))

def ring(x, sr):
    """울림: 최대 음량에서 -20dB로 마지막에 내려가기까지(초)."""
    env = envelope(x, sr, 0.01); return float((np.where(env > env.max() * 0.1)[0][-1] - env.argmax()) / sr)

def measure(path):
    (sr, ch, bits), x = load(path); peak = float(np.abs(x).max())
    ore, kind = Path(path).stem.split("_")[:2]
    hot = np.abs(x) >= CLIP; clip = bool(len(x) > 2 and (hot[:-2] & hot[1:-1] & hot[2:]).any())
    m = dict(file=Path(path).name, ore=ore, kind=kind, sr=sr, ch=ch, bits=bits, length=len(x) / sr, hits=len(onsets(x, sr)),
             lead=float(np.argmax(np.abs(x) > peak * 0.05)) / sr, peak=peak, clip=clip,
             rms=20 * np.log10(np.sqrt((x * x).mean()) + 1e-9), centroid=centroid(x, sr), ring=ring(x, sr), x=x)
    lo, hi = LENGTH[kind]; bad = []
    if (sr, ch, bits) != (48000, 1, 16): bad.append("형식")
    if m["hits"] != 1: bad.append("타격 %d회" % m["hits"])
    if m["lead"] > MAX_LEAD: bad.append("앞 무음")
    if clip: bad.append("클리핑")
    if not lo - 1e-3 <= m["length"] <= hi + 1e-3: bad.append("길이")
    m["fail"] = ", ".join(bad); return m

def similarity(a, b):
    n = 2 * max(len(a), len(b)); c = np.fft.irfft(np.fft.rfft(a, n) * np.conj(np.fft.rfft(b, n)), n)
    return float(np.abs(c).max() / (np.linalg.norm(a) * np.linalg.norm(b) + 1e-12))

def groups(ms):
    """묶음 비교. (설명, 통과) 목록."""
    out = []; by = {}
    for m in ms: by.setdefault((m["ore"], m["kind"]), []).append(m)
    ores = sorted({o for o, _ in by}); mean = lambda o, k, key: float(np.mean([m[key] for m in by[o, k]]))
    for k in LENGTH:
        r = [m["rms"] for m in ms if m["kind"] == k]
        if r: out.append(("%s 음량 차 %.1fdB" % (k, max(r) - min(r)), max(r) - min(r) <= MAX_RMS_SPREAD))
    for o in ores:
        if (o, "hit") in by and (o, "bonus") in by:
            h, b = max(m["centroid"] for m in by[o, "hit"]), min(m["centroid"] for m in by[o, "bonus"])
            out.append(("%s 밝기: 성공음 최저 %.0fHz > 일반음 최고 %.0fHz" % (o, b, h), b > h))
    for k in LENGTH:
        for a, b in itertools.combinations([o for o in ores if (o, k) in by], 2):
            c = [mean(o, k, "centroid") for o in (a, b)]; r = [max(0.001, mean(o, k, "ring")) for o in (a, b)]
            cr, rr = max(c) / min(c), max(r) / min(r)
            out.append(("%s %s-%s: 밝기 %.2f배, 울림 %.2f배" % (k, a, b, cr, rr), max(cr, rr) >= ORE_RATIO))
    for key, g in by.items():
        s = max([similarity(a["x"], b["x"]) for a, b in itertools.combinations(g, 2)] or [0])
        out.append(("%s_%s 최대 유사도 %.2f" % (*key, s), s < SAME))
    return out

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    a = sys.argv[1:]; table = a.pop(a.index("--csv") + 1) if "--csv" in a else None
    paths = [p for q in a if not q.startswith("--") for p in (sorted(Path(q).glob("*.wav")) if Path(q).is_dir() else [Path(q)])]
    ms = [measure(p) for p in paths]; ok = bool(ms) and all(not m["fail"] for m in ms)
    head = ["file", "length", "hits", "lead_ms", "peak", "rms_db", "centroid_hz", "ring_s", "result"]
    rows = [[m["file"], "%.3f" % m["length"], m["hits"], "%.1f" % (m["lead"] * 1000), "%.2f" % m["peak"], "%.1f" % m["rms"], "%.0f" % m["centroid"], "%.3f" % m["ring"], m["fail"] or "통과"] for m in ms]
    for r in [head] + rows: print(" | ".join(map(str, r)))
    if table:
        with open(table, "w", newline="", encoding="utf-8-sig") as f: csv.writer(f).writerows([head] + rows)
    if "--groups" in a:
        for text, good in groups(ms): print("통과" if good else "실패", text); ok &= good
    sys.exit(0 if ok else 1)
