# 채팅판 아스테라 그림을 전투 화면용으로 자르고, 금 간 경계선을 그린다. 적은 cut_foes.py, 인물과 아이콘은 make_ui.py. 실행: python make_art.py
import random, pathlib
from PIL import Image, ImageDraw, ImageFilter
import numpy as np
R = pathlib.Path(__file__).resolve().parents[2]; SRC = R / 'portfolio_com2us/img'; OUT = R / 'astera_battle/Assets/Resources/art'; OUT.mkdir(parents=True, exist_ok=True)

P = R / 'proto/img/scene'
for s, n in [('scene_station', 'seoul1'), ('scene_store', 'seoul2'), ('scene_rooftop', 'seoul3')]: Image.open(P / (s + '.jpg')).convert('RGB').save(OUT / (n + '.jpg'), quality=90)
for s, n in {'scene/scene_livingroom': 'day_home', 'scene/scene_gym': 'day_gym', 'scene/scene_cafe': 'day_cafe', 'cg/d6': 'day_umbrella', 'cg/ep1': 'day_bread', 'cg/p2': 'day_gate', 'cg/p3': 'day_desk', 'cg/ep2': 'day_library', 'cg/p4': 'day_storage', 'cg/p1': 'day_nap', 'cg/ep3': 'day_night', 'cg/ep5': 'day_note', 'cg/d1': 'day_fridge'}.items(): Image.open(R / 'proto/img' / (s + '.jpg')).convert('RGB').save(OUT / (n + '.jpg'), quality=90)   # 낮 활동
def home():   # 홈의 거실: 가로로 잘라 키우고, 스탠드 불빛이 도는 따뜻한 방으로 밝힌다
    im = Image.open(R / 'proto/img/scene/scene_livingroom.jpg').convert('RGB').crop((0, 170, 640, 530)).resize((1920, 1080), Image.LANCZOS); a = np.array(im, float) / 255
    y, x = np.mgrid[0:1080, 0:1920]; lamp = np.exp(-(((x - 700) / 760) ** 2 + ((y - 330) / 520) ** 2))[..., None]
    a = a ** .82 * (1 + lamp * np.array([.52, .30, .06])) * np.array([1.05, 1.0, .98]); Image.fromarray((np.clip(a, 0, 1) * 255).astype('uint8')).save(OUT / 'home.jpg', quality=90)
def rooftop():   # 홈의 단체: 왼쪽 위 프로필과 오른쪽 단추에 얼굴이 가리지 않게 옮기고, 빈 위쪽은 하늘로, 빈 오른쪽은 이리스 옆의 도시를 되비춰 잇는다
    a = np.array(Image.open(SRC / 'group.jpg').convert('RGB').resize((1620, 1080), Image.LANCZOS), float); left, down = 170, 130; end = 1620 - left; blur = lambda b, r: np.array(Image.fromarray(b.astype('uint8')).filter(ImageFilter.GaussianBlur(r)), float)
    out = np.zeros((1080, 1920, 3)); out[down:, :end] = a[:-down, left:]; k = 120; n = np.arange(1920 - end) % (2 * k); n = np.where(n < k, n, 2 * k - 1 - n); out[:, end:] = out[:, end - 1 - n]
    out[:down] = np.median(out[down:down + 6], axis=(0, 1)) * np.linspace(.72, 1, down)[:, None, None]; y = np.clip((np.arange(1080) - down) / 60, 0, 1)[:, None, None]; sky = np.median(out[down:down + 6], axis=(0, 1)); top = out[down:down + 60]; lum = top.mean(2, keepdims=True)
    w = y[down:down + 60]; thin = lum < 75; out[down:down + 60] = np.where(thin & (np.abs(top - sky).max(2, keepdims=True) < 26), top * w + sky * (1 - w), top)
    low = np.clip((np.arange(1080) - 440) / 80, 0, 1)[:, None, None]; side = out[:, end - 40:].copy(); m = np.clip(np.arange(side.shape[1]) / 80, 0, 1)[None, :, None] * low; out[:, end - 40:] = side * (1 - m) + blur(side, 40) * m
    out *= 1 - .45 * np.clip((np.arange(1920) - end) / 420, 0, 1)[None, :, None]; Image.fromarray(np.clip(out, 0, 255).astype('uint8')).save(OUT / 'home_all.jpg', quality=90)
    f = Image.open(SRC / 'group.jpg').convert('RGB').crop((480, 230, 1160, 910)).resize((128, 128), Image.LANCZOS).convert('RGBA')   # 프로필 얼굴
    m = Image.new('L', (512, 512), 0); ImageDraw.Draw(m).ellipse((4, 4, 508, 508), fill=255); f.putalpha(m.resize((128, 128), Image.LANCZOS)); g = Image.new('L', (512, 512), 0); ImageDraw.Draw(g).ellipse((4, 4, 508, 508), outline=255, width=24)
    f.paste((255, 214, 130, 255), (0, 0), g.resize((128, 128), Image.LANCZOS)); f.save(OUT / 'face_all.png')
home(); rooftop()
im = Image.open(SRC / 'cg_ashnight.jpg').convert('RGB'); w, h = im.size
im.crop((int(w * .43), 0, int(w * .80), h)).resize((780, 1400), Image.LANCZOS).save(OUT / 'astera.jpg', quality=90)
Image.open(SRC / 'astera_key.jpg').convert('RGB').save(OUT / 'title.jpg', quality=90)

random.seed(8); im = Image.new('L', (240, 1080), 0); d = ImageDraw.Draw(im); x, y, pts = 120, -10, [(120, -10)]   # 금 간 경계선
while y < 1090: y += random.randint(24, 70); x = max(80, min(160, x + random.randint(-34, 34))); pts.append((x, y))
d.line(pts, fill=255, width=5)
for px, py in pts[1:-1]:
    if random.random() < .7: dx = random.choice((-1, 1)); d.line((px, py, px + dx * random.randint(20, 70), py + random.randint(-30, 50)), fill=190, width=2)
a = np.clip(np.array(im, float) + np.array(im.filter(ImageFilter.GaussianBlur(12)), float) * 1.6, 0, 255)
Image.fromarray(np.dstack([np.full((1080, 240), 205), np.full((1080, 240), 225), np.full((1080, 240), 255), a]).astype('uint8'), 'RGBA').save(OUT / 'crack.png')
