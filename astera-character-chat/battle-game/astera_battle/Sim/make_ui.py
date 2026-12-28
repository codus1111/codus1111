# 인물의 배경을 지우고, 원화 조각으로 기술 아이콘과 문양을 만든다. 실행: python make_ui.py
import math, pathlib
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter, ImageFont
from scipy import ndimage as nd

R = pathlib.Path(__file__).resolve().parents[2]
SRC, OUT = R / 'portfolio_com2us/img', R / 'astera_battle/Assets/Resources/art'
COL = {'serafin': (170, 222, 255), 'kaien': (70, 120, 250), 'noel': (178, 110, 250), 'iris': (40, 200, 130)}
ORIGIN = {'serafin': 'serafin_sword', 'kaien': 'kaien_origin', 'noel': 'noel_origin', 'iris': 'iris_origin'}
DAY = ('serafin_day', 'kaien_day', 'noel_day', 'iris_day')   # 낮 옷. 배경을 이미 뺀 그림이 art_src 에 있다
# 확실히 인물인 안쪽. 가장자리는 배경과의 색 차이로 정한다.
CORE = {
    'serafin': [(360, 40), (450, 110), (470, 300), (510, 400), (560, 440), (600, 580), (640, 760), (670, 1052), (40, 1052), (70, 760), (120, 580), (160, 440), (210, 400), (255, 300), (270, 110)],
    'kaien': [(365, 25), (450, 70), (480, 200), (470, 340), (600, 420), (670, 560), (680, 780), (700, 1052), (40, 1052), (40, 900), (40, 560), (60, 420), (170, 350), (250, 330), (245, 180), (280, 70)],
    'noel': [(380, 85), (500, 130), (530, 270), (500, 400), (440, 460), (560, 500), (640, 600), (670, 760), (680, 1052), (30, 1052), (50, 780), (110, 680), (230, 530), (320, 470), (230, 380), (200, 250), (250, 120)],
    'iris': [(350, 25), (440, 60), (475, 180), (440, 330), (420, 400), (590, 470), (600, 640), (650, 840), (590, 930), (565, 1052), (175, 1052), (40, 900), (40, 780), (70, 480), (190, 430), (230, 330), (215, 160), (260, 60)],
}

