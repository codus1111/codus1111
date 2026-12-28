# 효과음과 배경음을 합성해 Assets/Resources/sound 에 넣는다. 남의 음원은 쓰지 않는다.
# 실행: python Sim/make_sound.py [이름 ...]   (numpy, scipy, ffmpeg 필요. 이름을 적으면 그것만 만든다)
import os, pathlib, subprocess, sys
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
OUT = pathlib.Path(os.environ.get('SOUND_OUT') or pathlib.Path(__file__).resolve().parent.parent / 'Assets/Resources/sound')
R = 44100
rng = np.random.default_rng(7)
def T(s): return np.arange(int(R * s)) / R
def noise(s): return rng.standard_normal(int(R * s))
def filt(x, kind, f): return sosfilt(butter(2, f, kind, fs=R, output='sos'), x)
def low(x, f): return filt(x, 'low', f)
def high(x, f): return filt(x, 'high', f)
def band(x, a, b): return filt(x, 'band', [a, b])
def env(s, a, d): t = T(s); return np.minimum(t / a, 1) * np.exp(-np.maximum(t - a, 0) / d)      # a초 동안 커지고 d초로 잦아든다
def glide(s, f0, f1, k): t = T(s); return np.sin(2 * np.pi * np.cumsum(f1 + (f0 - f1) * np.exp(-t / k)) / R)   # 음높이가 f0 에서 f1 로 떨어진다
def bell(f, s, d, parts=((1, 1), (2.01, .5), (2.99, .28), (4.2, .16), (5.43, .08))): t = T(s); return sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t * r ** .7 / d) for r, a in parts) * np.minimum(t / .003, 1)
def mix(s, *parts):
    """(시작 초, 크기, 소리) 를 한 줄에 얹는다"""
    o = np.zeros(int(R * s))
    for at, g, x in parts: i = int(R * at); n = min(len(x), len(o) - i); o[i:i + n] += g * x[:n]
    return o
def room(s, dark=3500):
    """잔향. 골목처럼 어둡게 울린다"""
    t = T(s); return np.stack([low(noise(s) * np.exp(-t * 6.9 / s), dark) for _ in range(2)]) / np.sqrt(R * s) * 2.2
def wet(x, s=1.2, g=.35, dark=3500): return np.stack([np.pad(x, (0, int(R * s) - 1)) + g * 6 * fftconvolve(x, h) for h in room(s, dark)])
def sweep(s, f0, f1, wide=.5):
    """바람 가르는 소리. 잡음의 밝기가 f0 에서 f1 로 움직인다"""
    x = noise(s); n = 24; o = np.zeros(len(x)); at = np.linspace(0, 1, len(x)) * (n - 1)
    for k in range(n): f = f0 * (f1 / f0) ** (k / (n - 1)); o += band(x, f * (1 - wide * .6), min(f * (1 + wide), R * .45)) * np.clip(1 - np.abs(at - k), 0, 1)
    return o
def metal(s, d, base=900): return np.minimum(T(s) / .002, 1) * sum(np.sin(2 * np.pi * base * r * T(s) + r) * np.exp(-T(s) * (3 + r) / d) / (1 + r * .4) for r in (1, 1.47, 2.09, 2.76, 3.41, 4.53))
hump = lambda s, p=1.: np.sin(np.pi * np.linspace(0, 1, int(R * s)) ** p) ** 2

