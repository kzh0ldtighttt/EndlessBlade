"""효과음을 자연스럽게 반복되는 루프로 다듬는다(numpy + wave, 16bit PCM wav).
실행: python Tools/SfxLoop/make_loop.py analyze <a.wav> [b.wav ...]
      python Tools/SfxLoop/make_loop.py loop <in.wav> <out.wav> [--seconds 3.0] [--fade 0.4] [--peak -3]
analyze: 파일마다 길이와, 가장 고른 구간(길이 seconds)의 음량 변동(RMS 변동 계수, 작을수록 고름)을 출력한다.
loop: 가장 고른 구간을 잘라 끝 fade초를 앞머리에 등전력 교차 페이드로 겹쳐 이음매 없는 루프를 만들고, DC를 빼고 최대 음량을 peak dBFS로 맞춘다."""
import sys, wave
import numpy as np

def read(path):
    with wave.open(path, "rb") as w:
        n, ch, sw, sr = w.getnframes(), w.getnchannels(), w.getsampwidth(), w.getframerate()
        raw = w.readframes(n)
    dt = {1: np.uint8, 2: np.int16, 4: np.int32}[sw]
    x = np.frombuffer(raw, dt).astype(np.float64)
    if sw == 1: x = (x - 128) / 128
    else: x /= float(2 ** (8 * sw - 1))
    return x.reshape(-1, ch).mean(axis=1), sr

def rms_env(x, sr, win=0.05):
    k = max(1, int(sr * win)); m = len(x) // k
    return np.sqrt((x[:m * k].reshape(m, k) ** 2).mean(axis=1) + 1e-12), k

def steadiest(x, sr, seconds):
    env, k = rms_env(x, sr)
    w = max(2, int(seconds * sr / k))
    if len(env) <= w: return 0, float(env.std() / env.mean())
    best = (1e9, 0)
    for s in range(0, len(env) - w):
        e = env[s:s + w]; cv = e.std() / e.mean()
        if e.mean() > env.max() * 0.25 and cv < best[0]: best = (cv, s)
    return best[1] * k, float(best[0])

a = sys.argv[1:]
opt = lambda key, d: float(a[a.index(key) + 1]) if key in a else d
if a[0] == "analyze":
    for p in a[1:]:
        x, sr = read(p); start, cv = steadiest(x, sr, opt("--seconds", 3.0))
        env, _ = rms_env(x, sr)
        print("%s  %.2fs sr=%d  peak=%.2f  rms=%.3f  steadiest@%.2fs cv=%.3f" % (p.split("/")[-1], len(x) / sr, sr, np.abs(x).max(), np.sqrt((x ** 2).mean()), start / sr, cv))
elif a[0] == "loop":
    src, dst = a[1], a[2]
    seconds, fade, peak = opt("--seconds", 3.0), opt("--fade", 0.4), opt("--peak", -3.0)
    x, sr = read(src)
    start, cv = steadiest(x, sr, seconds + fade)
    if "--start" in a: start = int(opt("--start", 0) * sr)
    L, F = int(seconds * sr), int(fade * sr)
    seg = x[start:start + L + F].copy()
    seg -= seg.mean()
    t = np.linspace(0, np.pi / 2, F)
    head = seg[:F] * np.sin(t) + seg[L:L + F] * np.cos(t)   # 끝(L~L+F)이 앞머리로 서서히 넘어감 → 마지막 샘플 다음이 seg[F]로 이어짐
    out = np.concatenate([head, seg[F:L]])
    out *= 10 ** (peak / 20) / max(1e-9, np.abs(out).max())
    pcm = (np.clip(out, -1, 1) * 32767).astype(np.int16)
    with wave.open(dst, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes(pcm.tobytes())
    jump = abs(float(out[-1]) - float(out[0]))
    print("loop %s: from %.2fs, %.2fs (fade %.2fs), cv=%.3f, seam step=%.4f (neighbor step avg %.4f)" % (dst, start / sr, len(out) / sr, fade, cv, jump, float(np.abs(np.diff(out)).mean())))
