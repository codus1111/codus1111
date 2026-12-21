# 배경 분위기(어두운 붓그림, 달빛, 금 간 경계)에 맞춘 전투 효과와 숫자. 실행: python make_night.py
# 효과는 흰색에 투명도만 담고 색은 유니티에서 입힌다. ink_* 는 검은 먹 번짐이다.
import math, pathlib, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy import ndimage as nd
ART = pathlib.Path(__file__).resolve().parents[1] / 'Assets/Resources'; random.seed(11); rng = np.random.default_rng(11)

def save(n, a): a = np.clip(a, 0, 1); Image.fromarray(np.dstack([np.full(a.shape + (3,), 255), a * 255]).astype('uint8'), 'RGBA').save(ART / 'art' / f'nt_{n}.png')
def grid(w, h): return np.meshgrid(np.linspace(-1, 1, w), np.linspace(-1, 1, h))
def noise(h, w, sy, sx): a = nd.gaussian_filter(rng.random((h, w)), (sy, sx), mode='wrap'); lo, hi = np.percentile(a, [2, 98]); return np.clip((a - lo) / (hi - lo), 0, 1)
def pick(s, v, u): return nd.map_coordinates(s, [np.clip(v, 0, 1) * (s.shape[0] - 1), np.clip(u, 0, 1) * (s.shape[1] - 1)], order=1)

def slash():   # 가는 달빛 한 줄과, 그 뒤로 마른 붓처럼 끌리는 결
    x, y = grid(1200, 640); y = y * .533 + .0; cy = -1.02; r = np.hypot(x, y - cy); u = np.clip((math.pi - np.arctan2(y - cy, x) - .62) / (math.pi - 1.24), 0, 1)
    prof = np.sin(u ** .8 * math.pi); R = 1.36; edge = np.exp(-((R - r) / (.0045 + .008 * prof)) ** 2) * prof ** .5
    d = (R - r) / (.30 * prof ** 1.5 + .002); hair = pick(noise(420, 900, 1.3, 120), d, u) * .8 + pick(noise(420, 900, 5, 60), d, u) * .4
    body = np.where((d > 0) & (d < 1), np.clip(hair * 1.5 - .62 - d * .55, 0, 1) * np.clip(1 - d, 0, 1) ** 1.2, 0) * .75
    a = edge + body; save('slash', a + nd.gaussian_filter(edge, 16) * 1.3)
def rift():    # 허공에 금이 간다: 경계의 균열과 같은 모양
    n = 900; im = Image.new('L', (n, n), 0); d = ImageDraw.Draw(im)
    def crack(x, y, a, L, w, dep):
        while L > 0:
            s = random.uniform(16, 52); a2 = a + random.uniform(-.62, .62); x2, y2 = x + math.cos(a2) * s, y + math.sin(a2) * s; d.line((x, y, x2, y2), fill=255, width=max(1, round(w)))
            if dep and random.random() < .30: crack(x2, y2, a2 + random.choice((-1, 1)) * random.uniform(.5, 1.1), L * .42, w * .5, dep - 1)
            x, y, L, w = x2, y2, L - s, w * .86
    for i in range(8): crack(n / 2, n / 2, i * math.pi / 4 + random.uniform(-.3, .3), random.uniform(200, 400), random.uniform(5, 8), 2)
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(.8)), float) / 255; x, y = grid(n, n); r = np.hypot(x, y); save('rift', (a + nd.gaussian_filter(a, 7) * 1.1 + nd.gaussian_filter(a, 26) * 1.2) * np.clip(1.15 - r, 0, 1) ** .7 + np.exp(-(r * 7) ** 1.6) * .8)
def shaft():   # 구름 사이로 내려오는 빛
    x, y = grid(400, 900); t = (y + 1) / 2; w = .20 + .34 * t; h = noise(900, 400, 220, 7); a = np.exp(-(x / w) ** 2) * (.30 + .7 * pick(h, t, .5 + x / (w * 5))) * np.clip(t * 2.2, 0, 1) * np.clip((1 - t) * 9, 0, 1); save('shaft', a * .85)