def cutout(name):
    im = np.array(Image.open(SRC / (ORIGIN[name] + '.jpg')).convert('RGB'), float); H, W, _ = im.shape
    m = Image.new('L', (W, H), 0); ImageDraw.Draw(m).polygon(CORE[name], fill=255); core = np.array(m) > 0
    y, x = np.mgrid[0:H, 0:W]; y = y / H - .5; x = x / W - .5
    B = np.stack([x ** i * y ** j for i in range(5) for j in range(5 - i)], -1)
    ok = nd.distance_transform_edt(~core) > 12
    for _ in range(6):   # 매끈한 배경만 골라 다항식으로 맞춘다
        k = np.linalg.lstsq(B[ok][::7], im[ok][::7], rcond=None)[0]; bg = B @ k
        d = np.abs(im - bg).max(2); ok = (d < 13) & ~core
    d = nd.gaussian_filter(d, .7)
    lab, n = nd.label((d > 15) | core); main = lab == lab[H // 2, W // 2]      # 떠다니는 빛 입자는 버린다
    main = nd.binary_fill_holes(main) if name != 'iris' else main
    lo, hi = (22, 60) if name == 'serafin' else (9, 26)   # 세라핀은 머리카락 사이 배경이 남지 않게
    a = np.clip((d - lo) / hi, 0, 1) * nd.binary_dilation(main, iterations=3)
    inside = nd.binary_erosion(nd.binary_closing(main, iterations=4), iterations=5)
    if name == 'serafin': inside[:] = False
    a = np.maximum(a, nd.gaussian_filter((inside | nd.binary_erosion(core, iterations=6)).astype(float), 1.5))
    rgb = np.clip((im - bg * (1 - a[..., None])) / np.maximum(a, .2)[..., None], 0, 255)
    a = a * np.clip((1 - np.arange(H) / H) / .12, 0, 1)[:, None]
    out = Image.fromarray(np.dstack([rgb, a * 255]).astype('uint8'), 'RGBA'); out.save(OUT / (name + '.png')); return out

def ready(name):   # 배경을 이미 뺀 그림. 크기를 맞추고 아래와 잘린 옆만 부드럽게 푼다
    im = Image.open(R / 'astera_battle/Sim/art_src' / (name + '.webp')).convert('RGBA').resize((720, 1052), Image.LANCZOS); a = np.array(im, float)
    a[..., 3] *= np.clip((1 - np.arange(1052) / 1052) / .12, 0, 1)[:, None] * np.clip((.5 - np.abs(np.arange(720) / 719 - .5)) / .05, 0, 1); a[:, :, 3] *= np.clip(np.arange(1052) / 32, 0, 1)[:, None]; Image.fromarray(a.astype('uint8'), 'RGBA').save(OUT / (name + '.png'))

S = 4   # 선을 매끈하게 그리려고 네 배로 그린다
def layer(n, draw):
    i = Image.new('L', (n * S, n * S), 0); draw(ImageDraw.Draw(i), n * S); return i.resize((n, n), Image.LANCZOS)
def blade(d, n, x0, y0, x1, y1, w):   # 가운데가 두꺼운 베기 자국
    dx, dy = x1 - x0, y1 - y0; L = math.hypot(dx, dy); nx, ny = -dy / L, dx / L; top, bot = [], []
    for i in range(41):
        t = i / 40; b = math.sin(t * math.pi); x, y = x0 + dx * t + nx * b * .10, y0 + dy * t + ny * b * .10
        top.append(((x + nx * w * b) * n, (y + ny * w * b) * n)); bot.append(((x - nx * w * b * .3) * n, (y - ny * w * b * .3) * n))
    d.polygon(top + bot[::-1], fill=255)
def star(d, n, cx, cy, r, k=4, inner=.28, f=255):
    d.polygon([((cx + math.sin(math.pi * i / k) * r * (1 if i % 2 == 0 else inner)) * n, (cy - math.cos(math.pi * i / k) * r * (1 if i % 2 == 0 else inner)) * n) for i in range(2 * k)], fill=f)
def shield(d, n, cx, cy, r, f=255):
    d.polygon([((cx + x * r) * n, (cy + y * r) * n) for x, y in [(0, -1), (.35, -.82), (.8, -.72), (.8, 0), (.62, .45), (.3, .8), (0, 1), (-.3, .8), (-.62, .45), (-.8, 0), (-.8, -.72), (-.35, -.82)]], fill=f)
def rays(d, n, r0, r1, k, w):
    for i in range(k):
        t = 2 * math.pi * i / k + .2; d.line([((.5 + math.cos(t) * r0) * n, (.5 + math.sin(t) * r0) * n), ((.5 + math.cos(t) * r1) * n, (.5 + math.sin(t) * r1) * n)], fill=255, width=int(w * n))

def g_slash(d, n): blade(d, n, .16, .80, .86, .18, .075)
def g_cross(d, n): blade(d, n, .12, .74, .88, .24, .085); blade(d, n, .22, .16, .80, .86, .05)
def g_rain(d, n): [blade(d, n, .30 + i * .17, .10 + (i % 2) * .1, .14 + i * .17, .72 + (i % 2) * .12, .035) for i in range(5)]
def g_smash(d, n): blade(d, n, .5, .10, .52, .78, .07); rays(d, n, .30, .42, 9, .022)
def g_guard(d, n): shield(d, n, .5, .52, .34); shield(d, n, .5, .52, .27, 0); star(d, n, .5, .5, .2)
def g_bash(d, n): shield(d, n, .60, .5, .28); [d.line([(.06 * n, y * n), (.30 * n, y * n)], fill=255, width=int(.035 * n)) for y in (.34, .5, .66)]
def g_bolt(d, n): star(d, n, .62, .40, .26, 4, .2); d.line([(.14 * n, .84 * n), (.52 * n, .50 * n)], fill=255, width=int(.045 * n)); d.line([(.12 * n, .66 * n), (.36 * n, .46 * n)], fill=255, width=int(.025 * n))
def g_heal(d, n): d.rounded_rectangle((.43 * n, .24 * n, .57 * n, .76 * n), .05 * n, fill=255); d.rounded_rectangle((.24 * n, .43 * n, .76 * n, .57 * n), .05 * n, fill=255); star(d, n, .80, .24, .11); star(d, n, .22, .78, .08)
def g_burst(d, n): star(d, n, .5, .5, .30, 8, .5); star(d, n, .5, .5, .16, 8, .5, 0); rays(d, n, .33, .43, 12, .02)
def g_strike(d, n): star(d, n, .5, .5, .38, 4, .22); star(d, n, .5, .5, .22, 4, .5)
def g_mark(d, n):
    d.ellipse((.2 * n, .2 * n, .8 * n, .8 * n), outline=255, width=int(.04 * n)); d.ellipse((.40 * n, .40 * n, .60 * n, .60 * n), fill=255)
    for x0, y0, x1, y1 in [(.5, .08, .5, .3), (.5, .7, .5, .92), (.08, .5, .3, .5), (.7, .5, .92, .5)]: d.line((x0 * n, y0 * n, x1 * n, y1 * n), fill=255, width=int(.04 * n))
def g_halt(d, n):   # 봉인 자물쇠
    d.arc((.36 * n, .20 * n, .64 * n, .56 * n), 180, 360, fill=255, width=int(.05 * n)); d.rectangle((.36 * n, .37 * n, .41 * n, .46 * n), fill=255); d.rectangle((.59 * n, .37 * n, .64 * n, .46 * n), fill=255)
    d.rounded_rectangle((.30 * n, .45 * n, .70 * n, .76 * n), .04 * n, fill=255); star(d, n, .5, .605, .12, 4, .3, 0)
def g_none(d, n): pass
def lock(n=64):   # 잠긴 곳 표시. 고리와 몸통에 열쇠 구멍
    return layer(n, lambda d, N: (d.arc((.30 * N, .08 * N, .70 * N, .58 * N), 180, 360, fill=255, width=int(.09 * N)), d.rectangle((.30 * N, .32 * N, .39 * N, .46 * N), fill=255), d.rectangle((.61 * N, .32 * N, .70 * N, .46 * N), fill=255),
        d.rounded_rectangle((.18 * N, .44 * N, .82 * N, .92 * N), .08 * N, fill=255), d.ellipse((.43 * N, .56 * N, .57 * N, .70 * N), fill=0), d.rectangle((.47 * N, .64 * N, .53 * N, .80 * N), fill=0)))

def menu():   # 홈과 아래 메뉴의 아이콘
    def P(d, n, pts, f=255): d.polygon([(x * n, y * n) for x, y in pts], fill=f)
    def E(d, n, cx, cy, r, f=255): d.ellipse(((cx - r) * n, (cy - r) * n, (cx + r) * n, (cy + r) * n), fill=f)
    def R(d, n, x0, y0, x1, y1, r=.04, f=255): d.rounded_rectangle((x0 * n, y0 * n, x1 * n, y1 * n), r * n, fill=f)
    def home(d, n): P(d, n, [(.5, .10), (.95, .50), (.05, .50)]); R(d, n, .18, .46, .82, .90); R(d, n, .42, .60, .58, .92, .02, 0)
    def people(d, n): E(d, n, .5, .29, .20); d.pieslice((.12 * n, .55 * n, .88 * n, 1.31 * n), 180, 360, fill=255); d.rectangle((0, .92 * n, n, n), fill=0)
    def day(d, n): E(d, n, .5, .5, .22); rays(d, n, .32, .45, 8, .075)
    def pair(d, n): E(d, n, .35, .55, .29); E(d, n, .35, .55, .20, 0); d.ellipse((.36 * n, .26 * n, .94 * n, .84 * n), outline=255, width=int(.09 * n))
    def cook(d, n): R(d, n, .14, .42, .86, .86, .12); R(d, n, .08, .30, .92, .38, .03); R(d, n, .42, .16, .58, .28, .04); R(d, n, .0, .50, .12, .60, .03); R(d, n, .88, .50, 1, .60, .03)
    def shop(d, n): d.arc((.30 * n, .08 * n, .70 * n, .56 * n), 180, 360, fill=255, width=int(.075 * n)); P(d, n, [(.14, .32), (.86, .32), (.92, .92), (.08, .92)]); star(d, n, .5, .62, .19, 4, .3, 0)
    def night(d, n): E(d, n, .46, .52, .40); E(d, n, .64, .40, .34, 0); star(d, n, .76, .30, .17, 4, .28)
    def exit(d, n): R(d, n, .12, .10, .60, .90, .05); R(d, n, .21, .19, .60, .81, .02, 0); R(d, n, .36, .44, .74, .56, .02); P(d, n, [(.68, .26), (.95, .50), (.68, .74)])
    def ask(d, n): d.text((.5 * n, .5 * n), '?', fill=255, font=ImageFont.truetype(str(OUT.parent / 'fonts/NotoSansKR-Bold.ttf'), int(1.05 * n)), anchor='mm')
    def check(d, n): E(d, n, .5, .5, .49); d.line([(.26 * n, .52 * n), (.44 * n, .70 * n), (.75 * n, .33 * n)], fill=0, width=int(.12 * n), joint='curve')
    def ring(d, n): d.ellipse((.01 * n, .01 * n, .99 * n, .99 * n), outline=255, width=int(.035 * n))
    for name, draw in dict(help=ask, check=check, exit=exit, ring=ring, disc=lambda d, n: E(d, n, .5, .5, .49), home=home, people=people, day=day, pair=pair, cook=cook, shop=shop, night=night).items():
        m = layer(96, draw); Image.merge('RGBA', [Image.new('L', m.size, 255)] * 3 + [m]).save(OUT / ('m_' + name + '.png'))

def crop(src, cx, cy, r, n):
    if isinstance(src, list):   # 합동기: 두 사람의 얼굴을 비스듬히 나눠 붙인다
        a, b = crop(*src[0], n), crop(*src[1], n); d = ImageDraw.Draw(a); a.paste(b, (0, 0), layer(n, lambda d, N: d.polygon([(.62 * N, 0), (N, 0), (N, N), (.38 * N, N)], fill=255)))
        ImageDraw.Draw(a).line((.62 * n, 0, .38 * n, n), fill=(255, 226, 150), width=6); return a
    return Image.open(SRC / (src + '.jpg')).convert('RGB').crop((cx - r, cy - r, cx + r, cy + r)).resize((n, n), Image.LANCZOS)
def disc(n, r): return layer(n, lambda d, N: d.ellipse(((.5 - r) * N, (.5 - r) * N, (.5 + r) * N, (.5 + r) * N), fill=255))
def ring(im, n, r, w, light=(255, 236, 178), dark=(150, 104, 48)):   # 위는 밝고 아래는 어두운 금테
    m = ImageChops.subtract(disc(n, r), disc(n, r - w)); t = np.linspace(0, 1, n)[:, None, None]
    g = np.array(light) * (1 - t) + np.array(dark) * t; im.paste(Image.fromarray(np.broadcast_to(g, (n, n, 3)).astype('uint8')), (0, 0), m)

def icon(name, who, src, cx, cy, r, glyph, joint=False):
    n = 256; c = COL[who]; base = crop(src, cx, cy, r, n).filter(ImageFilter.GaussianBlur(.6))
    g = np.array(base.convert('L'), float)[..., None] / 255; k = np.array(c)
    art = np.array(ImageEnhance.Contrast(base).enhance(1.2), float) * .68 + (g * k * 1.1 + k * .14) * .32
    y, x = np.mgrid[0:n, 0:n]; v = np.clip(1.15 - np.hypot(x - 128, y - 110) / 150, .25, 1)[..., None]
    im = Image.fromarray(np.clip(art * v * 1.0, 0, 255).astype('uint8'))
    m = layer(n, glyph).resize((200, 200), Image.LANCZOS); f = Image.new('L', (n, n), 0); f.paste(m, (28, 28)); m = f; glow = m.filter(ImageFilter.GaussianBlur(9)).point(lambda p: min(255, int(p * 1.7)))
    im.paste(Image.new('RGB', (n, n), c), (0, 0), glow); im.paste(Image.new('RGB', (n, n), tuple(int(200 + v * .21) for v in c)), (0, 0), m.point(lambda p: int(p * .9)))
    ring(im, n, .492, .04); ring(im, n, .452, .012, (40, 30, 30), (20, 14, 20))
    im = im.convert('RGBA'); im.putalpha(disc(n, .492))
    if joint:   # 합동기는 네 방향 별 장식
        big = Image.new('RGBA', (n, n), (0, 0, 0, 0)); s = Image.new('RGB', (n, n)); s.paste((255, 214, 130), (0, 0, n, n)); big.paste(s, (0, 0), layer(n, lambda d, N: star(d, N, .5, .5, .5, 4, .62)))
        q = im.resize((214, 214), Image.LANCZOS); big.paste(q, (21, 21), q); im = big
    im.save(OUT / ('skill_' + name + '.png'))

def emblem(who, draw):
    n = 128; c = np.array(COL[who]); t = np.linspace(1, .28, n)[:, None, None]
    im = Image.fromarray(np.broadcast_to(c * t * .85, (n, n, 3)).astype('uint8')); im.paste((255, 255, 255), (0, 0, n, n), layer(n, draw))
    ring(im, n, .49, .06); im = im.convert('RGBA'); im.putalpha(disc(n, .49)); im.save(OUT / ('star_' + who + '.png'))
    m = layer(n, draw).crop((12, 12, 116, 116)).resize((n, n), Image.LANCZOS)   # 테 없는 문양: 약점처럼 눌리지 않는 곳에 쓴다
    im = Image.new('RGBA', (n, n), (6, 6, 20, 0)); im.putalpha(m.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(2))); im.paste(Image.new('RGBA', (n, n), tuple(COL[who]) + (255,)), (0, 0), m); im.save(OUT / ('mark_' + who + '.png'))
