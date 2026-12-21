# 네 사람의 전신 그림(art_src/sd_*.png)에서 단색 배경을 빼고, 얼굴 크기와 발 위치를 맞춰 같은 크기의 판에 올린다. 실행: python cut_party.py
import pathlib
import numpy as np
from PIL import Image
HERE = pathlib.Path(__file__).resolve().parent; OUT = HERE.parent / 'Assets/Resources/art'
W, H, BASE = 736, 672, .4175   # 판 크기(게임에서 460x420), 원화 -> 판 배율
# 이름: (키 배율, 공격 자세의 얼굴을 서 있는 자세에 맞추는 배율)
SIZE = {'serafin': (1.0, 1.25), 'kaien': (1.12, 1.15), 'noel': (.90, .97), 'iris': (1.03, 1.0)}

def cut(name, scale):
    im = np.array(Image.open(HERE / 'art_src' / (name + '.png')).convert('RGB'), float); bg = np.median(im[:8].reshape(-1, 3), 0); r, g, b = im[..., 0], im[..., 1], im[..., 2]
    green = bg[1] > bg[0]; key = (g - np.maximum(r, b)) if green else (np.minimum(r, b) - g)
    a = 1 - np.clip((key - 40) / 170, 0, 1); rgb = np.clip((im - bg * (1 - a[..., None])) / np.maximum(a, .1)[..., None], 0, 255)
    if green: rgb[..., 1] = np.minimum(rgb[..., 1], np.maximum(rgb[..., 0], rgb[..., 2]) + 6)   # 가장자리에 밴 배경색을 뺀다
    else: over = np.clip(np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1] - 60, 0, 255); rgb[..., 0] -= over; rgb[..., 2] -= over
    solid = a > .5; ys, xs = np.nonzero(solid); foot = ys.max(); fx = np.nonzero(solid[foot - 50:foot + 1].any(0))[0]; mid = (fx.min() + fx.max()) / 2
    pm = Image.fromarray(np.dstack([rgb * a[..., None], a * 255]).clip(0, 255).astype('uint8'), 'RGBA'); k = BASE * scale
    small = np.array(pm.resize((round(im.shape[1] * k), round(im.shape[0] * k)), Image.LANCZOS), float); al = small[..., 3:] / 255; small[..., :3] = np.where(al > .004, small[..., :3] / np.maximum(al, .004), 0)
    out = Image.new('RGBA', (W, H)); at = (round(W / 2 - mid * k), round(H - 4 - foot * k)); out.paste(Image.fromarray(small.clip(0, 255).astype('uint8'), 'RGBA'), at)
    x0, x1, y0 = at[0] + xs.min() * k, at[0] + xs.max() * k, at[1] + ys.min() * k; assert x0 >= 0 and x1 <= W and y0 >= 0, (name, '판을 벗어남', x0, x1, y0)
    out.save(OUT / (name + '.png'))

for n, (s, atk) in SIZE.items(): cut('sd_' + n, s); cut('sd_' + n + '_atk', s * atk)
