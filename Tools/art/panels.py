"""The page with the days of the campaign: cuts its pictures out of raw shots of the real game.

1. Take the shots:  KROTO_SHOTS=<dir> KROTO_SCENES=postcards, run the PlayMode test PictureTest (needs a display).
2. Cut them:        python3 panels.py <dir> [day ...]

Every day gets a panel (day01.jpg: a close look with something going on) and a wide picture for its card (day01w.jpg).
"""
import os
import sys
from PIL import Image, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/Comic')
PANEL, WIDE = (440, 374), (1140, 416)      # size of the pictures
# day: number of the shot, middle of the cut and its height, in pixels of the 2400 x 1080 shot
CUT = {
    1: (3, 1200, 540, 1080), 2: (3, 1200, 540, 1080), 3: (4, 1200, 540, 1080), 4: (3, 1230, 570, 1020), 5: (5, 1200, 540, 1080),
    6: (3, 1200, 520, 1000), 7: (3, 1180, 500, 980), 8: (3, 800, 480, 900), 9: (3, 1200, 520, 1040), 10: (9, 1200, 540, 1080),
    11: (13, 1190, 540, 1080), 12: (2, 1200, 540, 1080), 13: (5, 1240, 540, 1080), 14: (9, 1300, 540, 1080), 15: (3, 1200, 540, 1080), 16: (8, 1200, 520, 1040),
}
# day: middle of the cut and its width
LOOK = {
    1: (1200, 560, 2300), 2: (1200, 500, 2400), 3: (1200, 640, 2400), 4: (1200, 590, 2400), 5: (1200, 560, 2250), 6: (1200, 580, 2400), 7: (1200, 620, 2130), 8: (1200, 500, 2400),
    9: (1200, 640, 2300), 10: (1200, 640, 2400), 11: (1200, 610, 2400), 12: (1200, 560, 2400), 13: (1200, 482, 2400), 14: (1200, 560, 2400), 15: (1200, 560, 2350), 16: (1200, 642, 2400),
}


def cut(im, cx, cy, w, h, size):
    x0 = min(max(0, cx - w / 2), im.width - w)
    y0 = min(max(0, cy - h / 2), im.height - h)
    # A touch of sharpness: the ink must stay ink after making it smaller.
    return im.crop((int(x0), int(y0), int(x0 + w), int(y0 + h))).resize(size, Image.LANCZOS).filter(ImageFilter.UnsharpMask(1.0, 60, 2))


def main():
    src = sys.argv[1]
    days = [int(d) for d in sys.argv[2:]] or range(1, 17)
    for d in days:
        n, cx, cy, h = CUT[d]
        im = Image.open(os.path.join(src, f'card{d:02}_{n}.png')).convert('RGB')
        cut(im, cx, cy, h * PANEL[0] / PANEL[1], h, PANEL).save(f'{OUT}/day{d:02}.jpg', quality=93, subsampling=0)
        cx, cy, w = LOOK[d]
        im = Image.open(os.path.join(src, f'card{d:02}_w.png')).convert('RGB')
        cut(im, cx, cy, w, w * WIDE[1] / WIDE[0], WIDE).save(f'{OUT}/day{d:02}w.jpg', quality=92, subsampling=0)


if __name__ == '__main__':
    main()
