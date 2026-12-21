# 채팅판 아스테라 그림을 전투 화면용으로 자르고, 금 간 경계선을 그린다. 적은 cut_foes.py, 전투 인물과 아이콘은 make_ui.py. 실행: python make_art.py
import random, pathlib
from PIL import Image, ImageDraw, ImageFilter
import numpy as np
R = pathlib.Path(__file__).resolve().parents[2]; SRC = R / 'portfolio_com2us/img'; OUT = R / 'astera_battle/Assets/Resources/art'; OUT.mkdir(parents=True, exist_ok=True)

def card(src, name, top=0):   # 전투 카드: 아래와 옆을 투명하게 풀어 배경에 녹인다
    im = Image.open(SRC / src).convert('RGB'); w, h = im.size; im = im.crop((0, top, w, h))
    w, h = im.size; x = np.linspace(-1, 1, w)[None]; y = np.linspace(0, 1, h)[:, None]
    a = np.clip((1 - np.abs(x)) / .16, 0, 1) * np.clip((1 - y) / .22, 0, 1) * np.clip(y / .05, 0, 1)
    im.putalpha(Image.fromarray((a * 255).astype('uint8'))); im.save(OUT / (name + '.png'))
for s, n in [('serafin_human_normal', 'serafin_day'), ('kaien_normal', 'kaien_day'), ('noel_normal', 'noel_day'), ('iris_normal', 'iris_day')]: card(s + '.jpg', n)
P = R / 'proto/img/scene'
for s, n in [('scene_station', 'seoul1'), ('scene_store', 'seoul2'), ('scene_rooftop', 'seoul3')]: Image.open(P / (s + '.jpg')).convert('RGB').save(OUT / (n + '.jpg'), quality=90)
for s, n in {'scene/scene_livingroom': 'day_home', 'scene/scene_gym': 'day_gym', 'scene/scene_cafe': 'day_cafe', 'cg/d6': 'day_umbrella', 'cg/ep1': 'day_bread', 'cg/p2': 'day_gate', 'cg/p3': 'day_desk', 'cg/ep2': 'day_library', 'cg/p4': 'day_storage', 'cg/p1': 'day_nap', 'cg/ep3': 'day_night', 'cg/ep5': 'day_note', 'cg/d1': 'day_fridge'}.items(): Image.open(R / 'proto/img' / (s + '.jpg')).convert('RGB').save(OUT / (n + '.jpg'), quality=90)   # 낮 활동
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