# ───────── 효과음. 이름은 게임 코드의 Sound.Play 와 같다 ─────────
SFX = {
    # 화면
    'over': lambda: mix(.08, (0, 1, bell(1500, .08, .018))),
    'click': lambda: mix(.2, (0, 1, glide(.2, 420, 210, .02) * env(.2, .001, .03)), (0, .25, band(noise(.05), 1800, 5000) * env(.05, .001, .008)), (.01, .35, bell(880, .18, .05))),
    'page': lambda: mix(.22, (0, 1, sweep(.2, 1200, 3200) * hump(.2, .6))),
    'pick': lambda: wet(mix(.5, (0, 1, bell(587, .5, .2)), (.07, .9, bell(880, .43, .2))), .8, .25),                                       # 약속을 고름
    # 공격
    'slash': lambda: wet(mix(.45, (0, 1, sweep(.26, 900, 6500) * hump(.26, .55)), (.09, .16, metal(.36, .45, 1500))), .6, .16),
    'shoot': lambda: wet(mix(.5, (0, .8, glide(.4, 1250, 380, .12) * hump(.4, .5)), (0, .5, sweep(.4, 3500, 900) * hump(.4, .5))), .8, .3),
    'magic': lambda: wet(mix(1.1, *[(i * .06, .5, bell(f, .9, .32)) for i, f in enumerate((293.7, 440, 587.3, 880))], (0, .6, sweep(1, 300, 2400) * hump(1, .8))), 1.4, .4),
    'chain': lambda: wet(mix(.7, *[(i * .07, .8, metal(.2, .16, 700 + 170 * (i % 3))) for i in range(5)], (.36, 1, glide(.3, 150, 60, .05) * env(.3, .002, .09))), .7, .2),
    'mark': lambda: wet(mix(.6, (0, 1, band(noise(.05), 900, 3500) * env(.05, .001, .012)), (.02, 1, glide(.3, 240, 110, .03) * env(.3, .001, .06)), (.16, .5, bell(1174.7, .44, .2))), .8, .25),   # 도장 찍는 소리
    'wave': lambda: wet(mix(1, (0, .3, glide(1, 95, 42, .3) * hump(1, .5)), (0, 2.6, sweep(1, 300, 1800) * hump(1, .5))), 1.4, .4, 2000),
    'rumble': lambda: wet(mix(1.6, (0, 1.2, low(noise(1.6), 110) * 5 * hump(1.6, .6)), (0, .6, glide(1.6, 70, 34, .5) * hump(1.6, .4)), (0, 2.2, band(noise(1.6), 130, 600) * hump(1.6, .5))), 1.8, .4, 1200),
    'force': lambda: wet(mix(1.6, (0, .7, sweep(.62, 200, 1800) * np.linspace(0, 1, int(R * .62)) ** 3), (.6, 1.5, glide(1, 130, 32, .08) * env(1, .002, .3)), (.6, 1.5, band(noise(.8), 160, 1200) * env(.8, .002, .14)), (.6, .4, bell(311.1, 1, .5)), (.6, .4, bell(329.6, 1, .5))), 2, .4, 1800),   # 강제 계약: 반음이 부딪힌다
    # 맞음
    'hit': lambda: wet(mix(.35, (0, 1.2, glide(.3, 210, 62, .03) * env(.3, .001, .06)), (0, .6, band(noise(.12), 500, 3200) * env(.12, .001, .025))), .4, .12),
    'heavy': lambda: wet(mix(.8, (0, 1.5, glide(.8, 170, 38, .05) * env(.8, .001, .17)), (0, 1.6, band(noise(.4), 160, 1600) * env(.4, .001, .07)), (0, .12, metal(.5, .3, 420))), 1, .22, 2200),
    'guard': lambda: wet(mix(.8, (0, 1, metal(.8, 1.1, 520)), (0, 1, glide(.4, 190, 75, .03) * env(.4, .001, .08)), (0, .3, band(noise(.06), 2000, 7000) * env(.06, .001, .012))), .9, .25),
    'break': lambda: wet(mix(1.3, (0, 1.4, glide(.7, 200, 40, .05) * env(.7, .001, .16)), (0, .8, high(noise(.5), 2500) * env(.5, .001, .09)), *[(rng.uniform(.02, .5), rng.uniform(.08, .3), bell(rng.uniform(1800, 5200), .35, .07)) for _ in range(22)]), 1.4, .3, 6000),   # 그로기: 유리가 깨진다
    # 도움과 끝
    'heal': lambda: wet(mix(1.1, *[(i * .085, .6, bell(f, .8, .3)) for i, f in enumerate((440, 523.3, 659.3, 880))]), 1.4, .4),
    'rise': lambda: wet(mix(1.6, *[(i * .11, .45, bell(f, 1, .4)) for i, f in enumerate((349.2, 440, 523.3, 698.5, 880))], (0, .35, sweep(1.4, 500, 3500) * hump(1.4, .7))), 2, .5),   # 약속을 마친 그림자가 빛이 되어 올라간다
    'fall': lambda: wet(mix(1, (0, 1, glide(.8, 220, 82, .25) * env(.8, .01, .25)), (.3, 1.2, glide(.5, 110, 45, .04) * env(.5, .002, .11))), 1.4, .35, 1800),
    'kept': lambda: wet(mix(1.6, *[(i * .1, .7, bell(f, 1.2, .5)) for i, f in enumerate((587.3, 740, 880, 1174.7))], (0, .5, bell(293.7, 1.6, .8))), 1.8, .4, 5000),
    'broken': lambda: wet(mix(1.3, (0, 1.2, glide(.8, 150, 40, .07) * env(.8, .002, .2)), (0, .6, bell(415.3, 1.2, .35)), (.02, .6, bell(440, 1.2, .35)), *[(rng.uniform(0, .3), .2, bell(rng.uniform(1400, 3600), .3, .06)) for _ in range(12)]), 1.6, .4),
    'cutin': lambda: wet(mix(1, (0, 1, sweep(.42, 400, 5200) * np.linspace(0, 1, int(R * .42)) ** 2), (.12, 1.2, glide(.8, 160, 46, .06) * env(.8, .002, .2)), (.12, .3, metal(.8, .9, 780))), 1.2, .3),
    'win': lambda: wet(mix(3.4, *[(t, .7, bell(f, 2, .8)) for t, f in ((0, 293.7), (.16, 440), (.32, 587.3), (.5, 740), (.8, 880), (.8, 587.3), (.8, 370))], (.8, .8, glide(1.5, 90, 73.4, .1) * env(1.5, .01, .6))), 2.4, .5),
    'lose': lambda: wet(mix(3.2, *[(t, .7, bell(f, 2.2, .7)) for t, f in ((0, 440), (.35, 349.2), (.7, 293.7), (1.15, 220), (1.15, 233.1))], (1.15, 1, glide(1.8, 80, 55, .2) * env(1.8, .01, .6))), 2.4, .5, 1800),
}
def heard(x, w):
    """귀에 들리는 크기. 낮은 소리는 작게, 2kHz 위는 크게 듣는 귀에 맞춰 거른 뒤 가장 큰 w초를 잰다"""
    y = sum((lambda k: (k + .58 * high(k, 1500)) ** 2)(high(high(c, 90), 90)) for c in x) / len(x); n = int(R * w); y = np.pad(y, (n, n)); c = np.cumsum(y); return np.sqrt((c[n:] - c[:-n]).max() / n)