def e_dawn(d, n): d.polygon([(.5 * n, .14 * n), (.56 * n, .26 * n), (.55 * n, .62 * n), (.45 * n, .62 * n), (.44 * n, .26 * n)], fill=255); d.rectangle((.32 * n, .62 * n, .68 * n, .68 * n), fill=255); d.rectangle((.47 * n, .68 * n, .53 * n, .84 * n), fill=255)
def e_oath(d, n): shield(d, n, .5, .52, .33); star(d, n, .5, .5, .24, 4, .3, 0)
def e_lamp(d, n): d.polygon([(.5 * n, .16 * n), (.62 * n, .36 * n), (.68 * n, .54 * n), (.62 * n, .72 * n), (.5 * n, .8 * n), (.38 * n, .72 * n), (.32 * n, .54 * n), (.42 * n, .42 * n)], fill=255); d.ellipse((.43 * n, .54 * n, .57 * n, .74 * n), fill=0)
def e_scale(d, n):
    d.rectangle((.475 * n, .18 * n, .525 * n, .78 * n), fill=255); d.rectangle((.34 * n, .76 * n, .66 * n, .82 * n), fill=255); d.rectangle((.2 * n, .28 * n, .8 * n, .325 * n), fill=255)
    for x in (.25, .75): d.pieslice(((x - .13) * n, .40 * n, (x + .13) * n, .64 * n), 0, 180, fill=255); d.line((x * n, .3 * n, (x - .11) * n, .52 * n), fill=255, width=int(.018 * n)); d.line((x * n, .3 * n, (x + .11) * n, .52 * n), fill=255, width=int(.018 * n))