def ink():     # 글자와 타격 뒤에 깔리는 먹 번짐
    x, y = grid(640, 360); r = np.hypot(x, y * 1.05); n1 = noise(360, 640, 26, 60); n2 = noise(360, 640, 5, 22); save('ink', np.clip((1.0 - r) * 1.9 + (n1 - .5) * .8 + (n2 - .5) * .35, 0, 1) ** 1.5 * np.clip((1 - r) * 5, 0, 1))
def ash():     # 재 조각
    n = 96; x, y = grid(n, n); save('ash', np.clip((.62 + .5 * (noise(n, n, 7, 7) - .5) - np.hypot(x * 1.0, y * 1.7)) * 6, 0, 1))

def shards():  # 균열에서 떨어져 나온 얇은 유리. 속은 거의 비치고 깨진 모서리만 달빛을 받는다
    for k, P in enumerate((((60, 8), (88, 92), (70, 214), (52, 248), (40, 120)), ((30, 60), (120, 20), (104, 88), (62, 190)), ((44, 14), (74, 60), (112, 226), (66, 170))), 1):
        n = 256; body = Image.new('L', (n, n), 0); ImageDraw.Draw(body).polygon([(x + 50, y) for x, y in P], fill=255); b = nd.gaussian_filter(np.asarray(body, float) / 255, .8); inner = nd.distance_transform_edt(b > .5)
        gx, gy = nd.sobel(nd.gaussian_filter(b, 2), 1), nd.sobel(nd.gaussian_filter(b, 2), 0); lit = np.clip((gx * .8 + gy * .6) / (np.hypot(gx, gy) + 1e-6), 0, 1)   # 왼쪽 위에서 오는 빛
        x, y = grid(n, n); streak = noise(n, n, 40, 3); save(f'shard{k}', b * (.14 + .30 * np.clip(.5 - x * .4 - y * .5, 0, 1) * streak) + np.exp(-(inner / 2.2) ** 2) * b * (.38 + .9 * lit) * (.55 + .45 * noise(n, n, 9, 9)))
COLOR = {'white': (232, 234, 244), 'gold': (240, 214, 158), 'red': (222, 120, 120), 'green': (176, 218, 190)}
FONT = str(ART / 'fonts/NotoSerifKR-Black.ttf')
def cast(m, c):   # 글자 모양 -> 옅은 그림자가 깔린, 살짝 닳은 글자
    a = np.asarray(m, float) / 255; H, W = a.shape; sh = np.clip(nd.gaussian_filter(nd.shift(a, (3, 2)), 5) * 1.6, 0, 1) * .85
    rgb = np.array(c) * (.88 + .12 * noise(H, W, 5, 2))[..., None] * a[..., None] + np.array((8, 8, 22)) * (1 - a[..., None]); return Image.fromarray(np.dstack([rgb, np.maximum(a, sh) * 255]).clip(0, 255).astype('uint8'), 'RGBA')
def digits():
    f = ImageFont.truetype(FONT, 100); W, H = 84, 144
    for n, c in COLOR.items():
        out = Image.new('RGBA', (W * 11, H))
        for i, ch in enumerate('0123456789+'): m = Image.new('L', (W, H), 0); ImageDraw.Draw(m).text((W / 2, H / 2), ch, font=f, fill=255, anchor='mm'); out.paste(cast(m, c), (i * W, 0))
        out.save(ART / 'art' / f'num_{n}.png')
def words():      # 가는 선 사이의 작은 글자
    f = ImageFont.truetype(FONT, 50)
    for n, t in (('broken', '그로기'), ('weak', '약점'), ('down', '쓰러뜨림'), ('stop', '움직이지 못한다')):
        w = int(f.getlength(t)); m = Image.new('L', (w + 160, 96), 0); d = ImageDraw.Draw(m); d.text((w / 2 + 80, 48), t, font=f, fill=255, anchor='mm')
        for x in range(56): d.line((68 - x, 48, 68 - x, 49), fill=int(190 * (1 - x / 56))); d.line((w + 92 + x, 48, w + 92 + x, 49), fill=int(190 * (1 - x / 56)))
        cast(m, COLOR['gold']).save(ART / 'art' / f'word_{n}.png')
for f in (slash, rift, shaft, ink, ash, shards, digits, words): f()