def limit(x): a = np.abs(x); return np.where(a < .6, x, np.sign(x) * (.6 + .36 * np.tanh((a - .6) / .36)))      # 튀는 끝만 둥글게 눌러 찌그러지지 않게
def even(x, to, w):
    """모든 소리를 같은 크기로. 눌린 만큼 다시 키우기를 되풀이한다"""
    g = to / heard(x, w)
    for _ in range(12): g *= to / heard(limit(x * g), w)
    return limit(x * g)

# ───────── 배경음. 끝과 처음이 이어지도록, 끝을 넘어간 울림은 처음으로 돌아온다 ─────────
N = lambda m: 440 * 2 ** ((m - 69) / 12)
def felt(m, s=3.2): return low(bell(N(m), s, .9 * (60 / m) ** .8, ((1, 1), (2, .35), (3, .12), (4.02, .06))), 2600)          # 천을 덧댄 피아노
def pad(m, s, dark=900):
    t = T(s + 1.5); a = np.minimum(np.minimum(t / 1.4, 1), np.clip((s + 1.5 - t) / 1.5, 0, 1))
    return low(sum(((t * N(m) * d + p) % 1) * 2 - 1 for d, p in ((.996, 0), (1, .3), (1.0045, .7))) / 3, dark) * a
def bow(m, s, d=.13): t = T(s); return low(sum(((t * N(m) * k) % 1) * 2 - 1 for k in (.998, 1.003, 2.001)) / 2, 2400) * env(s, .012, d)   # 짧게 끊는 낮은 현
def drum(s=.9, f=62): return glide(s, f * 2.3, f, .035) * env(s, .002, .2) + .9 * band(noise(s), 180, 1300) * env(s, .001, .045)   # 작은 스피커에서도 들리게 북채 소리를 섞는다
def tick(): return high(noise(.08), 6000) * env(.08, .001, .012)
def loop(bpm, bars, notes, wetness=.4, dark=3000, s=2.6):
    n = int(round(R * 60 / bpm * 4 * bars)); o = np.zeros((2, n)); beat = 60 / bpm
    for at, g, pan, x in notes:
        i = np.arange(len(x)) + int(at * beat * R)
        for c, k in enumerate((np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4))): np.add.at(o[c], i % n, x * g * k)
    h = room(s, dark); H = [np.fft.rfft(np.pad(c, (0, max(0, n - len(c))))[:n]) for c in h]
    return np.stack([o[c] + wetness * 5 * np.fft.irfft(np.fft.rfft(o[c]) * H[c], n) for c in (0, 1)])
