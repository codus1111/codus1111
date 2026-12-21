# 전장 그림: 바닥이 보이는 서울 배경 3장
import pathlib, sys
import numpy as np
from PIL import Image, ImageFilter
OUT = pathlib.Path(__file__).resolve().parents[1] / 'Assets/Resources/art'; SRC = pathlib.Path(sys.argv[1])   # 원본 그림 폴더

for name, n in (('고요한 심야 지하철 개찰구', 1), ('망원동 옥상의 은빛 별', 3)):
    Image.open(SRC / (name + '.png')).convert('RGB').crop((0, 440, 1024, 1253)).resize((1360, 1080), Image.LANCZOS).save(OUT / f'seoul{n}.jpg', quality=92)
a = Image.open(SRC / '서울 골목 위 갈라진 밤하늘.png').convert('RGB'); k = 1536 / 1050
box = [int(v * k) for v in (536, 335, 686, 408)]; w, h = box[2] - box[0], box[3] - box[1]   # 하늘에 떠 있는 사람을 옆 하늘로 덮는다
m = Image.new('L', (w, h), 0); m.paste(255, (14, 0, w - 14, h - 14)); a.paste(a.crop((box[0] - w, box[1], box[0], box[3])).transpose(Image.FLIP_LEFT_RIGHT), box[:2], m.filter(ImageFilter.GaussianBlur(8)))
top = int(345 * k); a = a.crop((370, top, 370 + int((1024 - top) * 1360 / 1080), 1024)).resize((1360, 1080), Image.LANCZOS)
b = Image.new('RGB', (1360, 1080)); b.paste(a, (0, -150)); b.paste(a.crop((0, 930, 1360, 1080)).transpose(Image.FLIP_TOP_BOTTOM), (0, 930)); b.save(   # 설 자리가 넓도록 올리고 아래는 비춰서 채운다
   OUT / 'seoul2.jpg', quality=92)

