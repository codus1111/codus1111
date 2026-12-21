# 첫 화면 제목. 본명조 중간 굵기, 달빛 같은 색 번짐, 테두리 없이 옅은 그늘만. 실행: python make_logo.py
import pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd
ART = pathlib.Path(__file__).resolve().parents[1] / 'Assets/Resources/art'
def font(s, w): f = ImageFont.truetype('C:/Windows/Fonts/NotoSerifKR-VF.ttf', s); f.set_variation_by_axes([w]); return f
def make(w=450):
    W, H = 1500, 600; m = Image.new('L', (W, H), 0); d = ImageDraw.Draw(m); g = Image.new('L', (W, H), 0); e = ImageDraw.Draw(g)
    x = 60
    for ch in '아스테라': e.text((x, 60), ch, font=font(58, 600), fill=255); x += 82   # 자간을 넓힌 작은 제목
    y = 98                                                                           # 옆으로 흐르는 가는 선과 별
    for i in range(560): e.line((x + 24 + i, y, x + 24 + i, y + 2), fill=int(230 * (1 - i / 560) ** 1.3))
    cx, cy = x + 24, y + 1; e.polygon([(cx, cy - 19), (cx + 4, cy - 4), (cx + 19, cy), (cx + 4, cy + 4), (cx, cy + 19), (cx - 4, cy + 4), (cx - 19, cy), (cx - 4, cy - 4)], fill=255)
    x = 50
    for ch in '경계의 밤': d.text((x, 440), ch, font=font(270, w), fill=255, anchor='ls'); x += 84 if ch == ' ' else 256
    x = 64
    for ch in '지켜지지 못한 약속이 그림자가 되어 서울로 넘어온다': d.text((x, 545), ch, font=font(40, 500), fill=235, anchor='ls'); x += font(40, 500).getlength(ch) + 3
    a, b = (np.asarray(k, float) / 255 for k in (m, g)); t = np.clip((np.arange(H) - 190) / 270, 0, 1)[:, None, None]
    ivory = np.array((250, 250, 255)) * (1 - t) + np.array((178, 192, 226)) * t; gold = np.array((232, 204, 146.)) * np.ones((H, 1, 1))
    ink = np.clip(a + b, 0, 1); shade = np.clip(nd.gaussian_filter(ink, 16) * 1.5 + nd.gaussian_filter(ink, 4) * .5, 0, 1) * .8
    col = (ivory * a[..., None] + gold * b[..., None]) + np.array((6, 7, 20)) * (1 - ink[..., None])
    return Image.fromarray(np.dstack([col, np.maximum(ink, shade) * 255]).clip(0, 255).astype('uint8'), 'RGBA')
if __name__ == '__main__': make().save(ART / 'logo.png')
