"""The cloud over the great bomb: a mushroom with the face of a skull. The jaw is a picture of its own, so that it can laugh.
World pixels, the blast at the origin."""
import random
from eng import *

RED, ORANGE, YELLOW, WHITE = '#d2342a', '#f0972e', '#fbe08a', '#fffbe8'


def _top(sd):
    """The bubbles that make the upper part: (x, y, radius)."""
    r = random.Random(sd)
    b = [(0, 78, 172), (-86, 66, 138), (86, 66, 138), (0, 10, 150)]
    for i in range(15):                                         # the cauliflower along the rim
        t = math.radians(-14 + 208 * i / 14)
        q = r.uniform(44, 66) * (1.16 if i % 3 == 1 else .92)
        b.append((214 * math.cos(t) + r.uniform(-8, 8), 86 + 176 * math.sin(t) + r.uniform(-8, 8), q))
    for s in (1, -1):                                           # temples and cheekbones
        b += [(s * 176, -4, 52), (s * 158, -62, 47), (s * 120, -92, 40)]
    for i in range(5):                                          # the upper jaw
        b.append(((i - 2) * 40 + r.uniform(-4, 4), -112, 40))
    return b


def _jaw(sd):
    r = random.Random(sd + 9)
    b = [(s * 122, -140, 34) for s in (1, -1)] + [(s * 112, -186, 40) for s in (1, -1)] + [(s * 72, -222, 44) for s in (1, -1)] + [(0, -236, 50), (0, -200, 62)]
    for i in range(5):                                          # rags of smoke under the chin
        b.append(((i - 2) * 38 + r.uniform(-8, 8), -258 - (2 - abs(i - 2)) * 15 + r.uniform(-6, 6), r.uniform(20, 32)))
    return b


def _discs(b, k=1.0, dx=0, dy=0, shrink=0):
    return [EL(x * k + dx, y * k + dy, max(4, q - shrink), max(4, q - shrink) * .97) for x, y, q in b]


def _pen(cv, b, sd, col=INK, w=5.0, share=.62, a=.95):
    """The pen goes round some of the bubbles inside the outline."""
    r = random.Random(sd)
    for x, y, q in b[4:]:
        if r.random() > share:
            continue
        t0, n = r.uniform(-.2, 2.2), r.uniform(.9, 1.7)
        R = q * .86
        cv.flat(LN(w * r.uniform(.7, 1.1), *[(x + R * math.cos(t0 + n * i / 9), y + R * math.sin(t0 + n * i / 9)) for i in range(10)]), col, a, clip=True)


def _socket(cv, s, hot):
    """An angry eye: the brow comes down to the nose."""
    p = [(s * 30, -8), (s * 44, 34), (s * 92, 62), (s * 140, 66), (s * 158, 26), (s * 146, -22), (s * 104, -42), (s * 56, -38)]
    cv.flat(SM(*[(x * 1.09 - s * 8, y * 1.12 - 1) for x, y in p]), INK)
    cv.flat(SM(*p), '#3a0d0c' if hot else '#200c0c')
    e = (s * 92, 6)
    if hot:
        cv.flat(SM(*[(e[0] + (x - e[0]) * .72, e[1] - 9 + (y - e[1]) * .60) for x, y in p]), RED)
    for q, c in (((29, 24), RED if not hot else ORANGE), ((19, 16), ORANGE if not hot else YELLOW), ((9, 8), YELLOW if not hot else WHITE)):
        cv.flat(EL(e[0] - s * 8, e[1] - 6, *q), c)


def _teeth(cv, y, h, n, w, up, hot):
    """A row of teeth between ink gaps; up: which way they stick out."""
    for i in range(n):
        x = (i - (n - 1) / 2) * w
        q = .82 if i in (0, n - 1) else 1
        t = h * q
        a, b = x - w * .43, x + w * .43
        cv.part(P((a, y), (b, y), (b - w * .07, y + up * t * .86), (x, y + up * t), (a + w * .07, y + up * t * .86)), WHITE if hot else '#e9d6ad', 6, tex=.4, ow=2.6, bias=.16)


def top(cv, hot=True, sd=5):
    b = _top(sd)
    if hot:
        cv.part(_discs(b), RED, 1, ow=6.5, emit=True)
        cv.flat(_discs(b, .97, -7, 10, 15), ORANGE, clip=True)
        cv.flat(_discs(b[:4] + b[7:16], .93, -17, 26, 34), YELLOW, clip=True)
        cv.flat(_discs(b[:3], .80, -26, 52, 58), WHITE, clip=True)
    else:
        cv.part(_discs(b), RED, 1, ow=6.5, emit=True)            # the fire inside shows along the lower edge
        cv.flat(_discs(b, 1, 0, 5, 7), ORANGE, clip=True)
        cv.part(_discs(b, 1, 0, 13, 9), '#7c5d4c', 60, tex=.9, ow=2.5, bias=-.07, bump=1.25, clip=True)
    _pen(cv, b, sd + 3)
    for s in (1, -1):
        _socket(cv, s, hot)
        cv.flat(LN(8, (s * 26, 40), (s * 60, 74), (s * 118, 96), (s * 170, 92)), INK, clip=True)       # brows
    cv.flat(SM((0, -34), (-12, -52), (-31, -78), (-22, -92), (0, -80), (22, -92), (31, -78), (12, -52)), INK)
    cv.flat(P((-104, -122), (104, -122), (98, -170), (-98, -170)), INK)
    _teeth(cv, -121, 44, 6, 32, -1, hot)


def jaw(cv, hot=True, sd=5):
    b = _jaw(sd)
    if hot:
        cv.part(_discs(b), RED, 1, ow=6.5, emit=True)
        cv.flat(_discs(b, .97, -6, 0, 15), ORANGE, clip=True)
        cv.flat(_discs(b[:8], .94, -12, -6, 30), YELLOW, clip=True)
    else:
        cv.part(_discs(b), RED, 1, ow=6.5, emit=True)
        cv.flat(_discs(b, 1, 0, 5, 6), ORANGE, clip=True)
        cv.part(_discs(b, 1, 0, 12, 8), '#6a4e41', 46, tex=.9, ow=2.5, bias=-.10, bump=1.2, clip=True)
    _pen(cv, b, sd + 7)
    cv.flat(SM((-92, -146), (92, -146), (84, -192), (0, -204), (-84, -192)), INK)
    _teeth(cv, -194, 40, 5, 31, 1, hot)


ALL = dict(nuke_top0=lambda cv: top(cv, True), nuke_top1=lambda cv: top(cv, False), nuke_jaw0=lambda cv: jaw(cv, True), nuke_jaw1=lambda cv: jaw(cv, False))
