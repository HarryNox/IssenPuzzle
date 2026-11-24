# tako:run python3 Tools/check_backgrounds.py
"""背景 9 枚を測る：大きさ・1 ドット = 4px・色数・Skin.asset の GUID・白い文字とのコントラスト比・ブロックとのコントラスト比。
必要な物: Pillow、numpy。基準に届かない物があれば終了コード 1。"""
import os
import re
import sys
import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
DIR = os.path.join(ROOT, 'Assets', 'Art', 'Backgrounds')
SLOTS = {
    'titleBackground': ('title', 1920), 'puzzleBackground': ('puzzle', 1440), 'scoreZoneBackground': ('score_zone', 480),
    'battleBackground': ('battle', 480), 'characterSelectBackground': ('character_select', 1920),
    'tutorialConfirmBackground': ('tutorial_confirm', 1920), 'creditsBackground': ('credits', 1920),
    'settingsBackground': ('settings', 1920), 'pauseBackground': ('pause', 1920),
}
MOON = (0xc8, 0xba, 0x8c)     # タイトルの月。文字は重ならない（BackgroundTests で確かめる）
BLOCKS = ['Red', 'Blue', 'Yellow', 'Green', 'Paple', 'Water']


def lum(c):
    v = np.asarray(c[:3], float) / 255
    v = np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)
    return float(v @ [0.2126, 0.7152, 0.0722])


def contrast(a, b):
    a, b = sorted((lum(a), lum(b)))
    return (b + 0.05) / (a + 0.05)


ok = True
skin = open(os.path.join(ROOT, 'Assets', 'Settings', 'Skin.asset')).read()
for slot, (name, width) in SLOTS.items():
    path = os.path.join(DIR, name + '_background.png')
    im = Image.open(path).convert('RGB')
    a = np.array(im)
    dots = a[::4, ::4]
    grid = bool((np.repeat(np.repeat(dots, 4, 0), 4, 1) == a).all())
    colors = [c for _, c in im.getcolors()]
    worst = min(contrast((255, 255, 255), c) for c in colors if c != MOON)
    meta = re.search(r'^guid: (\w+)', open(path + '.meta').read(), re.M).group(1)
    ref = re.search(rf'^  {slot}: \{{fileID: 21300000, guid: (\w+), type: 3\}}', skin, re.M)
    guid = bool(ref) and ref.group(1) == meta
    good = im.size == (width, 1080) and grid and len(colors) <= 10 and worst >= 4.5 and guid
    ok &= good
    print(f"{'OK' if good else 'NG'}  {slot:26} {im.size}  4x4px {'一致' if grid else '崩れ'}  {len(colors)} 色  GUID {'一致' if guid else '不一致'}  白文字 {worst:.1f}")
empty = re.search(r'^  titleLogo: \{fileID: 0\}', skin, re.M) is not None
ok &= empty
print('titleLogo は空:', empty)

base = max(Image.open(os.path.join(DIR, 'puzzle_background.png')).convert('RGB').getcolors())[1]
for n in BLOCKS:
    p = np.array(Image.open(os.path.join(ROOT, 'Assets', 'Art', 'Blocks', n + '_Block.png')).convert('RGB'))
    c = p[p.shape[0] // 2, p.shape[1] // 2]
    print(f'ブロック {n:6} と板壁のコントラスト比 {contrast(c, base):.1f}')
sys.exit(0 if ok else 1)
