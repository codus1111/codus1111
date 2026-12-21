# 전투 효과 그림(흰색, 색은 유니티에서 입힌다). 실행: python make_fx.py
import math, pathlib, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd

OUT = pathlib.Path(__file__).resolve().parents[1] / 'Assets/Resources/art'
rng = np.random.default_rng(4); random.seed(4)

def save(name, a):
    a = np.clip(a, 0, 1); h, w = a.shape
    Image.fromarray(np.dstack([np.full((h, w, 3), 255), a * 255]).astype('uint8'), 'RGBA').save(OUT / ('fx_' + name + '.png'))
def grid(w, h): return np.meshgrid(np.linspace(-1, 1, w), np.linspace(-1, 1, h))
def streaks(n, sig): return nd.gaussian_filter1d(rng.random(n), sig, mode='wrap')

def noise(h, w, sy, sx):   # 0~1, 한쪽으로 길게 늘인 결
    a = nd.gaussian_filter(rng.random((h, w)), (sy, sx), mode='wrap'); lo, hi = np.percentile(a, [2, 98]); return np.clip((a - lo) / (hi - lo), 0, 1)
def pick(strip, v, u): return nd.map_coordinates(strip, [np.clip(v, 0, 1) * (strip.shape[0] - 1), np.clip(u, 0, 1) * (strip.shape[1] - 1)], order=1)

def slash():   # 붓으로 그은 초승달. 결을 따라 갈라지고 꼬리가 해진다
    x, y = grid(1024, 1024); yy = y * 1.15 + .95; r = np.hypot(x, yy); u = np.clip((math.pi - np.arctan2(yy, x) - .28) / (math.pi - .56), 0, 1)
    hair, rag = noise(500, 1000, 1.6, 90), noise(300, 1000, 6, 34)
    w = .34 * np.sin(u ** .7 * math.pi) ** 1.2 + .004                 # 앞은 두껍고 뒤로 가늘다
    d = (.965 + .012 * pick(rag, u * 0 + .3, u) - r) / w               # 0 = 바깥 날, 1 = 안쪽
    keep = np.clip((pick(hair, d, u) * .75 + pick(rag, d, u) * .45 - d * .95 - .02 - .5 * np.abs(u - .45) ** 2) * 5, 0, 1)
    a = np.where(d > 0, keep * (1 - np.clip(d, 0, 1)) ** .8, 0) + np.exp(-((d - .05) / .035) ** 2) * np.sin(u * math.pi) ** .6
    a = np.clip(a, 0, 1) * np.clip(np.minimum(u, 1 - u) * 14, 0, 1)
    save('slash', (a + nd.gaussian_filter(a, 12) * .35)[170:620])
def cut():   # 한 줄로 가늘게 그어진 자국
    x, y = grid(1024, 96); t = 1 - np.abs(x) ** 1.6; save('cut', np.exp(-(np.abs(y) / (.02 + .13 * np.clip(t, 0, 1) ** 2)) ** 1.4) * np.clip(t * 3, 0, 1) + np.exp(-(y * 3) ** 2) * .3 * np.clip(t, 0, 1) ** 2)
def flare():
    x, y = grid(512, 512); r = np.hypot(x, y)
    a = np.exp(-np.abs(y) * 46) * np.clip(1 - np.abs(x), 0, 1) ** 2 + .7 * np.exp(-np.abs(x) * 60) * np.clip(1 - np.abs(y) * 1.5, 0, 1) ** 2 + np.exp(-(r * 9) ** 1.3) + .22 * np.exp(-(r * 3.4) ** 2); save('flare', a)
def ring():   # 끊기고 찢어진 충격파
    x, y = grid(768, 768); r = np.hypot(x, y); u = (np.arctan2(y, x) + math.pi) / (2 * math.pi); fan, rag = noise(200, 1440, 30, 2.2), noise(60, 1440, 10, 16)
    e = .9 - .07 * pick(rag, u * 0 + .5, u); d = e - r; k = pick(rag, u * 0 + .1, u)
    a = np.exp(-(d / .010) ** 2) * np.clip(k * 2.4 - .6, 0, 1) + np.where(d > 0, np.exp(-d / (.03 + .16 * k)), 0) * np.clip(pick(fan, d * 2, u) * 2.2 - 1, 0, 1) * .8; save('ring', a)
def spark():
    x, y = grid(256, 48); t = (x + 1) / 2; save('spark', np.exp(-(y / (.04 + .22 * t)) ** 2 * 3) * t ** 2 * np.clip((1 - t) * 12, 0, 1))
