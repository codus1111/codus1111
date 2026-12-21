"""재화 그림 한 벌: 아스테르(금테, 금 간 별)와 은빛 서약단의 은화(은테, 성검). 틀은 같고 색과 문양만 다르다. python Sim/make_money.py"""
import math
from PIL import Image, ImageDraw, ImageFilter
OUT = 'Assets/Resources/art/'; N = 1024
def ramp(top, bottom):
    g = Image.new('RGB', (1, N)); g.putdata([tuple(int(a + (b - a) * y / (N - 1)) for a, b in zip(top, bottom)) for y in range(N)]); return g.resize((N, N))
def disc(r):
    m = Image.new('L', (N, N)); ImageDraw.Draw(m).ellipse([512 - r, 512 - r, 512 + r, 512 + r], fill=255); return m
def star(R, r=.13, k=24):   # 옆이 안으로 휜 네 갈래 별
    pts = []
    for i in range(4):
        a, b = math.radians(i * 90 - 90), math.radians(i * 90)
        p, q, c = (math.cos(a) * R, math.sin(a) * R), (math.cos(b) * R, math.sin(b) * R), (math.cos((a + b) / 2) * R * r, math.sin((a + b) / 2) * R * r)
        pts += [tuple(512 + (1 - t) ** 2 * u + 2 * t * (1 - t) * w + t * t * v for u, w, v in zip(p, c, q)) for t in (j / k for j in range(k))]
    return pts
def medal(name, rim, back, ink, draw):
    im = Image.new('RGBA', (N, N)); im.paste(ramp(*rim), (0, 0), disc(500)); im.paste(ramp(*back), (0, 0), disc(440))
    line = ImageDraw.Draw(im); line.ellipse([112, 112, 912, 912], outline=rim[1], width=9)
    m = Image.new('L', (N, N)); draw(ImageDraw.Draw(m))
    glow = Image.new('RGBA', (N, N), ink[0] + (0,)); glow.putalpha(m.filter(ImageFilter.GaussianBlur(34)).point(lambda v: v * 2 // 5)); im.alpha_composite(glow)
    im.paste(ramp(*ink), (0, 0), m); im.resize((256, 256), Image.LANCZOS).save(OUT + name + '.png')
def aster(d):
    d.polygon(star(385), fill=255)
    d.line([(650, 300), (560, 440), (600, 500), (520, 590), (560, 660), (480, 800)], fill=0, width=30, joint='curve')
def sword(d):
    d.polygon([(512, 130), (566, 215), (556, 600), (468, 600), (458, 215)], fill=255)
    d.polygon([(290, 604), (512, 584), (734, 604), (694, 672), (512, 660), (330, 672)], fill=255)
    d.rectangle([484, 655, 540, 800], fill=255); d.polygon([(512, 770), (570, 832), (512, 894), (454, 832)], fill=255)
    d.line([(512, 225), (512, 545)], fill=0, width=16)
medal('aster', ((255, 232, 176), (150, 104, 56)), ((50, 52, 98), (18, 18, 42)), ((255, 244, 214), (226, 184, 116)), aster)
medal('coin', ((238, 242, 252), (104, 112, 138)), ((74, 82, 108), (26, 30, 48)), ((250, 252, 255), (168, 180, 208)), sword)
