"""Pictures for the page in a store, out of raw shots of the real game.

1. Take the shots:   KROTO_SHOTS=<raw> KROTO_SCENES=store, run the PlayMode test PictureTest (needs a display).
2. Finish them:      python3 store.py <raw> <out> [<raw 4:3> <raw 16:10>]

icon-512.png, feature-1024x500.png and shot1.png ... shot8.png (1920 x 1080) with a word in the box of a comic
narrator; spare1.png and so on to swap them for. The shops also ask for pictures of foldable phones: the same scenes taken
with KROTO_SIZE=1920x1440 (4:3, the inner screen) and KROTO_SIZE=1920x1200 (16:10, the outer one) become fold1.png and on.
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'Fonts', 'Rubik-Black.ttf')
INK, CREAM, RED = (13, 11, 12), (251, 240, 210), (210, 52, 42)

# raw shot, words, where the box goes: t(op) or b(ottom), l(eft), r(ight), m = between the buttons or the middle
SHOTS = [
    ('salvo0_5', '36 способов сказать «БУМ!»', 'tl'),
    ('nuke7', 'Ядрёна бомба гасит солнце', 'bl'),
    ('towers2', 'Каждый взрыв тут праздник', 'tr'),
    ('aim0', 'Тяни, целься, отпускай', 'bm'),
    ('high5', 'Высотные работы без страховки', 'bl'),
    ('wire17', 'В гости по тросу', 'bl'),
    ('arsenal0', None, None),
    ('page0', None, None),
]
SPARE = [('fair3', 'Ярмарка, салют и порох', 'tr'), ('oil5', 'Нефть горит и на воде', 'tl'), ('frigate3', 'Крепость против фрегата', 'tl'), ('volcano8', 'Вулкан играет сам за себя', 'tr'),
         ('salvo1_4', 'Тёплый приём обеспечен', 'br'), ('moon13', 'На Луне всё летит дальше', 'tl'), ('powder3', 'Пороховой завод, искрить нельзя', 'tr'), ('result0', None, None),
         ('iron8', 'Киборг не ходит. Ему и не надо', 'tr')]
# foldable phones: which raw folder (0 = 4:3, 1 = 16:10), then as above
FOLD = [(0, 'towers2', 'Каждый взрыв тут праздник', 'tr'), (0, 'aim0', 'Тяни, целься, отпускай', 'bm'), (0, 'page0', None, None),
        (1, 'fair3', 'Ярмарка, салют и порох', 'tr'), (1, 'arsenal0', None, None)]


def box(text, size=58):
    """The narrator's box: ink on cream with a red edge that slips out below, a little askew."""
    k = 3
    f = ImageFont.truetype(FONT, size * k)
    l, t, r, b = f.getbbox(text)
    px, py = 34 * k, 22 * k
    w, h = r - l + 2 * px, b - t + 2 * py
    m = 26 * k
    im = Image.new('RGBA', (w + 2 * m, h + 2 * m), INK + (0,))
    d = ImageDraw.Draw(im)
    e = 7 * k
    d.rectangle((m + 10 * k - e, m + 11 * k - e, m + w + 10 * k + e, m + h + 11 * k + e), fill=INK)
    d.rectangle((m + 10 * k, m + 11 * k, m + w + 10 * k, m + h + 11 * k), fill=RED)
    d.rectangle((m - e, m - e, m + w + e, m + h + e), fill=INK)
    d.rectangle((m, m, m + w, m + h), fill=CREAM)
    d.text((m + px - l, m + py - t), text, font=f, fill=INK)
    im = im.rotate(1.6, resample=Image.BICUBIC, expand=True)
    return im.resize((im.width // k, im.height // k), Image.LANCZOS)


def main():
    raw, out = sys.argv[1:3]
    os.makedirs(out, exist_ok=True)
    Image.open(os.path.join(HERE, '..', '..', 'Assets', 'Icon', 'full.png')).convert('RGBA').resize((512, 512), Image.LANCZOS).save(os.path.join(out, 'icon-512.png'), optimize=True)
    t = os.path.join(raw, 'store_title0.png')
    if os.path.exists(t):
        Image.open(t).convert('RGB').resize((1024, 500), Image.LANCZOS).save(os.path.join(out, 'feature-1024x500.png'), optimize=True)
    for i, (name, text, at) in enumerate(SHOTS + SPARE, 1):
        finish(raw, name, text, at, os.path.join(out, f'shot{i}.png' if i <= len(SHOTS) else f'spare{i - len(SHOTS)}.png'))
    folds = sys.argv[3:5]
    for i, (which, name, text, at) in enumerate(FOLD if len(folds) == 2 else [], 1):
        finish(folds[which], name, text, at, os.path.join(out, f'fold{i}.png'))


def finish(raw, name, text, at, to):
    p = os.path.join(raw, f'store_{name}.png')
    if not os.path.exists(p):
        print('no', p)
        return
    im = Image.open(p).convert('RGBA')
    if text:
        b = box(text)
        x = 34 if 'l' in at else im.width - b.width - 34 if 'r' in at else (im.width - b.width) // 2 - (112 if 'm' in at else 0)
        y = 30 if 't' in at else im.height - b.height - 40
        im.alpha_composite(b, (x, y))
    im.convert('RGB').save(to, optimize=True)


if __name__ == '__main__':
    main()
