# tako:run python3 Tools/make_title_logo.py
"""タイトルロゴ「一閃パズル」（Assets/Art/UI/Logo/title_logo.png）を描く。

使い方: python3 Tools/make_title_logo.py [出力先の PNG] [--preview 確認画像.png]
必要な物: Pillow。何度描いても同じ画像になる。

1 ドット = 画面の 4px。300x100 のドットで描き、最近傍で 4 倍にして 1200x400 で保存する。
文字は線（太さ・向き）で描き起こし、墨の縁と影を付ける。「一閃」を斬撃の光が斜めに走り、上の側が線に沿ってずれる。
--preview を付けると、タイトルの背景に重ねた等倍・小さい画面の大きさ・拡大を並べた確認画像も書き出す。
"""
import math
import os
import sys
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, '..')
DEFAULT_OUT = os.path.join(ROOT, 'Assets', 'Art', 'UI', 'Logo', 'title_logo.png')
W, H, DOT = 300, 100, 4


def hx(c):
    return (int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16), 255)


CLEAR = (0, 0, 0, 0)
INK = hx('181820')
SHADOW = hx('0c0e1c')
CREAM = hx('fffaf0')
GOLD = hx('d6aa3c')
RED = hx('c83a32')
RED_LIGHT = hx('ff8a6a')
FLASH = hx('ffffff')
GLOW = hx('8ec8ff')

SLASH = ((2, 86), (152, 4))
SHIFT = (2, -1)


class Mask:
    def __init__(self):
        self.on = set()

    def rect(self, x, y, w, h):
        for j in range(y, y + h):
            for i in range(x, x + w):
                self.on.add((i, j))

    def dot(self, cx, cy, t):
        r = t / 2
        for j in range(math.floor(cy - r), math.ceil(cy + r) + 1):
            for i in range(math.floor(cx - r), math.ceil(cx + r) + 1):
                if (i + 0.5 - cx) ** 2 + (j + 0.5 - cy) ** 2 <= r * r:
                    self.on.add((i, j))

    def stroke(self, points, t):
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            n = max(1, int(math.hypot(x1 - x0, y1 - y0) * 2))
            for k in range(n + 1):
                self.dot(x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n, t)

    def ring(self, cx, cy, r, t):
        for j in range(int(cy - r - 1), int(cy + r + 2)):
            for i in range(int(cx - r - 1), int(cx + r + 2)):
                d = math.hypot(i + 0.5 - cx, j + 0.5 - cy)
                if r - t <= d <= r:
                    self.on.add((i, j))


def glyph(ox, oy, draw):
    m = Mask()
    draw(m)
    return {(x + ox, y + oy) for x, y in m.on}


def ichi(m):
    m.stroke([(8, 31), (30, 30), (58, 28)], 9)
    m.dot(9, 30, 11)
    m.dot(57, 30, 12)


def sen(m):
    for x0, side, inner in ((2, 0, 20), (38, 1, 38)):
        m.rect(x0, 0, 24, 6)
        m.rect(x0 + (7 if side == 0 else 2), 11, 15, 4)
        m.rect(x0, 19, 24, 5)
        m.rect(inner, 0, 6, 24)
    m.rect(2, 0, 7, 64)
    m.rect(55, 0, 7, 59)
    m.rect(46, 57, 16, 7)
    m.rect(44, 53, 5, 6)
    m.stroke([(32, 30), (29, 41), (23, 51), (16, 58)], 7)
    m.stroke([(31, 40), (37, 48), (45, 55)], 7)


def pa(m):
    m.stroke([(15, 8), (13, 22), (8, 34), (3, 42)], 7)
    m.stroke([(25, 10), (31, 22), (38, 34), (43, 42)], 7)
    m.ring(40, 3, 5.5, 3)


def zu(m):
    m.rect(3, 3, 29, 6)
    m.stroke([(31, 6), (25, 20), (14, 33), (3, 43)], 7)
    m.stroke([(20, 26), (32, 34), (43, 43)], 7)
    m.stroke([(37, -4), (39, 3)], 3)
    m.stroke([(43, -4), (45, 3)], 3)


def ru(m):
    m.stroke([(11, 4), (11, 24), (8, 35), (3, 43)], 7)
    m.stroke([(26, 2), (26, 41), (34, 37), (43, 27)], 7)


