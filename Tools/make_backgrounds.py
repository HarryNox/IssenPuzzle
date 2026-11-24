# tako:run python3 Tools/make_backgrounds.py
"""背景 9 枚（Assets/Art/Backgrounds/）を描く。

使い方: python3 Tools/make_backgrounds.py [出力先]
必要な物: Pillow。何度描いても同じ画像になる。

1 ドット = 画面の 4px。480x270（パズル側 360x270、左側 120x270）のドットで描き、最近傍で 4 倍にして保存する。
左右・上下の端は、16:9 でない画面で同じ色のまま外へ伸びる（UIFactory.CreateBackground）。端の近くには細かい物を置かない。
"""
import math
import os
import sys
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', 'Assets', 'Art', 'Backgrounds')
DOT = 4


def hx(c):
    return (int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16))


# 夜の藍
SKY0 = hx('12172c')
SKY1 = hx('1a2240')
SKY2 = hx('222c50')
SKY3 = hx('2c3864')
LINE = hx('36447a')
# 板
WOOD0 = hx('1c161c')
WOOD1 = hx('2a2126')
WOOD2 = hx('42332f')
WOOD3 = hx('584238')
# 月・星
MOON = hx('c8ba8c')
STAR = hx('5a689a')


class Canvas:
    def __init__(self, w, h, fill):
        self.w, self.h = w, h
        self.im = Image.new('RGB', (w, h), fill)
        self.p = self.im.load()

    def px(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.p[x, y] = c

    def rect(self, x, y, w, h, c):
        for j in range(y, y + h):
            for i in range(x, x + w):
                self.px(i, j, c)

    def disc(self, cx, cy, r, c):
        for y in range(cy - r, cy + r + 1):
            for x in range(cx - r, cx + r + 1):
                if (x - cx) ** 2 + (y - cy) ** 2 <= r * r + r * 0.6:
                    self.px(x, y, c)

    def ridge(self, points, c):
        """山なみ。points は (x, 稜線の y)。2 ドット幅の段にして下まで塗る。"""
        for x in range(0, self.w, 2):
            for (x0, y0), (x1, y1) in zip(points, points[1:]):
                if x0 <= x <= x1:
                    y = round(y0 + (y1 - y0) * (x - x0) / (x1 - x0))
                    self.rect(x, y, 2, self.h - y, c)
                    break

    def stars(self, points):
        for x, y in points:
            self.px(x, y, STAR)

    def cloud(self, x, y, w, c):
        """横長の霞。4 ドットの帯 2 本をずらして重ねる。"""
        self.rect(x + 2, y, w - 4, 1, c)
        self.rect(x, y + 1, w, 4, c)
        self.rect(x + 2, y + 5, w - 4, 1, c)
        self.rect(x + w // 3 + 2, y + 6, w // 2 - 4, 1, c)
        self.rect(x + w // 3, y + 7, w // 2, 4, c)
        self.rect(x + w // 3 + 2, y + 11, w // 2 - 4, 1, c)

    def planks_h(self, y, h, pitch, c, line):
        """横板。"""
        self.rect(0, y, self.w, h, c)
        for j in range(y, y + h, pitch):
            self.rect(0, j, self.w, 1, line)

    def save(self, name):
        os.makedirs(OUT, exist_ok=True)
        path = os.path.join(OUT, name + '.png')
        self.im.resize((self.w * DOT, self.h * DOT), Image.NEAREST).save(path, optimize=True)
        print(os.path.relpath(path), (self.w * DOT, self.h * DOT), len(self.im.getcolors()), '色')


def title():
    c = Canvas(480, 270, SKY1)
    c.stars([(30, 34), (74, 86), (112, 22), (190, 14), (262, 26), (330, 12), (366, 60), (398, 100), (458, 92), (50, 130)])
    c.disc(430, 44, 21, MOON)
    c.ridge([(0, 196), (60, 168), (120, 198), (200, 176), (280, 206), (360, 160), (430, 190), (480, 172)], SKY3)
    c.ridge([(0, 218), (90, 204), (170, 226), (250, 212), (340, 228), (420, 206), (480, 216)], SKY2)
    c.rect(0, 240, 480, 30, SKY0)
    c.save('title_background')


def puzzle():
    c = Canvas(360, 270, WOOD1)
    for x in range(42, 360, 32):
        c.rect(x, 0, 1, 270, WOOD0)
    c.rect(0, 0, 10, 270, WOOD2)
    c.rect(0, 0, 1, 270, WOOD0)
    c.rect(1, 0, 1, 270, WOOD3)
    c.rect(10, 0, 1, 270, WOOD0)
    c.save('puzzle_background')


def battle():
    c = Canvas(120, 270, SKY1)
    c.ridge([(0, 168), (34, 148), (64, 172), (94, 152), (120, 166)], SKY3)
    c.ridge([(0, 196), (50, 184), (84, 198), (120, 188)], SKY2)
    c.rect(0, 222, 120, 48, SKY0)
    c.save('battle_background')


def score_zone():
    c = Canvas(120, 270, SKY1)
    for x, w, joints, col in ((3, 5, (38, 96, 154, 212), SKY3), (11, 3, (64, 126, 188), SKY2), (112, 5, (20, 82, 144, 206), SKY3)):
        c.rect(x, 0, w, 222, col)
        for y in joints:
            c.rect(x, y, w, 1, SKY0)
    c.rect(0, 222, 120, 48, SKY0)
    c.save('score_zone_background')


def shoji(c, x, y, w, h, cols, rows):
    """障子 1 枚（木の枠と桟、紙）。"""
    c.rect(x, y, w, h, WOOD0)
    c.rect(x + 1, y, w - 2, h, WOOD2)
    ix, iy, iw, ih = x + 4, y + 4, w - 8, h - 8
    c.rect(ix, iy, iw, ih, SKY3)
    for i in range(1, cols):
        c.rect(ix + iw * i // cols, iy, 1, ih, WOOD2)
    for i in range(1, rows):
        c.rect(ix, iy + ih * i // rows, iw, 1, WOOD2)


def character_select():
    c = Canvas(480, 270, SKY1)
    for x in (0, 60, 360, 420):
        shoji(c, x, 12, 60, 224, 2, 4)
    c.rect(0, 0, 480, 12, WOOD1)
    c.rect(0, 11, 480, 1, WOOD0)
    c.rect(0, 236, 480, 34, WOOD1)
    c.rect(0, 236, 480, 1, WOOD0)
    c.rect(0, 237, 480, 1, WOOD3)
    c.save('character_select_background')


def tutorial_confirm():
    c = Canvas(480, 270, SKY2)
    c.rect(0, 0, 480, 22, WOOD1)
    c.rect(0, 21, 480, 1, WOOD0)
    for x in (36, 428):
        c.rect(x, 0, 16, 218, WOOD2)
        c.rect(x, 0, 1, 218, WOOD0)
        c.rect(x + 1, 0, 1, 218, WOOD3)
        c.rect(x + 15, 0, 1, 218, WOOD0)
    c.planks_h(218, 52, 13, WOOD1, WOOD0)
    c.rect(0, 219, 480, 1, WOOD3)
    c.save('tutorial_confirm_background')


def credits():
    c = Canvas(480, 270, SKY1)
    c.stars([(26, 26), (140, 12), (236, 18), (330, 10), (456, 30), (40, 104), (444, 148)])
    for x, y, w in ((-20, 60, 100), (404, 84, 110), (-30, 190, 130), (372, 206, 130)):
        c.cloud(x, y, w, SKY3)
    c.rect(0, 250, 480, 20, SKY0)
    c.save('credits_background')


def settings():
    c = Canvas(480, 270, SKY1)
    r = 16
    for row, cy in enumerate((256, 264, 272)):
        for cx in range(-r if row % 2 else 0, 480 + r * 2, r * 2):
            for k, col in ((r, LINE), (r - 2, SKY2), (r - 6, LINE), (r - 8, SKY2)):
                for y in range(cy - r, cy + 1):
                    for x in range(cx - r, cx + r + 1):
                        if (x - cx) ** 2 + (y - cy) ** 2 <= k * k + k * 0.6:
                            c.px(x, y, col)
    c.rect(0, 264, 480, 6, SKY0)
    c.save('settings_background')


def pause():
    c = Canvas(480, 270, SKY0)
    c.disc(240, 135, 122, SKY3)
    c.disc(240, 135, 119, SKY1)
    c.save('pause_background')


for f in (title, puzzle, score_zone, battle, character_select, tutorial_confirm, credits, settings, pause):
    f()
