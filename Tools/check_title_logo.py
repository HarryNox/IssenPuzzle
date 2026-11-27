# tako:run python3 Tools/check_title_logo.py
"""タイトルロゴを測る：大きさ・1 ドット = 4px・アルファ（0 か 255）・色数・Skin.asset の GUID・背景の月との間。
必要な物: Pillow、numpy。基準に届かない物があれば終了コード 1。"""
import os
import re
import sys
import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
PATH = os.path.join(ROOT, 'Assets', 'Art', 'UI', 'Logo', 'title_logo.png')
BG = os.path.join(ROOT, 'Assets', 'Art', 'Backgrounds', 'title_background.png')
MOON = (0xc8, 0xba, 0x8c)
CENTER = (960, 1080 - 760)

a = np.array(Image.open(PATH).convert('RGBA'))
h, w = a.shape[:2]
dots = a[::4, ::4]
grid = bool((np.repeat(np.repeat(dots, 4, 0), 4, 1) == a).all())
alpha = sorted(set(np.unique(a[..., 3]).tolist()))
opaque = a[a[..., 3] == 255][:, :3]
colors = len({tuple(c) for c in opaque.tolist()})
clear = float((a[..., 3] == 0).mean())

skin = open(os.path.join(ROOT, 'Assets', 'Settings', 'Skin.asset')).read()
meta = re.search(r'^guid: (\w+)', open(PATH + '.meta').read(), re.M).group(1)
ref = re.search(r'^  titleLogo: \{fileID: 21300000, guid: (\w+), type: 3\}', skin, re.M)
guid = bool(ref) and ref.group(1) == meta

bg = np.array(Image.open(BG).convert('RGB'))
my, mx = np.where((bg == MOON).all(2))
mc = np.array([mx.mean(), my.mean()])
mr = np.hypot(mx - mc[0], my - mc[1]).max()
ly, lx = np.where(a[..., 3] == 255)
ox, oy = CENTER[0] - w // 2, CENTER[1] - h // 2
gap = float(np.hypot(lx + ox - mc[0], ly + oy - mc[1]).min() - mr)
box = tuple(int(v) for v in (lx.min() + ox, ly.min() + oy, lx.max() + ox + 1, ly.max() + oy + 1))

checks = [
    ('大きさ 1200x400', (w, h) == (1200, 400), f'{w}x{h}'),
    ('1 ドット = 4px', grid, '一致' if grid else '崩れ'),
    ('アルファは 0 か 255', alpha == [0, 255], str(alpha)),
    ('色数 10 以下', colors <= 10, f'{colors} 色（透明を除く）'),
    ('透明が半分以上', clear >= 0.5, f'{clear:.0%}'),
    ('Skin.asset の titleLogo', guid, 'GUID 一致' if guid else 'GUID 不一致'),
    ('月との間 64px 以上', gap >= 64, f'{gap:.0f}px（ロゴの絵の範囲 {box}、月の中心 {tuple(int(v) for v in mc.round())} 半径 {mr:.0f}）'),
]
ok = True
for name, good, value in checks:
    ok &= bool(good)
    print(f"{'OK' if good else 'NG'}  {name:28} {value}")
sys.exit(0 if ok else 1)
