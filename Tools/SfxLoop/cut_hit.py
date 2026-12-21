"""생성 효과음에서 첫 타격 하나만 잘라 짧은 단발음으로 저장(2026-12-21, 숫돌 폭 눈금·쿵).
python Tools/SfxLoop/cut_hit.py <in.wav> <out.wav> <길이초> [--peak 0.7] [--skip N]
첫(또는 N번째, 0부터) 최대치 50% 넘는 타격의 5ms 앞부터 길이만큼 자르고 끝 40%를 서서히 줄인 뒤 최대 진폭을 peak로 맞춤. 모노 16bit로 저장하고 구간 안 타격 수를 출력."""
import sys, wave, numpy as np
a = sys.argv[1:]
src, dst, length = a[0], a[1], float(a[2])
peak = float(a[a.index("--peak") + 1]) if "--peak" in a else 0.7
skip = int(a[a.index("--skip") + 1]) if "--skip" in a else 0
w = wave.open(src); sr, ch, sw, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
x = np.frombuffer(w.readframes(n), dtype=np.int16 if sw == 2 else np.int32).astype(np.float32).reshape(-1, ch).mean(1) / (32768 if sw == 2 else 2 ** 31)
win = int(sr * 0.005); env = np.sqrt(np.convolve(x * x, np.ones(win) / win, "same"))
idx = np.where(env > env.max() * 0.5)[0]; starts = []
for i in idx:
    if not starts or i - last > sr * 0.05: starts.append(i)
    last = i
s = max(0, starts[skip] - int(sr * 0.005)); e = min(len(x), s + int(sr * length))
y = x[s:e].copy(); m = len(y); f = int(m * 0.4)
y[m - f:] *= np.linspace(1, 0, f) ** 2
y[:int(sr * 0.001)] *= np.linspace(0, 1, int(sr * 0.001))
y *= peak / max(1e-6, np.abs(y).max())
inside = [t for t in starts if s <= t < e]
print("hits in cut:", len(inside), "start %.3f len %.3f" % (s / sr, m / sr))
o = wave.open(dst, "wb"); o.setnchannels(1); o.setsampwidth(2); o.setframerate(sr)
o.writeframes((np.clip(y, -1, 1) * 32767).astype(np.int16).tobytes()); o.close()