def side(x, y):
    (x0, y0), (x1, y1) = SLASH
    return (x1 - x0) * (y + 0.5 - y0) - (y1 - y0) * (x + 0.5 - x0)


def dist(x, y):
    (x0, y0), (x1, y1) = SLASH
    return abs(side(x, y)) / math.hypot(x1 - x0, y1 - y0)


def cut(cells):
    out = set()
    for x, y in cells:
        if side(x, y) < 0:
            out.add((x + SHIFT[0], y + SHIFT[1]))
        else:
            out.add((x, y))
    return out


def grow(cells, r):
    out = set(cells)
    for x, y in cells:
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if abs(dx) + abs(dy) <= r + r // 2:
                    out.add((x + dx, y + dy))
    return out


def draw():
    kanji = cut(glyph(6, 16, ichi) | glyph(72, 16, sen))
    kana = glyph(146, 34, pa) | glyph(196, 34, zu) | glyph(246, 34, ru)
    fill = kanji | kana
    edge = grow(fill, 2)
    shade = {(x, y + 3) for x, y in edge}

    im = Image.new('RGBA', (W, H), CLEAR)
    p = im.load()

    def put(cells, c):
        for x, y in cells:
            if 0 <= x < W and 0 <= y < H:
                p[x, y] = c

    put(shade, SHADOW)
    put(edge, INK)
    for x, y in kanji:
        under = (x, y + 2) not in kanji
        put([(x, y)], GOLD if y >= 50 or under else CREAM)
    for x, y in kana:
        top = (x, y - 2) not in kana
        put([(x, y)], RED_LIGHT if top else RED)

    (x0, y0), (x1, y1) = SLASH
    n = int(math.hypot(x1 - x0, y1 - y0))
    for k in range(n + 1):
        f = k / n
        width = 0.6 + 2.6 * math.sin(math.pi * f) ** 0.6
        cx, cy = x0 + (x1 - x0) * f, y0 + (y1 - y0) * f
        for j in range(int(cy) - 4, int(cy) + 5):
            for i in range(int(cx) - 4, int(cx) + 5):
                if not (0 <= i < W and 0 <= j < H):
                    continue
                d = dist(i, j)
                if d <= width * 0.55:
                    p[i, j] = FLASH
                elif d <= width * 0.55 + 1 and p[i, j] != FLASH and width > 1:
                    p[i, j] = GLOW
    return im


def preview(logo, path):
    from PIL import ImageDraw, ImageFont
    font = ImageFont.truetype(os.path.join(ROOT, 'Assets', 'Art', 'UI', 'Font', 'DotGothic16-Regular.ttf'), 32)
    bg = Image.open(os.path.join(ROOT, 'Assets', 'Art', 'Backgrounds', 'title_background.png')).convert('RGBA')
    full = bg.copy()
    full.alpha_composite(logo, (360, 120))
    small = full.resize((1280, 720), Image.NEAREST)
    zoom = full.crop((360, 120, 1560, 520)).resize((2400, 800), Image.NEAREST)
    pad, label = 40, 56
    sheet = Image.new('RGBA', (pad * 3 + 1920 + 1280, pad * 2 + label * 2 + 1080 + pad + 800), hx('303030'))
    d = ImageDraw.Draw(sheet)
    d.text((pad, pad), '等倍（1920x1080 のタイトル画面）', font=font, fill=CREAM)
    sheet.alpha_composite(full, (pad, pad + label))
    d.text((pad * 2 + 1920, pad), '1280x720 の画面', font=font, fill=CREAM)
    sheet.alpha_composite(small, (pad * 2 + 1920, pad + label))
    y = pad + label + 1080 + pad
    d.text((pad, y), '2 倍に拡大（1 ドット = 8px）', font=font, fill=CREAM)
    sheet.alpha_composite(zoom, (pad, y + label))
    sheet.convert('RGB').save(path)


def main():
    args = sys.argv[1:]
    prev = None
    if '--preview' in args:
        i = args.index('--preview')
        prev = args[i + 1]
        del args[i:i + 2]
    out = args[0] if args else DEFAULT_OUT
    logo = draw()
    big = logo.resize((W * DOT, H * DOT), Image.NEAREST)
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    big.save(out)
    print(out, big.size, len(big.getcolors()), '色（透明を含む）')
    if prev:
        preview(big, prev)
        print(prev)


if __name__ == '__main__':
    main()
