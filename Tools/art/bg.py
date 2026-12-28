"""Backdrop: ruined city silhouettes (tileable), airship, front-line silhouettes. World units, not sample units."""
import random
import cv2
import numpy as np
from eng import *


class Flat:
    """Hard-edged two-tone painter that wraps around horizontally. px = pixels per unit."""
    def __init__(s, W, Hh, px, ss=3):
        s.W, s.H, s.px, s.ss = W, Hh, px, ss
        s.k = px * ss
        s.w, s.h = int(W * s.k), int(Hh * s.k)
        s.al = np.zeros((s.h, s.w), np.uint8)       # silhouette
        s.win = np.zeros((s.h, s.w), np.uint8)      # lit openings

    def _wrap(s, buf, pts, val):
        p = np.array(pts, float)
        q = np.stack([p[:, 0] * s.k, (s.H - p[:, 1]) * s.k], 1)
        for dx in (-s.w, 0, s.w):
            r = q + [dx, 0]
            if r[:, 0].max() < 0 or r[:, 0].min() > s.w:
                continue
            cv2.fillPoly(buf, [np.round(r * 16).astype(np.int32)], val, cv2.LINE_AA, 4)

    def solid(s, *pts): s._wrap(s.al, pts, 255)
    def cut(s, *pts): s._wrap(s.al, pts, 0)
    def window(s, *pts): s._wrap(s.win, pts, 255)

    def line(s, w, *pts):
        for a, b in zip(pts[:-1], pts[1:]):
            d = np.array(b, float) - a
            L = np.hypot(*d) + 1e-6
            n = np.array([-d[1], d[0]]) / L * w / 2
            s.solid(np.array(a) + n, np.array(b) + n, np.array(b) - n, np.array(a) - n)

    def out(s, base, lit, litk):
        """RGBA: silhouette in white-based base colour, openings blended towards lit."""
        size = (int(round(s.W * s.px)), int(round(s.H * s.px)))
        a = cv2.resize(s.al, size, interpolation=cv2.INTER_AREA).astype(np.float32) / 255
        w = cv2.resize(cv2.min(s.win, s.al), size, interpolation=cv2.INTER_AREA).astype(np.float32)[..., None] / 255 * litk
        rgb = H(base) * (1 - w) + H(lit) * w
        return (np.clip(np.dstack([rgb, a]), 0, 1) * 255 + .5).astype(np.uint8)


