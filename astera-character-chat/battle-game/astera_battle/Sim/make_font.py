# 가변 글꼴 본명조에서 게임에 쓸 굵기만 떼어 낸다. 유니티는 가변 글꼴의 굵기를 고르지 못한다. 한글은 KS 완성형까지. 실행: python make_font.py
import pathlib
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
OUT = pathlib.Path(__file__).resolve().parents[1] / 'Assets/Resources/fonts'
cp = set(range(32, 127)) | {0xB7, 0x2026, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D}
for a in range(0xA1, 0xFF):
    for b in range(0xA1, 0xFF):
        try: c = ord(bytes((a, b)).decode('euc-kr'))
        except (UnicodeDecodeError, TypeError): continue
        if 0xAC00 <= c <= 0xD7A3 or 0x3000 <= c < 0x3200: cp.add(c)
for name, w in (('SemiBold', 600), ('Black', 900)):   # SemiBold: 제목과 단추, Black: 피해 숫자와 기술 이름
    f = TTFont('C:/Windows/Fonts/NotoSerifKR-VF.ttf'); o = subset.Options(); o.name_IDs = ['*']; o.layout_features = ['kern', 'ccmp', 'locl']
    s = subset.Subsetter(o); s.populate(unicodes=cp); s.subset(f); f = instancer.instantiateVariableFont(f, {'wght': w}); f['OS/2'].usWeightClass = w
    for i, v in ((1, f'Noto Serif KR {name}'), (4, f'Noto Serif KR {name}'), (6, f'NotoSerifKR-{name}')): f['name'].setName(v, i, 3, 1, 0x409)
    f.save(OUT / f'NotoSerifKR-{name}.ttf')
