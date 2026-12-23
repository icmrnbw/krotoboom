"""The icon of the game and its splash: python3 icon.py [dir for a preview sheet]

Assets/Icon/  fore.png, back.png, mono.png   layers of the Android icon (432 = 108 dp, the middle 66 dp are always visible)
              full.png                       the whole icon as one square, for old launchers and the store
              splash.png                     the logo on ink for the first second of the start
"""
import json
import math
import os
import random
import sys
import cv2
import numpy as np
from PIL import Image
import cast
import fx
import ui
from build import drawn
from eng import *

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Icon')
R0 = '#c8372a'
ITEM = (18.5, 53.5, -27)          # where the stick sits between the teeth and how it leans
LOOK = dict(cx=18, cy=67, turn=9)


def star(cx, cy, r0, r1, n, seed, sq=1.0, turn=0.0):
    r = random.Random(seed)
    q = []
    for i in range(n * 2):
        a = turn + math.pi * i / n + r.uniform(-.05, .05)
        R = (r0 if i % 2 == 0 else r1) * r.uniform(.9, 1.08)
        q.append((cx + R * math.cos(a), cy + R * math.sin(a) * sq))
    return P(*q)


def back(cv):
    """100 x 100: a red sky in dots with a blast behind the head."""
    cv.flat(P((-9, -9), (109, -9), (109, 109), (-9, 109)), R0)
    p = 4.4
    for i in range(-3, 30):                 # ink dots, thicker towards the corners
        for j in range(-3, 34):
            x, y = (i + .5 * (j % 2)) * p, j * p * .866
            d = math.hypot(x - 50, y - 50) / 50
            q = p * .62 * max(0, min(1, (d - .62) / .9)) ** .7
            if q > .25:
                cv.flat(EL(x, y, q, q), INK)
    cv.flat(star(50, 50, 50, 32, 15, 4), INK)
    cv.flat(star(50, 50, 46, 29, 15, 4), '#e2542a')
    cv.flat(star(50, 50, 38.5, 24.5, 15, 4), '#f0972e')
    cv.flat(star(50, 50, 31, 20, 15, 4), '#ffd16e')


def head(size, units, cx, cy, rim=1.0, turn=0.0):
    """The wild one with a lit stick between his teeth, coming in from the lower left corner. size x size pixels show
    units x units mole units around the point (cx, cy) of the mole; rim = the width of the extra contour in units."""
    box = (-70, -4, 90, 124)
    D = max(4.0, size / units * 1.6)
    im, _ = cast.face('nyuh', D, box, item=ITEM)
    a = Image.fromarray(im)
    f = tip(im)
    sp, (px, py), _ = drawn(lambda cv: [cv.flat(star(0, 0, q * 13, q * 5.6, 8, 3), c) for q, c in ((1, INK), (.82, '#f0972e'), (.58, '#ffd16e'), (.32, '#fffbe8'))], (-15, -15, 15, 15), .75, D * 1.15)
    a.alpha_composite(Image.fromarray(sp), (int(f[0] - px), int(f[1] - (sp.shape[0] - py))))
    # pixel of the result -> pixel of the source
    k = units / size
    c, q = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    def src(u, v):
        x, y = (u - size / 2) * k, (size / 2 - v) * k
        x, y = c * x + q * y, -q * x + c * y
        return (cx + x - box[0]) * D, (box[3] - (cy + y)) * D
    o, ux, vy = src(0, 0), src(1, 0), src(0, 1)
    A = np.array(a).astype(np.float32)
    A[..., :3] *= A[..., 3:] / 255
    M = np.array([[ux[0] - o[0], vy[0] - o[0], o[0]], [ux[1] - o[1], vy[1] - o[1], o[1]]])
    A = cv2.blur(A, (2, 2)) if D * k > 1.4 else A
    A = cv2.warpAffine(A, M, (size, size), flags=cv2.INTER_AREA | cv2.WARP_INVERSE_MAP, borderMode=cv2.BORDER_CONSTANT)
    # one thick contour around everything holds the face together when it is a centimetre wide
    al = A[..., 3] / 255
    d = cv2.distanceTransform((al < .5).astype(np.uint8), cv2.DIST_L2, 5)
    out = np.maximum(al, np.clip(rim / k - d + .5, 0, 1))
    rgb = (A[..., :3] + np.array([13, 11, 12]) * (out - al)[..., None]) / np.maximum(out, 1e-3)[..., None]
    rgb = np.where(out[..., None] > 1 / 255, rgb, (13, 11, 12))
    return np.dstack([rgb, out * 255]).clip(0, 255).astype(np.uint8)