if __name__ == '__main__':
    for n in ORIGIN: cutout(n)
    for n in DAY: ready(n)
    icon('s_basic', 'serafin', 'serafin_sword', 362, 620, 170, g_slash)
    icon('s_cleave', 'serafin', 'serafin_sword', 362, 800, 150, g_cross)
    icon('s_rain', 'serafin', 'serafin_sword', 600, 700, 200, g_rain)
    icon('k_basic', 'kaien', 'kaien_origin', 490, 860, 170, g_smash)
    icon('k_guard', 'kaien', 'kaien_origin', 415, 550, 180, g_guard)
    icon('k_bash', 'kaien', 'kaien_origin', 180, 450, 180, g_bash)
    icon('n_basic', 'noel', 'noel_origin', 140, 560, 140, g_bolt)
    icon('n_heal', 'noel', 'noel_origin', 380, 540, 180, g_heal)
    icon('n_burst', 'noel', 'noel_origin', 460, 750, 170, g_burst)
    icon('i_basic', 'iris', 'iris_origin', 390, 920, 130, g_strike)
    icon('i_mark', 'iris', 'iris_origin', 540, 740, 170, g_mark)
    icon('i_halt', 'iris', 'iris_origin', 475, 512, 110, g_halt)
    icon('p_ash', 'serafin', [('serafin_sword', 450, 215, 190), ('kaien_origin', 300, 195, 190)], 0, 0, 0, g_none, True)
    icon('p_rift', 'noel', [('noel_origin', 460, 290, 215), ('iris_origin', 285, 210, 190)], 0, 0, 0, g_none, True)
    emblem('serafin', e_dawn); emblem('kaien', e_oath); emblem('noel', e_lamp); emblem('iris', e_scale)
    for who, (cx, cy, r) in {'serafin': (375, 215, 165), 'kaien': (365, 195, 165), 'noel': (375, 290, 195), 'iris': (352, 210, 165)}.items():
        im = crop(ORIGIN[who], cx, cy, r, 128); ring(im, 128, .49, .05, tuple(min(255, c + 60) for c in COL[who]), COL[who]); im = im.convert('RGBA'); im.putalpha(disc(128, .49)); im.save(OUT / ('face_' + who + '.png'))
    # 마력 보석, 유대 별, 차례 종료 단추, 부드러운 빛
    def flat(name, m): Image.merge('RGBA', [Image.new('L', m.size, 255)] * 3 + [m]).save(OUT / (name + '.png'))
    flat('gem', layer(64, lambda d, n: d.polygon([(.5 * n, .04 * n), (.86 * n, .5 * n), (.5 * n, .96 * n), (.14 * n, .5 * n)], fill=255)))
    flat('bond', layer(64, lambda d, n: star(d, n, .5, .5, .48, 4, .36)))
    flat('lock', lock()); menu()
    flat('glow', disc(128, .30).filter(ImageFilter.GaussianBlur(16)))
    n = 320; im = Image.fromarray((np.array((44, 62, 150))[None, None] * np.linspace(1.35, .35, n)[:, None, None] * np.ones((1, n, 1))).clip(0, 255).astype('uint8'))
    im.paste((120, 150, 240), (0, 0, n, n), layer(n, lambda d, N: star(d, N, .5, .5, .40, 8, .55, 70))); ring(im, n, .492, .035); ring(im, n, .43, .008)
    im = im.convert('RGBA'); im.putalpha(disc(n, .492)); im.save(OUT / 'end.png')
