"""보너스 타격음: 기존 타격음(forge_hit_2)의 첫 충격에 맑은 쇳소리 울림(비정수 배음)을 얹는다.
실행(프로젝트 루트): python Tools/StrikeSfx/bonus_ring.py
"""
import wave
import numpy as np

SFX = "Assets/_Project/Audio/Sfx/"
with wave.open(SFX + "forge_hit_2.wav") as w:
    sr = w.getframerate()
    hit = np.frombuffer(w.readframes(w.getnframes()), np.int16) / 32768
n = int(sr * 0.9)
t = np.arange(n) / sr
# 주파수(Hz), 크기, 1/e 감쇠 시간(초): 높은 배음일수록 작고 빨리 사라짐
partials = [(3180, .4, .25), (4710, .5, .22), (6290, .5, .18), (8370, .4, .12), (10900, .3, .08)]
ring = sum(a * np.exp(-t / d) * (np.sin(2 * np.pi * f * t) + .5 * np.sin(2 * np.pi * f * 1.003 * t)) for f, a, d in partials)
ring *= np.minimum(1, t / .001)
out = ring / abs(ring).max() * .6
low = np.fft.rfft(hit, n)
low[np.fft.rfftfreq(n, 1 / sr) < 800] *= .25   # 둔탁한 저음을 줄임
out += np.fft.irfft(low, n) * .6
out *= np.minimum(1, (n - np.arange(n)) / (sr * .05))
out = np.tanh(out / abs(out).max() * 2)   # 다른 타격음과 체감 크기를 맞춤
out *= .79 / abs(out).max()
with wave.open(SFX + "forge_bonus.wav", "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
    w.writeframes((out * 32767).astype(np.int16).tobytes())