def tip(im):
    """The end of the fuse: the rightmost painted pixel."""
    a = im[..., 3] > 128
    xs = np.nonzero(a.any(0))[0]
    x = xs.max()
    ys = np.nonzero(a[:, x - 6])[0]
    return x - 6, ys.mean()


def square(n, seed=1):
    im, _, _ = drawn(back, (0, 0, 100, 100), 1, n / 100, seed=seed)
    return im[:n, :n]


def splash():
    """The very page the game opens with (Hud.BuildLoading), so that the start has no seam: the logo on ink, 1100 of 2400 wide."""
    d = os.path.join(OUT, '..', 'Resources', 'Comic')
    s = next(q for a in json.load(open(os.path.join(d, 'atlas.json')))['atlases'] for q in a['sprites'] if q['n'] == 'logo')
    t = Image.open(os.path.join(d, 'title.png'))
    top = t.height - s['y'] - s['h']
    logo = t.crop((s['x'], top, s['x'] + s['w'], top + s['h'])).resize((1100, 436), Image.LANCZOS)
    im = Image.new('RGBA', (2400, 1080), (13, 11, 12, 255))
    im.alpha_composite(logo, (650, 540 - 60 - 218))
    im.convert('RGB').save(os.path.join(OUT, 'splash.png'), optimize=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    splash()
    N = 432
    b = square(N * 2)
    f = head(N * 2, 108 / 72 * 107, **LOOK)
    lay = lambda q, n: Image.fromarray(q).resize((n, n), Image.LANCZOS)
    bb, ff = lay(b, N), lay(f, N)
    bb.convert('RGB').save(os.path.join(OUT, 'back.png'), optimize=True)
    ff.save(os.path.join(OUT, 'fore.png'), optimize=True)
    # for tinted icons only the shape counts: ink = seen, light parts = holes
    A = np.array(lay(f, N)).astype(np.float32)
    lum = A[..., :3].mean(2) / 255
    m = A[..., 3] / 255 * np.clip((.62 - lum) / .16, 0, 1)
    Image.fromarray(np.dstack([np.full((N, N, 3), 255, np.uint8), (m * 255).astype(np.uint8)]), 'RGBA').save(os.path.join(OUT, 'mono.png'), optimize=True)
    # the square: what the layers show, closer
    F = 1024
    s = Image.fromarray(square(F)).convert('RGBA')
    s.alpha_composite(Image.fromarray(head(F, 114, **LOOK)))
    s.convert('RGB').save(os.path.join(OUT, 'full.png'), optimize=True)
    if len(sys.argv) > 1:
        preview(sys.argv[1])


def preview(d):
    """How launchers show it: circle, rounded square, squircle; big and as small as a list row."""
    b, f = Image.open(os.path.join(OUT, 'back.png')).convert('RGBA'), Image.open(os.path.join(OUT, 'fore.png'))
    m = Image.open(os.path.join(OUT, 'mono.png'))
    full = Image.open(os.path.join(OUT, 'full.png')).convert('RGBA')
    c = b.copy(); c.alpha_composite(f)
    c = c.crop((72, 72, 360, 360))          # 72 of 108 dp
    t = Image.new('RGBA', (432, 432), (190, 205, 230, 255)); q = Image.new('RGBA', (432, 432), (40, 60, 110, 255)); q.putalpha(m.split()[3]); t.alpha_composite(q)
    t = t.crop((72, 72, 360, 360))
    W = Image.new('RGBA', (1500, 760), (52, 60, 74, 255))
    from PIL import ImageDraw
    def masked(im, n, r):
        im = im.resize((n * 3, n * 3), Image.LANCZOS)
        k = Image.new('L', im.size, 0)
        ImageDraw.Draw(k).rounded_rectangle((0, 0, n * 3 - 1, n * 3 - 1), r * 3, fill=255)
        im = im.copy(); im.putalpha(k)
        return im.resize((n, n), Image.LANCZOS)
    x = 20
    for im, n, r in ((c, 288, 144), (c, 288, 70), (full, 400, 90), (t, 288, 144)):
        W.alpha_composite(masked(im, n, r), (x, 20)); x += n + 30
    x = 20
    for n in (144, 96, 72, 48, 36):
        for im, r in ((c, n / 2), (c, n * .25), (full, n * .22), (t, n / 2)):
            W.alpha_composite(masked(im, n, int(r)), (x, 480)); x += n + 14
    W.convert('RGB').save(os.path.join(d, 'icon_preview.png'))


if __name__ == '__main__':
    main()