def home():
    """서울의 밤. 느린 피아노와 낮은 화음"""
    ch = [(50, 57, 60, 65), (46, 53, 58, 62), (43, 50, 58, 62), (45, 52, 57, 60)] * 2 + [(41, 53, 57, 60), (48, 52, 55, 60), (46, 53, 58, 62), (45, 52, 57, 61)] * 2; tune = {0: 77, 2: 74, 5: 72, 6: 69, 8: 77, 10: 74, 13: 72, 14: 76, 16: 81, 18: 79, 21: 77, 22: 76, 24: 74, 28: 73, 32: 81, 34: 79, 37: 77, 40: 74, 42: 77, 45: 76, 46: 73, 48: 77, 50: 81, 53: 79, 56: 74, 60: 73}; o = []
    for b, c in enumerate(ch):
        o += [(b * 4, .10, p, pad(m, 4 * 60 / 66)) for m, p in zip(c, (0, -.5, .5, -.2))]
        o += [(b * 4 + k * .5 + rng.uniform(0, .02), .2 * (1 if k == 0 else .62), -.25 + .08 * k, felt(c[i] + (12 if k > 3 else 0))) for k, i in enumerate((0, 1, 2, 3, 1, 2, 3, 2)) if not (b % 4 == 3 and k > 5)]
    return loop(66, 16, o + [(k, .26, .2, felt(m, 4)) for k, m in tune.items()], .5)
def battle():
    """균열 앞. 끊어 치는 낮은 현과 북"""
    root = [38, 38, 34, 36, 38, 38, 31, 33] * 2; o = []
    for b, r in enumerate(root):
        o += [(b * 4 + k * .5, .5 if k in (0, 3, 6) else .3, -.3 + .1 * (k % 3), bow(r + (12 if k in (3, 6) else 7 if k == 5 else 0), .5)) for k in range(8)]
        o += [(b * 4 + k, g, 0, drum()) for k, g in ((0, .75), (1.5, .4), (2.5, .5))] + ([(b * 4 + 3 + k * .25, .3 + .1 * k, 0, drum(.5, 84)) for k in range(4)] if b % 4 == 3 else [])
        o += [(b * 4 + k * .5 + .5, .05, .4, tick()) for k in range(0, 8, 2)] + [(b * 4, .11, p, pad(m, 4 * 60 / 96, 1100)) for m, p in ((r + 24, -.4), (r + 31, .4), (r + (27 if r in (38, 31, 33) else 28), 0))]
    tune = {32: 74, 34: 77, 36: 76, 38: 69, 40: 70, 42: 74, 44: 72, 48: 74, 50: 77, 52: 81, 54: 77, 56: 79, 58: 74, 60: 73, 62: 76}
    return loop(96, 16, o + [(k, .2, .3, felt(m, 3)) for k, m in tune.items()], .3)
def boss():
    """얼굴 없는 그림자. 걸음처럼 두 번씩 울리는 북과 부딪히는 반음"""
    root = [38, 38, 39, 38, 34, 34, 33, 33] * 2; o = []
    for b, r in enumerate(root):
        o += [(b * 4 + k, g, 0, drum(1.2, 48)) for k, g in ((0, 1), (.75, .7), (2, .85), (2.75, .55))] + [(b * 4 + k * .5, .42, .3 * (-1) ** k, bow(r + (1 if k == 7 else 0), .45, .1)) for k in range(8)]
        o += [(b * 4, .13, p, pad(m, 4 * 60 / 84, 1300)) for m, p in ((r + 12, 0), (r + 24, -.5), (r + 30 if b % 2 else r + 31, .5))]
        if b >= 8: o += [(b * 4 + k, .26, -.3, felt(r + 36 + d, 3)) for k, d in ((0, 0), (1.5, 1), (3, 0))]
    return loop(84, 16, o + [(k * 16, .3, 0, bell(N(62), 5, 2.2)) for k in range(4)], .45, 2200, 3.2)
BGM = dict(home=home, battle=battle, boss=boss)

def write(name, x):
    x = np.atleast_2d(x); x = np.repeat(x, 2 // len(x), 0); x = x - x.mean(axis=1, keepdims=True); x = x / np.abs(x).max()
    if name in BGM: x = even(np.tanh(x * 1.6), .2, 10)      # 배경음은 10초 평균으로, 효과음은 가장 큰 0.1초로 맞춘다
    else: k = int(R * .02); x[:, -k:] *= np.linspace(1, 0, k); keep = np.nonzero(np.abs(x).max(axis=0) > .002)[0][-1] + 1; x = even(x[:, :keep], .27, .1)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(R), '-ac', str(len(x)), '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', '-bitexact', str(OUT / f'{name}.ogg')], input=x.T.astype('<f4').tobytes(), check=True)
if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True); want = sys.argv[1:]; assert set(want) <= set(SFX) | set(BGM), '없는 이름'
    for n, f in SFX.items():
        if not want or n in want: rng = np.random.default_rng(7); write(n, f())
    for n, f in BGM.items():
        if not want or n in want: rng = np.random.default_rng(7); write(n, f())
