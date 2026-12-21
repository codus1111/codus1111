# 회색 배경의 적 원화(art_src)를 오려 내고, 약점 두 색의 테두리 빛을 입힌다. 실행: python cut_foes.py
import pathlib
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as nd

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE.parent / 'Assets/Resources/art'
COL = {'새벽': (196, 234, 255), '맹세': (84, 136, 255), '등불': (190, 130, 255), '저울': (60, 224, 150)}

def cut(name, c1, c2, dark):
    im = np.array(Image.open(HERE / 'art_src' / (name + '.png')).convert('RGB'), float)
    H, W, _ = im.shape
    edge = np.concatenate([im[:6].reshape(-1, 3), im[-6:].reshape(-1, 3), im[:, :6].reshape(-1, 3), im[:, -6:].reshape(-1, 3)])
    bg = np.median(edge, 0)
    dist = np.abs(nd.gaussian_filter(im, (.8, .8, 0)) - bg).max(2)
    lab, n = nd.label(dist < 11)
    size = nd.sum(np.ones((H, W)), lab, range(n + 1))
    border = np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    keep = np.zeros(n + 1, bool); keep[border] = True; keep |= size > 260; keep[0] = False   # 팔과 몸 사이 같은 막힌 틈도 지운다
    back = keep[lab]
    lum = im.mean(2)
    near = nd.distance_transform_edt(~back)
    rough = nd.gaussian_filter(nd.gaussian_gradient_magnitude(lum, 1), 3)
    sat = im.max(2) - im.min(2)
    smoke = (near < 26) & (rough < 13) & (sat < 14) & (lum > 60)          # 매끈한 회색은 연기로 보고 어두운 만큼만 남긴다
    un = np.clip((bg.mean() - lum) / (bg.mean() - 40), 0, 1)
    a = np.where(back, 0, np.where(smoke, un, np.where(near < 2.5, np.clip(dist / 70, 0, 1), 1)))
    a = nd.gaussian_filter(a, .7)
    rgb = np.clip((im - bg * (1 - a[..., None])) / np.maximum(a, .12)[..., None], 0, 255)
    rgb = np.clip(rgb * dark, 0, 255)

    solid = nd.gaussian_filter((a > .6).astype(float), 1.2)
    rim = np.clip(solid - nd.gaussian_filter(nd.binary_erosion(solid > .5, iterations=5).astype(float), 3), 0, 1)
    xs = np.nonzero(solid > .5)[1]; mid = np.median(xs); t = np.clip((np.arange(W) - mid) / (W * .3) + .5, 0, 1)[None, :, None]
    col = np.array(COL[c1]) * (1 - t) + np.array(COL[c2]) * t
    rgb = 255 - (255 - rgb) * (255 - col * rim[..., None] * .8) / 255
    halo = nd.gaussian_filter((a > .5).astype(float), 11) * .5 * (1 - a)
    A = a + halo
    rgb = (rgb * a[..., None] + col * halo[..., None]) / np.maximum(A, 1e-3)[..., None]
    out = Image.fromarray(np.dstack([np.clip(rgb, 0, 255), A * 255]).astype('uint8'), 'RGBA')
    ys, xs = np.nonzero(A > .03)
    out.crop((max(0, xs.min() - 4), max(0, ys.min() - 4), xs.max() + 4, ys.max() + 4)).save(OUT / (name + '.png'))

cut('shard', '등불', '새벽', .85)
cut('echo', '등불', '저울', .72)
cut('ward', '저울', '등불', .72)
cut('knight', '맹세', '저울', .68)
cut('boss', '새벽', '맹세', .72)