def burst():   # 튀는 물감 같은 타격: 길이가 제각각인 가시와 방울
    n = 1024; x, y = grid(n, n); r = np.hypot(x, y); th = np.arctan2(y, x); a = np.exp(-(r * 6.5) ** 2) * .9
    for _ in range(30):
        t0 = random.uniform(-math.pi, math.pi); L = random.choice([.35, .45, .6, .95]) * random.uniform(.8, 1); w = random.uniform(.010, .030) * (1.5 if L < .5 else 1); q = (th - t0 + math.pi) % (2 * math.pi) - math.pi
        along = r * np.cos(q) / L; wide = w * np.clip(np.sin(np.clip(along, 0, 1) ** .55 * math.pi), .0, 1) + 1e-4
        a = np.maximum(a, np.where((np.abs(q) < 1) & (along > 0) & (along < 1), np.exp(-(np.abs(r * np.sin(q)) / wide) ** 3), 0) * np.clip(1.25 - along, 0, 1))
    for _ in range(46):   # 방울
        t0, R, z = random.uniform(-math.pi, math.pi), random.uniform(.3, .92), random.uniform(.004, .016); cx, cy = math.cos(t0) * R, math.sin(t0) * R; dx, dy = x - cx, y - cy; al, ac = dx * math.cos(t0) + dy * math.sin(t0), -dx * math.sin(t0) + dy * math.cos(t0)
        a = np.maximum(a, np.exp(-((al / (z * 2.2)) ** 2 + (ac / z) ** 2) ** 2))
    a *= .75 + .4 * noise(n, n, 5, 5); save('burst', a + nd.gaussian_filter(a, 16) * .45)
def lines():   # 집중선
    x, y = grid(960, 540); th = np.arctan2(y, x * 1.78); r = np.hypot(x, y); s = streaks(3000, 1.3); s = (s - s.min()) / np.ptp(s)
    save('lines', np.clip((s[((th + math.pi) / (2 * math.pi) * 2999).astype(int)] - .58) * 5, 0, 1) * np.clip((r - .55) * 1.6, 0, 1))
def smoke():
    n = 256; x, y = grid(n, n); a = sum(nd.gaussian_filter(rng.random((n, n)) - .5, s) * s * 2.6 for s in (4, 9, 20)); save('smoke', np.clip(1 - np.hypot(x, y) * 1.05, 0, 1) ** 1.3 * np.clip(.6 + a, 0, 1))
def circle():   # 마법진: 가는 선과 글자, 군데군데 닳은 자국
    S = 2; n = 1024 * S; im = Image.new('L', (n, n), 0); d = ImageDraw.Draw(im); c = n / 2
    def at(r, t): return c + math.cos(t) * r * c, c + math.sin(t) * r * c
    def arc(r, w, t0=0, t1=360): d.arc((c - r * c, c - r * c, c + r * c, c + r * c), t0, t1, fill=255, width=w * S)
    arc(.95, 5); arc(.925, 1); arc(.79, 2); arc(.60, 1); arc(.40, 3); arc(.38, 1)
    for i in range(4): arc(.68, 9, i * 90 + 14, i * 90 + 58)
    for i in range(48):   # 가장자리 글자(뜻 없는 획)
        t = 2 * math.pi * i / 48
        if i % 12 == 0: d.polygon([at(.915, t), at(.86, t + .03), at(.80, t), at(.86, t - .03)], fill=255); continue
        for _ in range(3): d.line([at(random.uniform(.815, .9), t + random.uniform(-.036, .036)), at(random.uniform(.815, .9), t + random.uniform(-.036, .036))], fill=230, width=3 * S)
    for i in range(8):   # 길고 짧은 별빛
        t = math.pi / 4 * i; R = .79 if i % 2 == 0 else .55; b = .10 if i % 2 == 0 else .07
        d.line([at(b * 1.4, t - .5), at(R, t), at(b * 1.4, t + .5)], fill=255, width=2 * S); d.line([at(b, t), at(R, t)], fill=150, width=S)
    a = np.array(im.resize((1024, 1024), Image.LANCZOS), float) / 255; worn = np.clip(noise(1024, 1024, 26, 26) * 1.7 - .1, .12, 1)
    save('circle', a * worn + nd.gaussian_filter(a * worn, 9) * 1.1)
def beam():   # 위로 치솟는 빛줄기. 아래가 넓고 위로 갈수록 갈라진다
    x, y = grid(512, 1024); t = (1 - y) / 2; hair, sway = noise(1024, 512, 120, 3), noise(1024, 512, 60, 60) - .5
    xx = x + sway * .12 * t; w = .16 + .16 * (1 - t) ** 3; a = np.exp(-(np.abs(xx) / w) ** 2.2) * (.45 + .55 * hair) + np.exp(-(xx / .5) ** 2) * np.clip(hair * 2.4 - 1.25, 0, 1) * .75
    save('beam', a * np.clip((1.02 - t) * 2.2, 0, 1) * np.clip(t * 16, 0, 1) * np.clip((1 - np.abs(x)) * 5, 0, 1))
def dot(): x, y = grid(64, 64); save('dot', np.exp(-(np.hypot(x, y) * 2.6) ** 2) * 1.2)
def vignette(): x, y = grid(480, 270); save('vignette', np.clip(np.hypot(x * .8, y * .8) - .45, 0, 1) ** 1.4 * 1.7)

for f in (slash, cut, flare, ring, spark, burst, lines, smoke, circle, beam, dot, vignette): f()
