# 게임 방법 그림. 자동 점검 2000이 찍은 실제 화면을 잘라 번호를 붙인다. 번호 순서는 help.csv 의 points 와 같다.
# 실행: python make_help.py 점검폴더(r2000)
import pathlib, sys
from PIL import Image, ImageDraw, ImageFont
RES = pathlib.Path(__file__).resolve().parents[1] / 'Assets/Resources'
W, H, GOLD = 1500, 843, (255, 208, 122)
FULL, FIGHT = (0, 0, 1920, 1080), (960, 540, 1920, 1080)
PAGES = {   # 화면, 자를 곳(x0 y0 x1 y1), 번호를 붙일 칸(x y 너비 높이)
    'flow': ('홈_serafin', FULL, [(1270, 392, 590, 250), (1270, 656, 346, 170), (1630, 656, 230, 170), (1270, 840, 288, 92)]),
    'turn': ('차례', FULL, [(16, 950, 958, 124), (1152, 684, 540, 112), (1150, 280, 500, 172), (1690, 1008, 206, 60)]),
    'promise': ('약속', FIGHT, [(990, 840, 690, 60), (1682, 840, 222, 188), (1480, 801, 432, 37), (990, 1034, 600, 40)]),
    'mana': ('고른기술', FIGHT, [(1528, 884, 384, 82), (1138, 984, 92, 42), (1528, 968, 140, 88), (1372, 896, 112, 162)]),
    'weak': ('고른기술', (1040, 400, 1760, 805), [(1300, 646, 88, 44), (1160, 714, 226, 22), (1186, 484, 180, 92)]),
    'edge': ('차례', (640, 0, 1280, 360), [(724, 30, 474, 42), (852, 70, 224, 34), (1150, 20, 52, 62)]),
    'grow': ('인물', FULL, [(1480, 206, 340, 78), (640, 390, 1210, 128), (640, 590, 1210, 180), (640, 880, 1210, 76)]),
}
font = ImageFont.truetype(str(RES / 'fonts/NotoSansKR-Bold.ttf'), 40)
for name, (shot, (x0, y0, x1, y1), boxes) in PAGES.items():
    src = next(p for p in pathlib.Path(sys.argv[1]).glob('*.png') if p.stem.split('_', 1)[1] == shot)
    im = Image.open(src).convert('RGB').crop((x0, y0, x1, y1)).resize((W, H), Image.LANCZOS); k = W / (x1 - x0); d = ImageDraw.Draw(im)
    for i, (x, y, w, h) in enumerate(boxes, 1):
        a, b = (x - x0) * k, (y - y0) * k; d.rectangle((a, b, a + w * k, b + h * k), outline=GOLD, width=5)
        # 번호는 글자를 가리지 않게 칸의 왼쪽 바깥에 둔다
        cx, cy = max(a - 26, 34), min(max(b, 34), H - 34) if name == 'edge' else b + h * k / 2; d.ellipse((cx - 30, cy - 30, cx + 30, cy + 30), fill=GOLD, outline=(20, 22, 44), width=4); d.text((cx, cy - 2), str(i), font=font, fill=(20, 22, 44), anchor='mm')
    im.save(RES / f'art/help_{name}.jpg', quality=90)