def city(W, Hh, px, seed, base, hs, step, chimneys, win):
    """A bombed-out skyline: broken gables, chimneys, window holes."""
    f = Flat(W, Hh, px)
    r = random.Random(seed)
    f.solid((0, -5), (W, -5), (W, base - 26), (0, base - 26))
    x = 0
    while x < W - step[0] * .5:
        w = min(r.uniform(*step), W - x + 12)
        h = r.uniform(*hs)
        n = 7
        kind = r.random()
        top = [(x, base - 60), (x, base + h * r.uniform(.8, 1))]
        if kind < .3:       # a gable with a hole knocked in it
            top += [(x + w * .42, base + h * 1.25), (x + w * .5, base + h * .96), (x + w * .6, base + h * 1.16), (x + w, base + h * .82)]
        else:               # a wall torn down in steps
            y = h
            for i in range(1, n):
                y = max(h * .35, min(h * 1.1, y + r.uniform(-.24, .2) * h))
                top.append((x + w * i / n, base + y))
                if r.random() < .6:
                    y2 = max(h * .35, min(h * 1.1, y + r.uniform(-.3, .12) * h))
                    top.append((x + w * i / n + 1, base + y2))
                    y = y2
            top.append((x + w, base + y * r.uniform(.6, .95)))
        top.append((x + w, base - 60))
        f.solid(*top)
        if r.random() < chimneys:
            cx, cw, ch = x + w * r.uniform(.25, .7), r.uniform(10, 18), h * r.uniform(1.5, 2.1)
            f.solid((cx - cw * .62, base), (cx - cw * .42, base + ch), (cx - cw * .1, base + ch - 6), (cx + cw * .42, base + ch + 3), (cx + cw * .62, base))
        cols, rows = int(w // win[0]), int(h * .72 // win[1])
        for i in range(cols):
            for j in range(rows):
                if r.random() < .5:
                    a, b = x + win[0] * (i + .3), base - 34 + j * win[1]
                    f.window((a, b), (a + win[0] * .46, b), (a + win[0] * .46, b + win[1] * .5), (a, b + win[1] * .5))
        x += w * r.uniform(.86, 1.34)
    return f


def front(W, Hh, px, seed, base):
    """The nearest layer: churned ground, stakes, wire, stumps, a wrecked gun."""
    f = Flat(W, Hh, px)
    r = random.Random(seed)
    pts = [(0, base)]
    n = 90
    ph = [r.uniform(0, 6.28) for _ in range(5)]
    for i in range(n + 1):
        t = i / n * 6.2832
        y = base + 13 * math.sin(2 * t + ph[0]) + 8 * math.sin(5 * t + ph[1]) + 4 * math.sin(11 * t + ph[2]) + 2 * math.sin(23 * t + ph[3])
        pts.append((W * i / n, y))
    top = np.array(pts[1:])
    gy = lambda x: float(np.interp(x % W, top[:, 0], top[:, 1]))
    f.solid((0, -5), *pts[1:], (W, -5))
    x = 30.
    while x < W - 60:
        k = r.random()
        if k < .42:          # wire on crossed stakes
            m = r.randint(3, 6)
            for i in range(m):
                a = x + i * 46
                y = gy(a)
                for s in (1, -1):
                    f.line(3.4, (a - 9 * s, y - 6), (a + 9 * s, y + 34))
                if i < m - 1:
                    for u in (28, 15):
                        y2 = gy(a + 46)
                        f.line(1.5, *[(a + 46 * t, (y + u) * (1 - t) + (y2 + u) * t - 18 * t * (1 - t)) for t in np.linspace(0, 1, 7)])
            x += m * 46 + r.uniform(30, 90)
        elif k < .8:         # shattered trunks
            for i in range(r.randint(1, 3)):
                a = x + r.uniform(0, 50) + i * 40
                y = gy(a)
                hh = r.uniform(60, 150)
                L = r.uniform(-12, 12)
                f.solid((a - 7, y - 8), (a - 4 + L, y + hh * .9), (a + L, y + hh), (a + 2 + L, y + hh * .86), (a + 5 + L, y + hh * .95), (a + 8, y - 8))
                for b in range(r.randint(1, 3)):
                    q = r.uniform(.4, .85)
                    s = r.choice((-1, 1))
                    e = (a + L * q + s * r.uniform(20, 44), y + hh * q + r.uniform(14, 40))
                    f.line(4, (a + L * q, y + hh * q), e)
                    f.line(2.2, ((a + L * q + e[0]) / 2, (y + hh * q + e[1]) / 2), (e[0] - s * 4, e[1] + 16))
            x += r.uniform(120, 220)
        else:                # a field gun knocked over
            y = gy(x + 40)
            t = np.linspace(0, 6.283, 20)
            f.solid(*[(x + 40 + 19 * math.cos(q), y + 14 + 19 * math.sin(q)) for q in t])
            f.cut(*[(x + 40 + 13 * math.cos(q), y + 14 + 13 * math.sin(q)) for q in t])
            f.line(3, (x + 22, y + 14), (x + 58, y + 14)); f.line(3, (x + 40, y - 4), (x + 40, y + 32))
            f.line(8, (x + 34, y + 24), (x + 104, y + 58)); f.line(6, (x + 40, y + 16), (x - 14, y - 2))
            f.solid((x + 44, y + 12), (x + 62, y + 8), (x + 56, y + 52), (x + 44, y + 48))
            x += r.uniform(170, 260)
    return f


def moon(W, Hh, px, seed, base):
    """The horizon of the moon: rims of craters, boulders, a lander and a flag somebody left behind."""
    f = Flat(W, Hh, px)
    r = random.Random(seed)
    ph = [r.uniform(0, 6.28) for _ in range(4)]
    level = lambda x: max(0, 1 - max(0, abs(x - 610) - 70) / 60, 1 - max(0, abs(x - 2030) - 150) / 60)    # room for what stands there
    rims = [(r.uniform(0, W), r.uniform(70, 190), r.uniform(26, 74)) for _ in range(13)]
    def y(x):
        t = x / W * 6.2832
        h = base + 20 * math.sin(2 * t + ph[0]) + 9 * math.sin(5 * t + ph[1]) + 2 * math.sin(17 * t + ph[2])
        for c, w, q in rims:        # two humps with a hollow between them
            d = (x - c + W / 2) % W - W / 2
            for e in (-w, w):
                h = max(h, base - 14 + q * math.exp(-((d - e) / (w * .36)) ** 2) * (1.15 if e < 0 else .85) * (1 - level(x)))
        return h
    f.solid((0, -5), *[(W * i / 400, y(W * i / 400)) for i in range(401)], (W, -5))
    for _ in range(38):             # boulders
        a, q = r.uniform(0, W), r.uniform(4, 15)
        if level(a) > .2:
            continue
        f.solid(*[(a + q * r.uniform(.8, 1.15) * math.cos(b * .7854), y(a) + q * .5 + q * .8 * r.uniform(.8, 1.15) * math.sin(b * .7854)) for b in range(8)])
    a = 610; b = y(a)               # the lander
    for s in (-1, 1):
        f.line(4, (a + 15 * s, b + 40), (a + 44 * s, b + 2)); f.line(3, (a + 34 * s, b), (a + 54 * s, b)); f.line(2.4, (a + 20 * s, b + 24), (a + 36 * s, b + 12))
    f.solid((a - 28, b + 26), (a + 28, b + 26), (a + 32, b + 40), (a + 28, b + 50), (a - 28, b + 50), (a - 32, b + 40))
    f.solid((a - 20, b + 50), (a + 20, b + 50), (a + 25, b + 66), (a + 14, b + 84), (a - 14, b + 84), (a - 25, b + 66))
    f.solid((a - 9, b + 26), (a + 9, b + 26), (a + 14, b + 14), (a - 14, b + 14)); f.line(2, (a + 8, b + 84), (a + 16, b + 106)); f.solid((a + 8, b + 104), (a + 26, b + 114), (a + 22, b + 100))
    f.window((a - 13, b + 62), (a - 3, b + 60), (a - 4, b + 73), (a - 12, b + 73)); f.window((a + 4, b + 60), (a + 14, b + 62), (a + 12, b + 73), (a + 4, b + 73))
    a = 1930; b = y(a)              # the flag and a rover
    f.line(3, (a, b - 6), (a + 4, b + 74)); f.solid((a + 4, b + 74), (a + 48, b + 70), (a + 44, b + 60), (a + 49, b + 46), (a + 3, b + 48))
    a = 2080; b = y(a)
    for q in (0, 34, 68):
        f.solid(*[(a + q + 12 * math.cos(t), b + 11 + 12 * math.sin(t)) for t in np.linspace(0, 6.28, 16)])
    f.line(5, (a - 6, b + 22), (a + 78, b + 24)); f.line(4, (a + 8, b + 22), (a + 2, b + 48)); f.line(4, (a + 22, b + 23), (a + 40, b + 40))
    f.line(2, (a + 66, b + 24), (a + 68, b + 62)); f.solid(*[(a + 60 + 17 * math.cos(t), b + 68 + 17 * math.sin(t)) for t in np.linspace(2.5, 5.3, 12)])
    return f


def fair(W, Hh, px, seed, base):
    """The fair behind the fight: tents, a helter-skelter, a merry-go-round, a far wheel, strings of bulbs."""
    f = Flat(W, Hh, px)
    r = random.Random(seed)
    ph = [r.uniform(0, 6.28) for _ in range(4)]
    y = lambda x: base + 8 * math.sin(3 * x / W * 6.2832 + ph[0]) + 3 * math.sin(11 * x / W * 6.2832 + ph[1])
    f.solid((0, -5), *[(W * i / 200, y(W * i / 200)) for i in range(201)], (W, -5))
    bulb = lambda a, b, q=2.4: (f.solid(*[(a + q * 1.5 * math.cos(t), b + q * 1.5 * math.sin(t)) for t in np.linspace(0, 6.28, 10)]), f.window(*[(a + q * math.cos(t), b + q * math.sin(t)) for t in np.linspace(0, 6.28, 10)]))
    def pennant(a, b, h=26):
        f.line(2.4, (a, b), (a, b + h)); f.solid((a, b + h), (a + 20, b + h - 6), (a, b + h - 13))
    def tent(a, w, h):
        b = y(a + w / 2) - 6
        wall = h * .42
        f.solid((a + 6, b), (a, b + wall), (a + w * .24, b + h * .62), (a + w * .5, b + h), (a + w * .76, b + h * .62), (a + w, b + wall), (a + w - 6, b))
        n = 9
        for i in range(n):          # scallops along the eaves
            c = a + w * (i + .5) / n
            f.solid(*[(c + w / n * .52 * math.cos(t), b + wall + 2 + 7 * math.sin(t)) for t in np.linspace(math.pi, 6.283, 9)])
        f.window((a + w * .43, b + 8), (a + w * .57, b + 8), (a + w * .53, b + wall * .8), (a + w * .47, b + wall * .8))
        pennant(a + w * .5, b + h - 3)
        for i in range(8):
            q = (i + .5) / 8
            bulb(a + w * q, b + wall + (h - wall) * (1 - abs(2 * q - 1)) ** 1.35 + 3, 1.9)
        return (a, b + wall), (a + w, b + wall)
    def garland(p, q, sag=22):
        n = max(3, int((q[0] - p[0]) / 16))
        c = [(p[0] + (q[0] - p[0]) * i / n, p[1] + (q[1] - p[1]) * i / n - sag * 4 * (i / n) * (1 - i / n)) for i in range(n + 1)]
        f.line(1.3, *c)
        for a in c[1:-1]:
            bulb(a[0], a[1] - 3, 2.1)
    ends = []
    for a, w, h in ((40, 190, 128), (330, 130, 92), (760, 230, 160), (1290, 150, 104), (1700, 200, 140), (2230, 150, 100)):
        ends.append(tent(a, w, h))
    for (_, p), (q, _) in zip(ends[:-1], ends[1:]):
        m = ((p[0] + q[0]) / 2, y((p[0] + q[0]) / 2) + 96)
        f.line(4, (m[0], m[1] - 104), m); pennant(m[0], m[1] - 2, 18)
        garland(p, m); garland(m, q)
    # A wheel far away.
    a = 1560; b = y(a) + 112; R = 86
    f.line(5, (a, b), (a - 48, b - 118)); f.line(5, (a, b), (a + 48, b - 118))
    for i in range(12):
        t, u = i * math.pi / 6, (i + 1) * math.pi / 6
        f.line(3.4, (a + R * math.cos(t), b + R * math.sin(t)), (a + R * math.cos(u), b + R * math.sin(u))); f.line(1.8, (a, b), (a + R * math.cos(t), b + R * math.sin(t)))
        bulb(a + R * math.cos(t), b + R * math.sin(t), 2.6)
        f.solid((a + R * math.cos(t) - 7, b + R * math.sin(t) - 15), (a + R * math.cos(t) + 7, b + R * math.sin(t) - 15), (a + R * math.cos(t) + 8, b + R * math.sin(t) - 5), (a + R * math.cos(t) - 8, b + R * math.sin(t) - 5))
    # The slide tower.
    a = 1130; b = y(a) - 6
    f.solid((a - 26, b), (a - 15, b + 150), (a + 15, b + 150), (a + 26, b)); f.solid((a - 24, b + 148), (a, b + 190), (a + 24, b + 148)); pennant(a, b + 186)
    for i in range(4):
        c = b + 22 + i * 34; w = 34 - i * 3
        f.line(6, (a - w, c + 12), (a + w, c - 4)); f.window((a - 5, c + 14), (a + 5, c + 12), (a + 5, c + 22), (a - 5, c + 24))
    # A merry-go-round.
    a = 2060; b = y(a) - 4
    f.solid((a - 74, b), (a + 74, b), (a + 74, b + 9), (a - 74, b + 9)); f.solid((a - 82, b + 66), (a, b + 108), (a + 82, b + 66), (a + 78, b + 56), (a - 78, b + 56)); f.line(7, (a, b), (a, b + 80)); pennant(a, b + 104)
    for i in range(5):
        c = a - 60 + i * 30; q = b + 24 + 9 * (i % 2)
        f.line(1.8, (c, b), (c, b + 62)); f.solid((c - 11, q), (c - 8, q + 10), (c + 6, q + 9), (c + 11, q + 19), (c + 15, q + 13), (c + 9, q + 4), (c + 8, q - 9), (c + 5, q - 9), (c + 4, q), (c - 6, q), (c - 8, q - 9), (c - 11, q - 9))
    for i in range(9):
        bulb(a - 76 + i * 19, b + 60, 2.1)
    return f


def puffs(f, r, base, amp, rad, step, k=(1, 2, 4)):
    """A bank of cloud: bubbles strung along a wavy line, solid below."""
    ph = [r.uniform(0, 6.28) for _ in k]
    y = lambda x: base + amp * sum(math.sin(q * x / f.W * 6.2832 + p) / (i + 1) for i, (q, p) in enumerate(zip(k, ph)))
    f.solid((0, -5), *[(f.W * i / 160, y(f.W * i / 160)) for i in range(161)], (f.W, -5))
    x = 0
    while x < f.W:
        q = r.uniform(*rad)
        f.solid(*[(x + q * 1.12 * math.cos(t), y(x) + q * .25 + q * math.sin(t)) for t in np.linspace(0, 6.283, 28)])
        if r.random() < .3:             # a bubble on the bubble
            z = q * r.uniform(.5, .75)
            a = x + r.uniform(-.5, .5) * q
            f.solid(*[(a + z * math.cos(t), y(x) + q * .95 + z * math.sin(t)) for t in np.linspace(0, 6.283, 22)])
        x += q * r.uniform(*step)


def sky(W, Hh, px, seed):
    """High above the city: the tops of skyscrapers and of their cranes stick out of a sea of clouds. Returns the picture and its lit windows."""
    f = Flat(W, Hh, px)
    r = random.Random(seed)
    def panes(x0, y0, x1, y1, cw=9, ch=13, some=.6):
        n, m = int((x1 - x0 - 6) / cw), int((y1 - y0 - 6) / ch)
        ox = x0 + (x1 - x0 - n * cw) / 2
        for i in range(n):
            for j in range(m):
                if r.random() < some:
                    a, b = ox + i * cw + 2, y1 - 8 - (j + 1) * ch
                    f.window((a, b), (a + cw - 4, b), (a + cw - 4, b + ch - 6), (a, b + ch - 6))
    def block(x, w, h, some=.6):
        f.solid((x, 0), (x + w, 0), (x + w, h), (x, h)); panes(x, 100, x + w, h, some=some)
    def crane(x, y, h, arm, back, s):
        f.line(6, (x, y), (x, y + h)); f.line(2, (x - 6, y), (x - 6, y + h)); f.line(2, (x + 6, y), (x + 6, y + h))
        f.line(5, (x - s * back, y + h), (x + s * arm, y + h)); f.line(2, (x + s * 4, y + h + 9), (x + s * arm * .96, y + h + 5))
        for i in range(int(arm // 12)):
            f.line(1.6, (x + s * i * 12, y + h), (x + s * (i * 12 + 6), y + h + 8)); f.line(1.6, (x + s * (i * 12 + 6), y + h + 8), (x + s * (i * 12 + 12), y + h))
        f.line(3, (x, y + h), (x, y + h + 30)); f.line(1.6, (x, y + h + 29), (x + s * arm * .7, y + h + 6)); f.line(1.6, (x, y + h + 29), (x - s * back * .9, y + h + 2))
        f.solid((x - s * back - 9, y + h - 15), (x - s * back + 9, y + h - 15), (x - s * back + 9, y + h + 2), (x - s * back - 9, y + h + 2))
        a = x + s * arm * r.uniform(.5, .85)
        f.line(1.6, (a, y + h), (a, y + h - r.uniform(26, 50)))
    def mast(x, y, h):
        f.line(4, (x, y), (x, y + h * .55)); f.line(2, (x, y + h * .5), (x, y + h))
        for q in (.3, .5):
            f.line(1.8, (x - 8, y + h * q), (x + 8, y + h * q))
    # a stepped tower with a spire
    block(130, 118, 236); block(146, 86, 276); block(160, 58, 306); f.solid((166, 304), (212, 304), (192, 340), (186, 340)); mast(189, 334, 76)
    # a shell still being built, with its crane
    block(520, 104, 214, .2)
    for i in range(5):
        f.line(4, (522 + i * 25, 210), (522 + i * 25, 272 - 14 * (i % 2)))
    for q in (232, 254):
        f.line(4, (520, q), (624, q))
    crane(604, 212, 128, 150, 52, -1)
    # a slab with a tank on its roof
    block(880, 150, 198); f.line(3, (906, 196), (906, 222)); f.line(3, (938, 196), (938, 222)); f.solid((900, 220), (944, 220), (944, 248), (922, 262), (900, 248)); mast(1000, 196, 96); block(960, 28, 214, 0)
    # twins with a bridge between them
    block(1300, 62, 300); block(1412, 62, 284); f.line(9, (1360, 236), (1414, 236)); f.solid((1300, 298), (1362, 298), (1331, 330)); f.solid((1412, 282), (1474, 282), (1443, 314)); mast(1331, 326, 50)
    # a tower with its corner shot away
    f.solid((1770, 0), (1888, 0), (1888, 196), (1874, 204), (1868, 226), (1850, 222), (1842, 250), (1822, 246), (1816, 268), (1770, 268)); panes(1770, 100, 1866, 232, some=.5); mast(1788, 266, 44)
    f.cut((1800, 178), (1812, 190), (1826, 184), (1836, 170), (1826, 158), (1808, 160))
    # a needle, and another crane
    block(2190, 76, 252); f.solid((2196, 250), (2260, 250), (2240, 288), (2216, 288)); mast(2228, 286, 110)
    block(2350, 120, 178, .4); crane(2392, 176, 112, 128, 44, 1)
    far = Flat(W, Hh, px); puffs(far, r, 126, 17, (15, 34), (1.0, 1.5))
    near = Flat(W, Hh, px); puffs(near, r, 66, 13, (22, 44), (1.0, 1.4))
    def rim(m, d):
        """Light from the upper left: what sticks out when the shape is moved down and to the right."""
        a, b = int(d * f.k * .55), int(d * f.k)
        q = np.roll(m, a, 1)
        q = np.vstack([np.zeros((b, m.shape[1]), np.uint8), q[:-b]])
        return cv2.subtract(m, q)
    size = (int(round(W * px)), int(round(Hh * px)))
    g = lambda m: (cv2.resize(m, size, interpolation=cv2.INTER_AREA).astype(np.float32) / 255)[..., None]
    rgb, al = np.zeros(size[::-1] + (3,), np.float32), np.zeros(size[::-1] + (1,), np.float32)
    def lay(m, col):
        nonlocal rgb, al
        a = g(m); rgb = rgb * (1 - a) + H(col) * a; al = al * (1 - a) + a
    win = cv2.min(f.win, f.al)
    lay(f.al, '#4a464d'); lay(win, '#716c75')
    lay(far.al, '#bcbcbc'); lay(rim(far.al, 7), '#e4e4e4')
    lay(near.al, '#d8d8d8'); lay(rim(near.al, 9), '#ffffff')
    pic = np.dstack([np.where(al > 1 / 512, rgb / np.maximum(al, 1e-4), H('#4a464d')), al])
    keep = cv2.subtract(cv2.subtract(win, far.al), near.al)
    return (np.clip(pic, 0, 1) * 255 + .5).astype(np.uint8), (g(keep)[..., 0] * 255 + .5).astype(np.uint8)


def airship(px):
    """Sharp-nosed patrol airship heading left; pivot in the middle."""
    f = Flat(230, 90, px)
    cx, cy = 116, 50
    f.solid(*[(cx + a, cy + b) for a, b in smooth([(-100, 0), (-66, 19), (0, 26), (70, 18), (104, 0), (70, -18), (0, -26), (-66, -19)])])
    f.solid((cx + 78, cy), (cx + 110, cy + 27), (cx + 98, cy)); f.solid((cx + 78, cy), (cx + 110, cy - 27), (cx + 98, cy))
    f.solid((cx - 28, cy - 24), (cx - 22, cy - 38), (cx + 26, cy - 38), (cx + 34, cy - 23))
    for i in range(5):
        f.window((cx - 17 + i * 9, cy - 34), (cx - 12 + i * 9, cy - 34), (cx - 12 + i * 9, cy - 29), (cx - 17 + i * 9, cy - 29))
    return f
