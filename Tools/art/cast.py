"""The cast: six moles drawn as cut-out parts for the skeleton that the game animates
(Assets/Scripts/Core/MoleRig.cs). Everything is drawn where it sits on a standing mole that looks to
the right: x = 0 is the middle of the body, y = 0 the ground, 100 units = the height of a mole.
Every part has a pivot (its joint); the joints of each mole are exported with the sprites.
"""
import math
import random
import cv2
import numpy as np
from eng import *

GOLD = '#f2b632'
RED = ('#d2342a', '#2b74c4')
BONEC = '#ecdcb6'
CLAW = '#f3e8cd'
EYE = '#fff3c4'
MOUTH = '#4a1412'
TONGUE = '#b8473d'
DARKFUR = '#241a14'


def inside(poly, x, y, m=2.0):
    return cv2.pointPolygonTest(poly.astype(np.float32).reshape(-1, 1, 2), (float(x), float(y)), True) > m


def strokes(cv, shape, seed, n, light, box, L=(2.6, 5.6), d=(-1, -.45), dark=DARKFUR, w=.62, part=.45):
    """Short fur strokes that stay inside the shape."""
    r = random.Random(seed)
    poly = shape[1]
    done = 0
    for _ in range(n * 6):
        if done >= n:
            break
        x, y = r.uniform(box[0], box[2]), r.uniform(box[1], box[3])
        q = r.uniform(*L)
        x2, y2 = x + d[0] * q, y + d[1] * q
        if inside(poly, x, y) and inside(poly, x2, y2):
            cv.flat(LN(w, (x, y), (x2, y2)), light if r.random() < part else dark, .55)
            done += 1


def spikes(cx, cy, a0, a1, r0, r1, n, seed, jag=.25):
    """A fan of tufts between two angles (degrees): a list of points from a0 to a1."""
    r = random.Random(seed)
    p = []
    for i in range(n):
        a = math.radians(a0 + (a1 - a0) * (i + .5) / n)
        b = math.radians(a0 + (a1 - a0) * i / n)
        p.append((cx + r0 * math.cos(b), cy + r0 * math.sin(b)))
        q = r1 * r.uniform(1 - jag, 1 + jag)
        a += r.uniform(-.06, .06)
        p.append((cx + q * math.cos(a), cy + q * math.sin(a)))
    b = math.radians(a1)
    p.append((cx + r0 * math.cos(b), cy + r0 * math.sin(b)))
    return p


def eye(cv, kind, cx, cy, rx, ry, fur, white=EYE, slant=0.0, veins=0):
    """An eyeball without its pupil, or a closed eye."""
    o = 1.9
    if kind in ('open', 'wide', 'half'):
        k = 1.17 if kind == 'wide' else 1.0
        rx, ry = rx * k, ry * k
        cv.flat(EL(cx, cy, rx + o, ry + o), INK)
        cv.flat(EL(cx, cy, rx, ry), white)
        r = random.Random(4)
        for i in range(veins):
            a = r.uniform(0, 6.28)
            cv.flat(LN(.55, (cx + rx * .95 * math.cos(a), cy + ry * .95 * math.sin(a)), (cx + rx * .62 * math.cos(a + .2), cy + ry * .62 * math.sin(a + .2)),
                       (cx + rx * .5 * math.cos(a - .1), cy + ry * .5 * math.sin(a - .1))), '#c0392b', .9)
        if kind == 'half':
            t = np.linspace(math.pi, 0, 14)
            s = math.tan(math.radians(slant))
            lid = [(cx + (rx + .7) * math.cos(a), cy + (ry + .7) * math.sin(a)) for a in t]
            lid = [(x, y) for x, y in lid if y > cy + .12 * ry + (x - cx) * s - 3]
            e0, e1 = (cx - rx - .7, cy + .12 * ry - (rx + .7) * s), (cx + rx + .7, cy + .12 * ry + (rx + .7) * s)
            cv.flat(P(e0, *lid, e1), fur)
            cv.flat(LN(2.1, e0, e1), INK)
    elif kind == 'shut':
        cv.flat(LN(2.5, (cx - rx, cy + .5), (cx - rx * .4, cy - ry * .42), (cx + rx * .4, cy - ry * .42), (cx + rx, cy + .5)), INK)
    elif kind == 'joy':
        cv.flat(LN(2.6, (cx - rx, cy - ry * .35), (cx - rx * .35, cy + ry * .5), (cx + rx * .35, cy + ry * .5), (cx + rx, cy - ry * .35)), INK)
    elif kind == 'pain':
        cv.flat(LN(2.6, (cx - rx, cy + ry * .75), (cx + rx * .8, cy), (cx - rx, cy - ry * .75)), INK)


def soot(cv, x, y, a, b, seed=1):
    """A dry-brush smudge: a ragged core and flecks round it."""
    r = random.Random(seed + int(x * 7 + y))
    cv.flat(SM(*[(x + a * .62 * r.uniform(.6, 1.2) * math.cos(t), y + b * .62 * r.uniform(.6, 1.2) * math.sin(t)) for t in np.linspace(0, 6.28, 10)[:-1]]), '#1a1413', .9, clip=True)
    for i in range(16):
        t, q = r.uniform(0, 6.28), r.uniform(.7, 1.25)
        cv.flat(EL(x + a * q * math.cos(t), y + b * q * math.sin(t), r.uniform(.4, 1.1), r.uniform(.4, .9)), '#1a1413', .85, clip=True)


def pupil(cv, cx, cy, rx, ry):
    cv.flat(EL(cx, cy, rx, ry), INK)
    cv.flat(EL(cx + rx * .32, cy + ry * .4, rx * .34, ry * .3), '#fffbe8')


def nose(cv, cx, cy, rx, ry, rot_=-12, col='#3a2226'):
    cv.part(EL(cx, cy, rx, ry, rot_), col, 2.6, tex=.2, bump=1.4, bias=.12)
    cv.flat(EL(cx - .2, cy + ry * .45, rx * .34, ry * .24), '#e3cfc8', .9)


def tooth(cv, x, y, w, h, col=CLAW, lean=0.0, ow=.8, sharp=.35):
    """A tooth hanging from (x, y); negative h points up."""
    cv.part(P((x, y), (x + w, y), (x + w * (1 - sharp / 2) + lean, y - h), (x + w * sharp / 2 + lean, y - h)), col, 1.2, ow=ow, tex=.4, bias=.1)


def claws(cv, cx, cy, r, ang, n=4, spread=24, L=2.05, w=2.0, col=CLAW, skip=()):
    for j in range(n):
        if j in skip:
            continue
        an = math.radians(ang + (j - (n - 1) / 2) * spread)
        a0 = (cx + math.cos(an) * r * .55, cy + math.sin(an) * r * .55)
        a1 = (cx + math.cos(an) * r * L, cy + math.sin(an) * r * L)
        nx, ny = -math.sin(an) * w, math.cos(an) * w
        cv.part(P((a0[0] + nx, a0[1] + ny), a1, (a0[0] - nx, a0[1] - ny)), col, 1.4, ow=.9, tex=.6, bias=.1)


def tube(w, L, a=0.0, sag=0.0):
    """A sleeve along +x from the shoulder (0, 0) to the wrist (L, 0): width w at the start, w + a at the end."""
    p = []
    n = 9
    for i in range(n):
        t = i / (n - 1)
        p.append((L * t, (w + a * t) / 2 + sag * math.sin(math.pi * t)))
    for i in range(n):
        t = 1 - i / (n - 1)
        p.append((L * t, -(w + a * t) / 2 - sag * math.sin(math.pi * t)))
    cap = [(math.cos(q) * w / 2, math.sin(q) * w / 2) for q in np.linspace(-math.pi / 2, -math.pi * 1.5, 9)[1:-1]]
    return P(*p, *cap)


def ring(x, w, h=2.4, lean=0.6):
    return P((x - h + lean, w / 2 + .5), (x + h + lean, w / 2 + .5), (x + h - lean, -w / 2 - .5), (x - h - lean, -w / 2 - .5))


# ------------------------------------------------------------------------------------------------
# Нюх: small, wild, toothy; a smouldering dynamite roll-up between his teeth, eyes looking apart
# ------------------------------------------------------------------------------------------------

class Nyuh:
    team, size = 0, .9
    fur, furl, skin = '#93674a', '#cfa279', '#d9a78c'
    rig = dict(neck=(-3, 48), shN=(-9, 48), shF=(8, 47), hipN=(-6, 18), hipF=(7, 18), footN=-8, footF=9, arm=(17, 18), leg=(9.5, 9.5), armW=9.5, legW=11,
               eye=(12, 71), eyeR=(8.6, 8.6), eye2=(25.5, 77.5), eye2R=(6.6, 6.8), pupil=2.6, brow=(12, 81), jaw=(13, 53), hat=(-3, 78), mouth=(30, 53), item=(26, 52.6, -13), band=(-19, 76), pack=(-15, 42), hang=(6, 40))

    HEAD = SM((-18, 55), (-21, 66), (-17, 78), (-7, 86.5), (4, 86.5), (13, 82), (22, 75), (32, 70.5), (42, 68.5), (47.5, 65), (47, 59.5), (40, 56.8), (30, 56.8), (21, 57), (13, 51), (3, 46), (-9, 47))

    def head(s, cv):
        # matted mane down the neck
        m = spikes(-4, 68, 88, 232, 17, 33, 9, 5, .22)
        cv.part(P(*m, (0, 50), (6, 70)), s.fur, 6, tex=1.1, bias=-.02)
        # the torn ear
        cv.part(P((-13, 80), (-18, 95), (-12.5, 92), (-10.5, 98), (-7, 91.5), (-2, 97), (0, 84)), s.fur, 3, tex=.8)
        cv.flat(P((-10.5, 84), (-13.5, 91), (-9.5, 89.5), (-7, 90.5), (-4, 85)), '#a8604c')
        # snaggle teeth behind the lip, then the two big crooked ones
        for x, h, l in ((22.5, 5, .4), (27.2, 6.5, -.6)):
            tooth(cv, x, 58.5, 3.4, h, '#efdfae', l, sharp=1.2)
        tooth(cv, 40.6, 61, 6.4, 14.5, '#f3e6bd', 1.6, sharp=.2, ow=1)
        tooth(cv, 34.6, 60, 5.8, 11.5, '#e9d8a2', -1.4, sharp=.3, ow=1)
        cv.part(s.HEAD, s.fur, 8, tex=.9, bias=.03)
        cv.part(SM((13, 57), (22, 62), (36, 63), (46, 61.5), (41, 57), (30, 56.5), (20, 56)), s.furl, 4, ink=False, tex=.7, clip=True)
        strokes(cv, s.HEAD, 3, 120, s.furl, (-20, 47, 40, 86))
        # bald patch with stitches
        cv.flat(SM((-13, 62), (-9, 68), (-3, 66), (-5, 59), (-10, 57.5)), s.skin, .95)
        for i in range(4):
            cv.flat(LN(.9, (-11.6 + i * 2.2, 59.4 + i * 1.4), (-10 + i * 2.2, 62.6 + i * 1.4)), INK)
        cv.flat(LN(.9, (-12, 60), (-4.4, 66)), INK)
        nose(cv, 47, 64.4, 4.9, 4.3)
        for i in range(3):
            cv.flat(LN(.6, (37 - i * 2, 61 + i), (31 - i * 3, 68 + i * 2)), INK, .7)
            cv.flat(LN(.6, (38 - i * 2, 59.6 + i * .6), (29 - i * 3, 54.5 - i * 1.8)), INK, .7)

    def jaw(s, cv):
        cv.flat(P((10, 54), (39, 55), (37, 63), (13, 64)), MOUTH)
        cv.flat(SM((17, 53), (25, 56.4), (33, 55), (34, 52), (24, 51)), TONGUE)
        for x, h in ((17, 5), (21.6, 7), (26.4, 5.6), (31, 7.4), (35, 5)):
            tooth(cv, x, 52.4, 3.6, -h, '#efdfae', .5, sharp=1.5)
        cv.part(SM((9, 55), (17, 53.6), (27, 53), (36, 52.6), (38.5, 49.6), (33, 46), (22, 43.6), (10, 44)), s.furl, 3.4, tex=.8, bias=.08)

    def hat(s, cv):
        """A red rag tied round the forehead, knot at the back."""
        cv.part(SM((-20.5, 72), (-20.5, 78.4), (-8, 85), (6, 87), (16.5, 82), (13.5, 77.5), (5, 81), (-7, 78.5)), RED[0], 3, tex=.7, bias=.12)
        cv.flat(LN(.9, (-15, 77.5), (-2, 82.6)), INK, .7)
        cv.flat(LN(.9, (0, 84.4), (9, 83)), INK, .7)
        cv.part(SM((-24, 72), (-26, 77), (-21, 80.6), (-17, 76), (-19, 71)), RED[0], 2.4, bias=.1)

    def torso(s, cv):
        T = SM((-15, 12), (-19, 27), (-21, 42), (-15, 53), (-2, 56), (9, 52), (13, 40), (12, 26), (14, 12), (4, 9), (-6, 11))
        cv.part(T, s.fur, 8, tex=.9)
        strokes(cv, T, 8, 50, s.furl, (-18, 12, 14, 54), d=(-.3, -1))
        # an open ragged vest: back panel and front panel with torn hems
        cv.part(P((-20, 52), (-23, 30), (-21, 14), (-17, 19), (-13, 12), (-9, 18), (-4, 13), (-3, 30), (-5, 55), (-12, 56)), '#7c7a45', 7, tex=1, bias=.05)
        cv.part(P((5, 55), (12, 51), (17, 36), (17, 16), (13.5, 20), (10, 14), (8, 20), (9, 36), (4, 50)), '#7c7a45', 4, tex=1)
        cv.part(P((-17, 33), (-10, 34), (-10, 26), (-17, 25)), '#a58a55', 2, ow=1)
        for q in ((-17, 33), (-10, 34), (-10, 26), (-17, 25)):
            cv.flat(LN(.8, (q[0] - 1.6, q[1] - 1), (q[0] + 1.6, q[1] + 1)), BONEC)
        # rope belt
        cv.part(LN(3.4, (-19, 19), (0, 17), (15, 19)), '#c2a06a', 1.6, ow=1)
        for i in range(8):
            cv.flat(LN(.8, (-17 + i * 4, 17.4), (-15.6 + i * 4, 20)), INK, .8)
        cv.part(LN(2.6, (8, 18), (6, 9)), '#c2a06a', 1.2, ow=.9)

    def collar(s, cv):
        """A bandolier of dynamite sticks across the chest and a necklace of teeth."""
        cv.part(LN(6, (-17, 51), (-4, 40), (13, 28)), '#5b3d28', 2.4, ow=1.3)
        for i in range(5):
            x, y = -12.5 + i * 5.4, 48 - i * 4.4
            with cv.push(move(x, y) @ rot(-10)):
                cv.part(P((-2.4, -6.4), (2.4, -6.4), (2.4, 5.4), (-2.4, 5.4)), RED[0], 2, ow=1.1, tex=.6, bias=.14)
                cv.flat(P((-2.2, -1.6), (2.2, -1.6), (2.2, .6), (-2.2, .6)), BONEC, .95)
                cv.flat(LN(1, (0, 5.4), (.6, 8.4), (2, 9)), INK)

    def pack(s, cv):
        """A sack on a string with a wick sticking out."""
        cv.part(SM((-14, 26), (-30, 24), (-37, 34), (-33, 45), (-24, 49), (-13, 46)), '#8d7550', 6, tex=1.2)
        cv.part(LN(2.4, (-28, 48), (-22, 50), (-16, 47)), '#c2a06a', 1, ow=.9)
        cv.part(P((-32, 33), (-25, 35), (-24, 28), (-31, 27)), '#b89b68', 1.6, ow=1)
        for q in ((-32, 33), (-25, 35), (-24, 28), (-31, 27)):
            cv.flat(LN(.8, (q[0] - 1.4, q[1] + 1), (q[0] + 1.4, q[1] - 1)), INK)
        cv.flat(LN(1.6, (-26, 49), (-30, 56), (-26, 60), (-31, 64)), INK)

    def arm(s, cv):
        cv.part(tube(9, 32, 1, .6), s.fur, 4, tex=1, bias=.05, bump=.8)
        r = random.Random(5)
        for i in range(26):
            x, y = r.uniform(1, 30), r.uniform(-2.6, 3)
            cv.flat(LN(.6, (x, y), (x + r.uniform(2, 4), y - .8)), s.furl if i % 2 else DARKFUR, .6)
        cv.part(ring(22, 10, 3.2), '#e6dac0', 2, ow=.9, tex=.9)
        cv.flat(LN(.7, (20, 4), (23.6, -4)), INK, .6)
        return 'band', 10

    def leg(s, cv):
        cv.part(tube(12, 16, -1), '#6c5a3e', 4, tex=1)
        cv.part(P((13, 6.6), (17, 5), (18.6, 6), (18, 2), (20, .6), (17.6, -2), (18.6, -5.6), (13, -6)), '#6c5a3e', 2, tex=1)
        cv.part(P((3, 4), (9, 4), (9, -2), (3, -2)), '#a58a55', 1.4, ow=.9)

    def boot(s, cv):
        """A bare clawed foot."""
        claws(cv, 7, 4, 4.2, -14, 3, 24, 2.7, 1.9)
        cv.part(SM((-7, 0), (-8, 6), (-3, 11), (4, 9), (11, 5.6), (13, 1.6), (9, 0)), s.skin, 3.4, tex=.9, bias=.05)
        cv.part(P((-7.5, 6), (3.5, 8.6), (4.4, 11.5), (-6.5, 12)), '#e6dac0', 1.6, ow=.9, tex=.9)

    def hand(s, cv, kind):
        hands(cv, kind, s.skin, 6.4, 4)
        cv.part(P((-7.4, 4.4), (-4, 5.4), (-4, -5.4), (-7.4, -4.4)), '#e6dac0', 1.6, ow=.9, tex=.9)

    def brow(s, cv):
        cv.part(P((1, 80), (5, 85), (8, 82.4), (12, 86), (15, 82.4), (20, 84), (23, 79), (16, 80), (8, 79.4)), '#3b2718', 1.6, ow=.9)

    def item(s, cv):
        """The roll-up is a real stick of dynamite with a smouldering fuse."""
        cv.part(P((0, -4.2), (31, -4.4), (31, 4.4), (0, 4.2)), RED[0], 3, tex=.7, bias=.16, ow=1.6)
        cv.flat(P((21, -4.1), (26.4, -4.1), (26.4, 4.1), (21, 4.1)), BONEC)
        cv.flat(LN(1, (22.4, 2), (25, 2)), INK)
        cv.flat(LN(1, (22.4, -.4), (25, -.4)), INK)
        cv.part(EL(31, 0, 2, 4.3), '#8d1f18', 1, ow=1.1)
        cv.flat(LN(2.6, (32, 0), (36, 2), (37.4, 6)), INK)
        cv.flat(LN(1.2, (32, 0), (36, 2), (37.4, 6)), '#d9c69a')


# ------------------------------------------------------------------------------------------------
# Копуша: gangster in a leather jacket, gold chain, gold teeth, cold squint
# ------------------------------------------------------------------------------------------------

class Kopusha:
    team, size = 0, 1.0
    fur, furl, skin = '#85715f', '#c4ad8d', '#d9b9a0'
    rig = dict(neck=(-3, 50), shN=(-12, 53), shF=(11, 52), hipN=(-8, 19), hipF=(9, 19), footN=-10, footF=11, arm=(17, 18), leg=(10, 9), armW=14, legW=14,
               eye=(14.6, 73.4), eyeR=(6.8, 5.6), pupil=2.4, brow=(15, 80), jaw=(12, 54), hat=(-3, 80), mouth=(37, 54), teeth=(18, 60, 41, 59), pack=(-14, 40), hang=(9, 51))

    HEAD = SM((-20, 56), (-21, 70), (-14, 84), (0, 89), (13, 83.4), (24, 75), (36, 69.6), (45, 67), (46.4, 62), (40, 61), (31, 62.4), (22, 63.4), (17, 61), (13, 52), (2, 45), (-10, 46))

    def head(s, cv):
        # the grin: a full row of gold, lip curled above it
        cv.flat(P((16, 62), (22, 66), (42, 64), (42, 55), (30, 52.4), (18, 53.6)), INK)
        for i in range(5):
            x = 18.4 + i * 4.7
            tooth(cv, x, 64.4 - (i == 4) * 1.2, 4.5, 9.4 - abs(i - 2) * .5, GOLD, 0, sharp=.1, ow=.7)
            cv.flat(LN(1, (x + 1.3, 61), (x + 1.3, 57.4)), '#fff2b0', .95)
        cv.part(s.HEAD, s.fur, 9, tex=.9, bias=.02)
        cv.part(SM((18, 63.6), (28, 67), (40, 66.6), (45.6, 64), (40, 61.4), (31, 62.8), (22, 63.8)), s.furl, 3.5, ink=False, tex=.7, clip=True)
        strokes(cv, s.HEAD, 7, 110, s.furl, (-20, 46, 42, 86))
        cv.flat(LN(1.9, (22, 63.2), (17.4, 62.4), (13.6, 65.4)), INK)          # the smirk runs up the cheek
        cv.flat(LN(1.2, (12, 60), (11, 65), (12.6, 68.4)), INK, .85)
        nose(cv, 45.4, 65.8, 4.8, 4.3)
        for i in range(3):
            cv.flat(LN(.6, (35 - i * 2, 63.5 + i), (30 - i * 3, 70 + i * 2)), INK, .7)
        # knife scar through the brow and the cheek
        cv.flat(LN(2.2, (12, 86), (15.6, 77), (20, 64)), '#d99a86')
        for q in ((13.6, 82), (18.4, 69)):
            cv.flat(LN(1, (q[0] - 3, q[1] - 1), (q[0] + 3, q[1] + 1)), '#d99a86')
        cv.part(SM((-13, 74), (-15, 82), (-9, 86), (-4, 81), (-6, 75)), s.fur, 2.4, tex=.7, ow=1.2)
        cv.flat(SM((-11.4, 76), (-12, 81), (-8.4, 82.6), (-6.6, 79), (-8, 76)), '#a8604c')
        cv.flat(EL(-8.4, 74.6, 1.8, 1.8), GOLD)

    def jaw(s, cv):
        cv.flat(P((9, 55), (39, 56), (37, 65), (12, 66)), MOUTH)
        cv.flat(SM((16, 54), (25, 57.6), (33, 56), (33, 52.6), (22, 51.6)), TONGUE)
        for i in range(5):
            tooth(cv, 18.8 + i * 4.3, 50.6, 4.1, -6, GOLD, 0, sharp=.12, ow=.7)
        cv.part(SM((8, 56), (15, 52), (27, 51.8), (37.4, 52.6), (40.5, 49.6), (35, 45.6), (23, 42.4), (9, 43.6)), s.furl, 3.6, tex=.8, bias=.06)
        r = random.Random(3)
        for i in range(26):
            x = r.uniform(13, 35)
            y = r.uniform(46.5, 51)
            cv.flat(LN(.6, (x, y), (x - .8, y - 1.6)), INK, .75)

    def hat(s, cv):
        """A flat cap with a red band, pulled over one eye."""
        cv.part(SM((-22, 77), (-26, 85), (-21, 94), (-7, 99.5), (9, 97), (20, 89), (22, 83), (10, 84), (-6, 80)), '#7a6d62', 7, tex=1.1, bias=.04)
        for q in (((-20, 90), (-6, 86), (8, 90)), ((-12, 97), (-8, 88), (-9, 81)), ((6, 97), (5, 89), (8, 84))):
            cv.flat(LN(1, *q), INK, .75)
        for i in range(5):
            cv.flat(LN(.7, (-22 + i * 8, 84 + i * 1.5), (-19 + i * 8, 90 + i)), BONEC, .35, clip=True)
        cv.part(LN(4.4, (-21.5, 78), (-7, 81.4), (9, 84.6), (18, 83.6)), RED[0], 1.8, ow=1, bias=.16)
        cv.part(SM((8, 87), (19, 89), (30, 84), (35, 79), (27, 80), (18, 83), (9, 83.4)), '#5f544c', 2.6, tex=.9)
        cv.part(EL(-6, 99, 2.6, 1.8), '#5f544c', 1.2, ow=1)

    def torso(s, cv):
        T = SM((-21, 13), (-25, 30), (-24, 46), (-16, 58), (0, 61), (14, 57), (21, 45), (22, 28), (22, 13), (12, 9), (0, 11), (-12, 9))
        cv.part(T, '#5b5358', 10, tex=.7, bias=.02)
        # red shirt in the open front
        cv.part(P((1, 61), (14, 57), (18.5, 42), (17.5, 14), (8, 13), (5, 34)), RED[0], 6, tex=.7, bias=.08)
        cv.flat(LN(.9, (13, 48), (12, 15)), INK, .8)
        for y in (43, 34, 25):
            cv.flat(EL(13.6, y, 1.1, 1.1), BONEC)
        # lapels and the front edge
        cv.part(P((-2, 61), (3, 60), (10, 44), (5, 38), (6, 12), (0, 11), (-2, 40)), '#6e6469', 3.5, tex=.7, bias=.08)
        cv.part(P((14, 58), (20, 50), (24, 44), (23, 13), (18, 13), (19, 40), (15.4, 47)), '#6e6469', 3, tex=.7)
        cv.flat(LN(1.6, (4.6, 37), (4.6, 13)), '#d9d2c4')                  # zip teeth
        for i in range(7):
            cv.flat(LN(1, (3.6, 15 + i * 3.4), (5.8, 15 + i * 3.4)), INK, .9)
        cv.flat(LN(2, (-17, 32), (-7, 27)), '#d9d2c4')
        cv.flat(LN(.8, (-17, 32), (-7, 27)), INK)
        cv.flat(LN(1.4, (-21, 44), (-19, 36), (-20, 26)), '#a79fa2', .9)   # leather shine
        cv.flat(LN(1.2, (-15, 53), (-9, 56)), '#a79fa2', .9)
        cv.part(P((-24.5, 13), (-24, 19), (5.6, 18), (5.6, 12)), '#4a4347', 2.4, tex=.7)
        cv.part(P((-13, 11.6), (-8, 11.4), (-8, 19), (-13, 19.4)), '#c9c1b0', 1.4, ow=.9)

    def collar(s, cv):
        """The popped collar, in front of the chin."""
        cv.part(SM((-24, 48), (-27.5, 62), (-20, 68), (-12, 60), (-1, 55), (3, 47), (-8, 45)), '#6e6469', 4, tex=.7, bias=.05)
        cv.flat(LN(1.3, (-24, 60), (-20.4, 64), (-15, 58.6)), '#b9b0b3', .9)
        cv.part(SM((9, 47), (13, 55), (19, 58.4), (22, 51), (18, 45)), '#6e6469', 2.8, tex=.7)

    def hang(s, cv):
        """The gold chain with a spade on it."""
        p = [(-5 + 25 * t, 52 - 19 * math.sin(math.pi * t) ** .8 + 2 * t) for t in np.linspace(0, 1, 12)]
        cv.flat(LN(6.8, *p), INK)
        for i in range(len(p) - 1):
            (a, b), (c, d) = p[i], p[i + 1]
            cv.part(EL((a + c) / 2, (b + d) / 2, 2.8, 2.0, math.degrees(math.atan2(d - b, c - a))), GOLD, 1.3, ow=.7, tex=.3, bias=.18)
        with cv.push(move(4.4, 2)):
            cv.part(SM((-1, 26), (4, 33), (9, 26), (7.4, 20.4), (4, 17.6), (.6, 20.4)), GOLD, 2, ow=1.3, tex=.3, bias=.16)
            cv.flat(LN(1.1, (1.6, 28), (1.2, 23)), '#fff6c8')
            cv.flat(P((4, 28.6), (5.6, 25.6), (5, 22), (3, 22), (2.4, 25.6)), INK)

    def arm(s, cv):
        cv.part(tube(14, 32, -1.5, .5), '#625a5f', 6, tex=.7, bias=.05, bump=.85)
        cv.flat(LN(1.3, (3, 3.8), (9, 4)), '#b9b0b3', .9)
        cv.flat(LN(1.3, (21, 3.4), (27, 3)), '#b9b0b3', .9)
        for x in (15.6, 18.2):
            cv.flat(LN(1, (x, 5), (x + 1, 1), (x - .4, -3)), INK, .7)
        cv.part(ring(30, 13, 2.4), '#4a4347', 1.8, ow=.9)
        return 'band', 14.5

    def leg(s, cv):
        cv.part(tube(14, 18, 0), '#4c4a56', 5, tex=.8, bias=.06)
        for y in (2.4, -.8):
            cv.flat(LN(1.5, (-4, y), (19, y)), BONEC)

    def boot(s, cv):
        cv.part(SM((-9, 1), (-10, 9), (-3, 12.6), (5, 10), (14, 6), (20, 2.6), (19, 0), (4, 0)), '#6b4331', 3.4, tex=.6, bias=.06)
        cv.flat(LN(1.3, (-5, 9.4), (1, 10)), '#d9b190', .9)
        cv.part(P((-10, -.2), (-10, 2), (19, 2), (20, .2), (18, -.2)), BONEC, .8, ow=.8)

    def hand(s, cv, kind):
        hands(cv, kind, s.skin, 7, 4)
        if kind != 'open':
            cv.part(P((1.4, 5.4), (4.2, 4.6), (3.6, .4), (1, 1.2)), GOLD, .9, ow=.8, bias=.16)

    def brow(s, cv):
        cv.part(SM((5, 80.6), (11, 85), (19, 82), (26, 75.4), (19, 77.6), (11, 79.4)), '#3d3128', 2, ow=1)


# ------------------------------------------------------------------------------------------------
# Бур: rugby bouncer, neck wider than the head, broken nose, torn ears
# ------------------------------------------------------------------------------------------------

class Bur:
    team, size = 0, 1.0
    fur, furl, skin = '#8f6a4e', '#c79c76', '#d8a78e'
    rig = dict(neck=(3, 50), shN=(-22, 56), shF=(18, 54), hipN=(-11, 19), hipF=(12, 19), footN=-13, footF=14, arm=(19, 19), leg=(10, 9), armW=18, legW=16,
               eye=(18, 69.5), eyeR=(5.4, 4.6), pupil=2.1, brow=(18, 75.5), jaw=(15, 53), hat=(1, 76), mouth=(39, 53), pack=(-18, 40), hang=(-10, 24))

    HEAD = SM((-22, 50), (-20, 64), (-13, 80), (2, 87), (15, 82), (25, 73), (33, 70.6), (38, 72), (46, 67), (48, 60), (41, 57), (31, 57.6), (22, 58), (16, 50), (4, 43), (-12, 42))

    def head(s, cv):
        cv.part(s.HEAD, s.fur, 10, tex=.9, bias=.02)
        cv.part(SM((17, 58), (26, 63), (38, 64), (47, 61), (41, 57.4), (30, 57.6), (22, 58)), s.furl, 4, ink=False, tex=.7, clip=True)
        strokes(cv, s.HEAD, 9, 110, s.furl, (-22, 44, 42, 84))
        # neck folds
        for q in (((-20, 56), (-10, 53), (-2, 55)), ((-19, 50), (-8, 47.4), (2, 49))):
            cv.flat(LN(1.4, *q), INK, .8)
        # the nose has been broken twice: a bent bridge under a plaster
        nose(cv, 46.6, 64, 5.2, 4.6, -4)
        with cv.push(move(33.5, 69) @ rot(-24)):
            cv.part(P((-6, -3), (6, -3), (6, 3), (-6, 3)), '#e9d6b4', 1.6, ow=1.1, tex=.6)
            cv.flat(P((-2, -2.4), (2, -2.4), (2, 2.4), (-2, 2.4)), '#cbb084')
            for x in (-4.4, 4.4):
                cv.flat(EL(x, 1, .5, .5), INK, .8)
                cv.flat(EL(x, -1, .5, .5), INK, .8)
        # a shiner round the eye
        cv.flat(SM((9.6, 69), (13, 64), (20, 62.4), (26, 66), (25.6, 70), (18, 74), (11, 73)), '#4d2f46', .8, blur=.6, clip=True)

    def jaw(s, cv):
        """A heavy underbite: the lower fangs stand outside the lip."""
        cv.flat(P((12, 54), (43, 55), (41, 64), (15, 66)), MOUTH)
        cv.flat(P((20, 52), (40, 53), (40, 57.4), (20, 57)), RED[0])       # mouthguard
        cv.flat(LN(1, (21, 54.6), (39.4, 55)), INK, .8)
        cv.part(SM((9, 56), (17, 53), (29, 52.6), (41, 54.6), (45, 51.4), (42, 45), (28, 41), (10, 41.6)), s.furl, 4, tex=.8, bias=.08)
        for x, h in ((24.6, 9), (35.6, 10)):
            tooth(cv, x, 52.4, 4.6, -h, CLAW, .4, sharp=1.1, ow=1)
        for q in (((30, 48), (35, 46.6)), ((19, 47), (24, 45.6))):
            cv.flat(LN(1, *q), INK, .7)
        r = random.Random(8)
        for i in range(30):
            x, y = r.uniform(13, 39), r.uniform(44, 50)
            cv.flat(LN(.6, (x, y), (x - .6, y - 1.6)), INK, .7)

    def hat(s, cv):
        """A scrum cap: padded leather with holes, a chin strap and a cauliflower ear pushed through."""
        C = SM((-20, 62), (-22, 76), (-15, 89), (1, 95), (15, 90), (22, 81), (21, 76), (12, 78), (4, 74), (2, 64), (-8, 58))
        cv.part(C, '#ecdcb6', 6, tex=.7, bias=.12)
        cv.part(SM((-14, 87), (-7, 92.6), (2, 95), (12, 91.6), (11, 86.6), (0, 88.4), (-9, 84)), RED[0], 3, tex=.6, ow=1.2, bias=.12)
        cv.part(SM((-21, 74), (-18, 83), (-13, 80), (-14, 70), (-19, 64)), RED[0], 3, tex=.6, ow=1.2, bias=.1)
        for q in (((-14, 80), (-5, 83), (8, 83), (19, 78)), ((-6, 83), (-7, 70)), ((6, 84), (5, 74))):
            cv.flat(LN(1.1, *q), INK, .85)
        for x, y in ((-10, 76.6), (0, 79), (12, 81.6), (-1, 72)):
            cv.flat(EL(x, y, 1.4, 1.4), INK, .95)
        cv.part(SM((-12, 62), (-14.4, 71), (-9, 76), (-2, 73), (-2.6, 66), (-7, 61)), s.skin, 3, tex=.8, ow=1.5)
        cv.flat(LN(1.6, (-10.6, 65), (-10, 71), (-5.6, 72), (-6.4, 66.6)), '#8a4a3c')
        cv.part(P((-6, 77.6), (-3.6, 75), (-1, 77), (-2.8, 72)), INK, .5, ow=.4)
        cv.part(LN(3.4, (1, 66), (8, 55), (18, 46.4), (26, 43)), '#e4d3ac', 1.4, ow=1.1)

    def torso(s, cv):
        T = SM((-23, 13), (-32, 28), (-40, 46), (-37, 59), (-24, 67), (-8, 70), (8, 66), (22, 62), (32, 51), (30, 34), (25, 13), (12, 9), (0, 11), (-12, 9))
        cv.part(T, RED[0], 11, tex=.7, bias=.05)
        for i, y in enumerate((17, 31, 45)):          # bone hoops
            cv.part(SM((-42, y + 1), (-18, y - 2), (4, y - 2.6), (34, y + .6), (34, y + 6.6), (4, y + 4), (-18, y + 4.6), (-42, y + 7.6)), '#ead9b2', 6, ink=False, tex=.7, clip=True)
        for y in (22.6, 16.6, 36.6, 30, 50.6, 44):
            cv.flat(LN(.9, (-30, y + 1), (0, y - 1.6), (25, y)), INK, .5, clip=True)
        cv.flat(LN(1.2, (-22, 13), (-17, 24)), INK, .7, clip=True)
        cv.flat(LN(1.2, (16, 13), (12, 26)), INK, .7, clip=True)
        cv.flat(LN(1.2, (8, 58), (12, 50)), INK, .7, clip=True)
        # shorts
        cv.part(SM((-23, 20), (-25, 10), (-14, 8), (-1, 11), (12, 8), (25, 10), (24, 20), (0, 17)), '#3d3a40', 4, tex=.7, bias=.05)
        cv.part(LN(2.2, (2, 18), (4, 9)), '#ead9b2', .9, ow=.8)

    def collar(s, cv):
        cv.part(SM((-27, 58), (-24, 64), (-10, 57), (6, 51), (20, 55), (25, 50), (14, 44), (-6, 48), (-18, 53)), '#ead9b2', 3, tex=.7, bias=.05)

    def arm(s, cv):
        cv.part(tube(16, 36, -1, 1), s.fur, 6, tex=1, bias=.04, bump=.85)
        strokes(cv, tube(16, 36, -1, 1), 5, 24, s.furl, (14, -6, 34, 6), d=(1, -.2))
        cv.part(P((-4, 9.6), (13, 9.8), (15, 0), (13.4, -9.8), (-4, -9.6), (-8.6, 0)), RED[0], 6, tex=.6, bias=.08, bump=.85)
        cv.part(P((10, 10.4), (15.4, 10.2), (17, 0), (15.6, -10.4), (10.4, -10.4), (12, 0)), '#ead9b2', 2, ow=1.1, tex=.6)
        cv.part(ring(32.5, 16, 4), '#e9e0cc', 2.4, ow=1, tex=.9)
        for x in (30.4, 33, 35.6):
            cv.flat(LN(.8, (x + .6, 7), (x - .6, -7)), INK, .6)
        return None

    def leg(s, cv):
        cv.part(tube(15, 18, -1), s.fur, 5, tex=.9, bias=.05)
        cv.part(P((6, 8), (18, 7.6), (18, -7.6), (6, -8)), RED[0], 3.4, tex=.6, ow=1.1, bias=.08)
        cv.flat(P((6.6, 7.4), (9.6, 7.4), (9.6, -7.4), (6.6, -7.4)), '#ead9b2')

    def boot(s, cv):
        for x in (-7, 0, 8, 14):
            cv.part(P((x - 2, 2), (x + 2, 2), (x + 1.3, -1.6), (x - 1.3, -1.6)), '#c9c1b0', .8, ow=.9)
        cv.part(SM((-10, 1.6), (-11, 9), (-4, 13.6), (6, 11.6), (14, 8.6), (18.6, 4.6), (17, 1.4), (3, 1)), '#34302f', 3.6, tex=.7, bias=.1)
        cv.flat(LN(1.6, (0, 11), (6, 8.6)), BONEC)
        cv.flat(LN(1.6, (-3, 9.6), (3, 6.8)), BONEC)
        cv.flat(LN(1.4, (8, 8.8), (4, 2.4)), BONEC, .9)

    def hand(s, cv, kind):
        hands(cv, kind, s.skin, 8.2, 4, w=2.3)
        cv.part(P((-9.6, 6.4), (-4.6, 7), (-4.6, -7), (-9.6, -6.4)), '#e9e0cc', 2, ow=1, tex=.9)
        cv.flat(LN(.8, (-7.6, 6), (-6.4, -6)), INK, .6)

    def brow(s, cv):
        cv.part(SM((8, 74.6), (12, 80), (20, 79), (27.4, 73), (24, 71.2), (18, 74), (12, 74)), '#4a3325', 2.4, ow=1)


# ------------------------------------------------------------------------------------------------
# Лопух: a demolition man after one blast too many: singed, no eyebrows, fingers missing
# ------------------------------------------------------------------------------------------------

class Lopuh:
    team, size = 1, .9
    fur, furl, skin = '#6f625c', '#a7968a', '#d8ad97'
    rig = dict(neck=(-2, 49), shN=(-10, 51), shF=(9, 50), hipN=(-7, 18), hipF=(8, 18), footN=-9, footF=10, arm=(16, 17), leg=(9.5, 9), armW=13, legW=13,
               eye=(12, 70), eyeR=(7.4, 7.8), eye2=(24.6, 75.6), eye2R=(5.4, 6), pupil=2.0, jaw=(12, 53), hat=(-4, 78), mouth=(34, 54), pack=(-15, 40), hang=(-12, 72))

    HEAD = SM((-19, 55), (-22, 68), (-17, 81), (-4, 88), (8, 85.5), (17, 78), (26, 70.5), (35, 67), (41, 64), (41.6, 58.6), (35, 56), (27, 56), (19, 57), (12, 51), (2, 46), (-9, 46))

    def head(s, cv):
        # singed tufts blown straight back
        m = spikes(-6, 70, 78, 212, 18, 30, 10, 11, .2)
        cv.part(P(*m, (-2, 56), (6, 74)), '#3d3532', 5, tex=1.1)
        cv.part(SM((-15, 74), (-20, 84), (-14, 91), (-6, 86), (-6, 76)), s.fur, 3, tex=.8)
        cv.flat(SM((-13, 77), (-16, 84), (-12.6, 87.4), (-8.6, 83), (-8.6, 78)), '#a8604c')
        for x, h in ((22.6, 4.6), (28, 5), (33.6, 5.4)):
            tooth(cv, x, 58, 3.8, h, '#e9ddb8', .2, sharp=.5)
        cv.part(s.HEAD, s.fur, 8, tex=1.1, bias=.03)
        cv.part(SM((16, 57), (24, 62), (35, 63), (41, 61), (35, 56.4), (26, 56.4)), s.furl, 4, ink=False, tex=.9, clip=True)
        strokes(cv, s.HEAD, 13, 90, s.furl, (-21, 47, 36, 86))
        # soot on the muzzle and the cheek, pale rings where the goggles were
        soot(cv, 29, 61, 8, 4.6, 1)
        cv.flat(EL(12, 70, 12, 12.4), '#c9b6a4', .95, clip=True)
        cv.flat(EL(12, 70, 9.6, 10), s.fur, .6, clip=True)
        for q in ((-12, 60, 4, 3), (-2, 54, 5, 2.6), (3, 60, 2.6, 2)):
            soot(cv, *q, 7)
        nose(cv, 41, 63.4, 4.7, 4.3, col='#2a1c1e')
        for i in range(3):               # curled, burnt whiskers
            cv.flat(LN(.7, (33 - i * 2, 61 + i), (29 - i * 2, 66 + i * 2), (31 - i * 2.4, 69 + i * 2)), INK, .8)
        # sticking plaster on the crown
        with cv.push(move(-9, 66) @ rot(34)):
            cv.part(P((-6, -2.4), (6, -2.4), (6, 2.4), (-6, 2.4)), '#e9d6b4', 1.2, ow=.9)
        with cv.push(move(-9, 66) @ rot(-40)):
            cv.part(P((-6, -2.4), (6, -2.4), (6, 2.4), (-6, 2.4)), '#e9d6b4', 1.2, ow=.9)

    def jaw(s, cv):
        cv.flat(P((9, 54), (36, 55), (34, 63), (12, 64)), MOUTH)
        cv.flat(SM((15, 53), (23, 56.6), (30, 55), (31, 52), (21, 51)), TONGUE)
        for x in (18.4, 26.8):
            tooth(cv, x, 52.4, 3.8, -4.8, '#e9ddb8', .2, sharp=.5)
        cv.part(SM((8, 55), (16, 53.4), (26, 53), (34, 53.6), (36.6, 50.6), (31, 46.6), (20, 44.4), (9, 45)), s.furl, 3.2, tex=1, bias=.08)
        soot(cv, 25, 48.6, 5, 2.2, 3)

    def hat(s, cv):
        """Welding goggles pushed up on the forehead."""
        cv.part(LN(5.6, (-21.5, 71), (-15, 80.6), (-3, 85.4), (7, 85.6)), '#5b4030', 2, ow=1.2)
        for cx, cy, r in ((17.4, 86.4, 6.4), (7.4, 90, 8.4)):
            cv.part(EL(cx, cy, r, r * .96, -20), '#8f8d86', 3, tex=.9, rust='#6b4227')
            cv.part(EL(cx + .8, cy + .4, r * .64, r * .6, -20), RED[1], 2.4, ow=1.1, tex=.3, bias=.1)
            cv.flat(LN(1.6, (cx - r * .2, cy + r * .36), (cx + r * .3, cy + r * .44)), '#dff2ff', .95)
        cv.flat(LN(1.1, (5, 92), (9, 89), (7.6, 86.6), (11.6, 84.6)), INK, .9)      # a cracked glass

    def hang(s, cv):
        """A length of fuse tucked behind the ear."""
        cv.flat(LN(3.6, (-6, 78), (-14, 72), (-22, 66), (-25, 57), (-20, 52)), INK)
        cv.flat(LN(1.7, (-6, 78), (-14, 72), (-22, 66), (-25, 57), (-20, 52)), '#d8c08a')
        cv.flat(LN(.8, (-15, 71), (-20, 67)), '#8b6a3a')

    def torso(s, cv):
        T = SM((-19, 12), (-22, 28), (-21, 44), (-14, 56), (0, 59), (12, 55), (18, 43), (19, 27), (19, 12), (8, 9), (-6, 9))
        cv.part(T, '#b5a68e', 9, tex=1)                                  # undershirt
        for q in (((-18, 48), (-10, 52)), ((-19, 43), (-12, 46)), ((12, 49), (16, 44))):
            cv.flat(LN(1, *q), INK, .6)
        # overalls: bib, straps, burnt edges
        cv.part(P((-22.5, 12), (-23, 34), (-15, 35), (-11, 47), (-9, 47), (-7.5, 59), (-2, 59.6), (-2, 47), (12, 47), (14, 34), (20, 32), (20, 12), (0, 9)), '#3f6f9f', 8, tex=1, bias=.06)
        cv.part(P((7, 47), (8, 57), (12, 55), (12.6, 46)), '#3f6f9f', 2, tex=1, bias=.06)
        for x, y in ((-4.6, 46), (9.6, 45)):
            cv.part(EL(x, y, 2.4, 2.4), GOLD, 1.2, ow=1, tex=.4)
        cv.part(P((-5, 27), (10, 27), (9.4, 39), (-4.6, 39)), '#5789b9', 2.4, tex=.9, ow=1.2)
        cv.flat(LN(2.4, (-1.6, 38), (-1.2, 45)), INK); cv.flat(LN(1.2, (-1.6, 38), (-1.2, 45)), RED[0])     # wires from the pocket
        cv.flat(LN(2.4, (2.4, 38), (3.6, 43), (6.6, 43.6)), INK); cv.flat(LN(1.2, (2.4, 38), (3.6, 43), (6.6, 43.6)), GOLD)
        for q in ((-14, 25, 6, 5), (13, 20, 5, 6), (-8, 15, 5, 3)):
            soot(cv, *q, 5)
        cv.flat(P((-17, 20), (-12, 23), (-10, 18), (-14, 16)), '#b5a68e')
        cv.flat(LN(1.2, (-17, 20), (-12, 23), (-10, 18), (-14, 16), (-17, 20)), INK)
        cv.part(P((13, 40), (15.6, 36.6), (12, 35)), INK, .5, ow=.4)

    def collar(s, cv):
        cv.part(SM((-18, 50), (-17, 57), (-6, 54), (6, 51.6), (14, 54), (16, 48.6), (6, 45), (-8, 46)), '#c8b99f', 3, tex=1)

    def pack(s, cv):
        """A coil of cord and a plunger box on the back."""
        cv.part(P((-34, 24), (-16, 24), (-16, 46), (-34, 46)), '#8c6240', 5, tex=1.2)
        for y in (31, 38.6):
            cv.flat(LN(1, (-33.6, y), (-17, y)), INK, .8)
        cv.part(P((-26.4, 46), (-23.4, 46), (-23.4, 58), (-26.4, 58)), '#8f8d86', 1, ow=1.1)
        cv.part(P((-32, 57), (-18, 57), (-18, 61), (-32, 61)), '#b0432f', 1.6, ow=1.3)
        for r in (8.4, 5.4):
            cv.flat(EL(-26, 31.6, r + 1.2, r * .9 + 1.2), INK)
            cv.flat(EL(-26, 31.6, r, r * .9), '#d8c08a')
        cv.flat(EL(-26, 31.6, 3, 2.6), INK)

    def arm(s, cv):
        cv.part(tube(12.5, 31, -1.6, .6), '#b5a68e', 5, tex=1.1, bias=.05, bump=.85)
        for x in (12, 16, 24):
            cv.flat(LN(1, (x, 4.6), (x + 1, 0), (x - .6, -3.6)), INK, .6)
        cv.part(P((25, 6.4), (30.6, 5.8), (32.4, 2.6), (30.6, .6), (32.6, -2), (30.4, -5.8), (25, -6)), '#3d3532', 2, ow=1)
        soot(cv, 20, -1, 4, 2.6, 2)
        return 'band', 13

    def leg(s, cv):
        cv.part(tube(13, 17, 0), '#3f6f9f', 5, tex=1, bias=.06)
        cv.part(P((5, 4.6), (12, 4), (11.4, -3), (5.6, -2.6)), '#7fa3c4', 1.6, ow=1)
        soot(cv, 14, -2, 3, 2.6, 4)

    def boot(s, cv):
        """The toe cap is gone: claws look out."""
        claws(cv, 8.6, 4.4, 3.6, -10, 3, 22, 2.2, 1.6)
        cv.part(SM((-9, 0), (-10, 8.6), (-4, 12.6), (4, 11), (9.4, 8), (8, 5.6), (10.6, 4), (8.6, 0)), '#5a473b', 3.4, tex=1, bias=.05)
        cv.flat(LN(1.4, (-2, 10.4), (4, 8)), BONEC)
        cv.flat(LN(1.4, (-4, 8), (1.6, 5.4)), BONEC)

    def hand(s, cv, kind):
        """Two claws and a bandaged stump are all he has left."""
        hands(cv, kind, s.skin, 7, 4, skip=(1, 2) if kind != 'point' else (2, 3))
        a = {'fist': 6, 'open': 24, 'point': -30}[kind]
        with cv.push(rot(a)):
            cv.part(P((3.6, -2.4), (8.4, -2.2), (9.6, 0), (8.4, 2.2), (3.6, 2.4)), '#eadfc8', 1.4, ow=1, tex=.9)
            cv.flat(EL(8.4, 0, 1.2, 1.4), '#a8372c', .85)
        cv.part(P((-7.4, 5), (-4, 5.6), (-4, -5.6), (-7.4, -5)), '#3d3532', 1.6, ow=.9)

    def brow(s, cv):
        """Only soot where the brow used to be."""
        cv.flat(LN(1.2, (6, 81.6), (10, 83), (14, 82.6)), '#1f1817', .75)


# ------------------------------------------------------------------------------------------------
# Ямка: smuggler, once a pilot; eye patch (the eye under it is fine), cigar, other people's patches
# ------------------------------------------------------------------------------------------------

class Yamka:
    team, size = 1, 1.0
    fur, furl, skin = '#a08a6c', '#d8c39c', '#d9b9a0'
    rig = dict(neck=(-2, 51), shN=(-12, 53), shF=(11, 52), hipN=(-8, 19), hipF=(9, 19), footN=-10, footF=11, arm=(17, 18), leg=(10, 9), armW=15, legW=14,
               eye=(14.5, 70.5), eyeR=(6.6, 5.8), eye2=(26, 76), eye2R=(5.4, 5.4), pupil=2.3, brow=(26, 82), jaw=(12, 54), hat=(-3, 79), mouth=(31, 54), item=(28, 53.4, -9), band=(-17, 53), pack=(-15, 40), patch=(14.5, 70.5))

    HEAD = SM((-20, 57), (-21, 70), (-14, 84), (0, 89), (12, 84), (22, 75.5), (33, 70), (43, 67), (47, 63.4), (45.6, 58.4), (39, 56.4), (30, 56.6), (21, 57.6), (13, 51), (2, 46), (-10, 47))

    def head(s, cv):
        for x, h, c in ((24, 4.8, CLAW), (28.6, 5.2, CLAW), (33.4, 5.2, GOLD)):
            tooth(cv, x, 58.6, 3.8, h, c, 0, sharp=.4)
        cv.part(s.HEAD, s.fur, 9, tex=.9, bias=.02)
        cv.part(SM((17, 58), (25, 62.6), (38, 64), (46, 61), (39, 57), (30, 57), (22, 57.8)), s.furl, 4, ink=False, tex=.7, clip=True)
        strokes(cv, s.HEAD, 17, 110, s.furl, (-20, 47, 42, 86))
        # grizzled sideburn and a moustache
        cv.part(P((4, 58), (0, 66), (6, 64), (5, 70), (11, 65), (12, 60), (9, 54)), s.furl, 2, tex=.9, ow=1)
        cv.part(SM((44, 59), (38, 61.6), (30, 60.6), (24, 56), (20.6, 57), (24, 53.4), (32, 54.6), (40, 55)), '#5d4a38', 2.2, tex=.9, ow=1)
        nose(cv, 46, 63.6, 4.8, 4.2)
        cv.flat(LN(1.4, (20, 65), (25, 62.4)), INK, .7)

    def jaw(s, cv):
        cv.flat(P((9, 55), (39, 56), (37, 64), (12, 65)), MOUTH)
        cv.flat(SM((16, 54), (25, 57.2), (33, 56), (34, 52.6), (22, 51.6)), TONGUE)
        for x in (20, 24.4, 28.8, 33.2):
            tooth(cv, x, 53, 3.8, -4.4, CLAW, .1, sharp=.4)
        cv.part(SM((8, 56), (16, 54), (27, 53), (36, 52.6), (38.6, 49.6), (33, 45.6), (22, 43.6), (9, 44)), s.furl, 3.4, tex=.8, bias=.08)

    def hat(s, cv):
        """A leather flying helmet with the ear flap undone."""
        C = SM((-22, 60), (-25, 74), (-19, 90), (-3, 98), (12, 94), (20, 84), (17, 79.6), (7, 81), (1, 75), (0, 63), (-6, 54), (-15, 53))
        cv.part(C, '#7a4f33', 8, tex=.7, bias=.03)
        cv.part(SM((-21, 80), (-16, 91), (-3, 98), (12, 94), (14, 91), (-2, 92.6), (-12, 87), (-17, 78)), RED[1], 2.6, tex=.6, ow=1.1, bias=.12)
        cv.flat(LN(1, (-17, 74), (-4, 81), (16, 82)), INK, .8)
        for i in range(8):
            cv.flat(LN(.8, (-14 + i * 3.8, 76.8 + i * .9), (-12.4 + i * 3.8, 77.6 + i * .9)), BONEC, .8)
        cv.part(EL(-10.4, 67.6, 7, 7.4), '#5d3a26', 3, tex=.7, ow=1.3)      # earphone
        cv.part(EL(-10.4, 67.6, 3.4, 3.6), '#c9c1b0', 1.6, ow=1)
        cv.part(LN(3, (-11, 55), (-7, 48), (-9, 42)), '#7a4f33', 1.2, ow=1)
        cv.part(P((-11.6, 44), (-6.6, 43.4), (-7, 39.4), (-11.4, 40)), GOLD, .9, ow=.9)

    def patch(s, cv):
        """The eye patch and its strap; it can be flipped up."""
        cv.flat(LN(2.6, (4, 77.6), (14, 74), (24, 77)), INK)
        cv.part(SM((6, 74.6), (14, 77.4), (22.6, 73.6), (21.6, 67), (15, 62.6), (8.4, 66)), '#2b2526', 3, tex=.3, bias=.0, ow=1.4)
        cv.flat(LN(1.1, (10, 74), (15, 75), (19, 73)), '#8a7f7c', .9)
        cv.flat(LN(1.1, (12.4, 71), (17, 66)), '#e9dcc0', .9)
        cv.flat(LN(1.1, (12.4, 66), (17, 71)), '#e9dcc0', .9)

    def torso(s, cv):
        T = SM((-23, 14), (-28, 28), (-26, 46), (-17, 58), (0, 61), (14, 58), (23, 46), (25, 28), (23, 14), (12, 10), (0, 12), (-12, 10))
        cv.part(T, '#6b4a35', 10, tex=.7, bias=.04)
        cv.part(P((8, 58), (13, 57), (14, 13), (8, 12)), '#7d583f', 2, ow=1, tex=.6)
        cv.flat(LN(1.4, (10.6, 56), (11, 13)), '#d9d2c4')
        cv.part(P((-28, 13), (-27.4, 20), (24.6, 20), (24.6, 13), (0, 11)), '#d9c9a4', 3, tex=1.2)        # knitted hem
        for i in range(15):
            cv.flat(LN(.8, (-25 + i * 3.4, 12), (-25 + i * 3.4, 20)), INK, .5, clip=True)
        # patches of three foreign air forces: a star, a skull, chevrons
        with cv.push(move(-18.5, 36) @ rot(6)):
            cv.part(EL(0, 0, 6, 6), RED[1], 2, ow=1, tex=.4, bias=.1)
            cv.flat(P(*[((3.8 if i % 2 == 0 else 1.7) * math.sin(i * math.pi / 5), (3.8 if i % 2 == 0 else 1.7) * math.cos(i * math.pi / 5)) for i in range(10)]), '#fffbe8')
        with cv.push(move(-4.6, 44) @ rot(-7)):
            cv.part(P((-5, -5), (5, -5), (5, 5), (-5, 5)), GOLD, 2, ow=1, tex=.4)
            cv.flat(EL(0, 1, 3, 2.8), INK); cv.flat(P((-1.7, 0), (1.7, 0), (1.4, -3.4), (-1.4, -3.4)), INK)
            cv.flat(EL(-1.2, .8, .8, .9), GOLD); cv.flat(EL(1.2, .8, .8, .9), GOLD)
        with cv.push(move(-6, 29) @ rot(5)):
            cv.part(P((-6, 4), (0, 1), (6, 4), (6, -1), (0, -4.6), (-6, -1)), '#d9c9a4', 1.6, ow=1, tex=.5)
            cv.flat(LN(1.2, (-5, 1.4), (0, -1.6), (5, 1.4)), '#a5372b')
        cv.part(P((15.6, 24), (22, 25), (22, 33), (16, 32.6)), '#7d583f', 1.6, ow=1)

    def collar(s, cv):
        """A big shearling collar with the blue scarf wrapped inside."""
        cv.part(SM((-19, 52), (-17, 60), (-4, 57), (10, 54), (20, 58.6), (22, 52), (10, 46.4), (-8, 47)), RED[1], 3.6, tex=.6, bias=.12)
        for q in (((-14, 56), (-6, 51)), ((0, 55), (7, 49.4)), ((12, 54.6), (17, 51))):
            cv.flat(LN(1, *q), INK, .75)
        p = [(-32, 49), (-35, 55), (-31, 60), (-30, 65), (-24, 64), (-19, 63), (-15, 58), (-9, 55.6), (-6, 51), (1, 50), (4, 46), (10, 43), (7, 38), (1, 38.6), (-4, 40.6), (-10, 40), (-16, 42), (-22, 41.6), (-28, 44)]
        cv.part(SM(*p), '#eadfc4', 4.4, tex=1.2, bias=.08)
        r = random.Random(6)
        for i in range(26):
            x, y = r.uniform(-28, 4), r.uniform(42, 60)
            if inside(smooth(p), x, y, 2.4):
                cv.flat(LN(.9, (x - 1.6, y), (x, y + 1.4), (x + 1.6, y)), INK if i % 3 else '#a8977a', .6)
        cv.part(SM((13, 44), (15, 51), (19, 54), (24, 55), (28, 51), (28, 45), (24, 40), (18, 40)), '#eadfc4', 3, tex=1.2, bias=.08)

    def pack(s, cv):
        """A parachute pack."""
        cv.part(SM((-17, 22), (-32, 21), (-37, 30), (-36, 43), (-28, 49), (-17, 47)), '#8b8257', 6, tex=1, bias=.03)
        cv.part(LN(2.8, (-36, 36), (-26, 34), (-17, 36)), '#5b4030', 1.2, ow=1)
        cv.part(P((-30, 31), (-25, 31), (-25, 38), (-30, 38)), '#c9c1b0', 1.2, ow=1)
        cv.part(EL(-33.6, 47.6, 3, 3), '#c2362a', 1.4, ow=1.2)

    def arm(s, cv):
        cv.part(tube(15, 32, -1, .8), '#6b4a35', 6, tex=.7, bias=.06, bump=.85)
        cv.flat(LN(1.3, (3, 4), (8, 4.4)), '#b98f6c', .9)
        for x in (15.4, 18.4):
            cv.flat(LN(1, (x, 5), (x + 1, 1), (x - .4, -3)), INK, .7)
        cv.part(ring(29.6, 14.4, 3), '#d9c9a4', 2, ow=1, tex=1.1)
        for x in (28, 30, 32):
            cv.flat(LN(.8, (x, 6.4), (x - .4, -6.4)), INK, .55)
        return 'band', 15.5

    def leg(s, cv):
        cv.part(tube(15, 18, -1.6, .6), '#8b8257', 5, tex=.9, bias=.04)
        cv.part(P((5, 7), (13, 6.6), (13, -1), (5, -1)), '#a39a6c', 1.6, ow=1)

    def boot(s, cv):
        cv.part(SM((-10, 1), (-10.6, 12), (-3, 16), (4.6, 14), (7, 9.6), (15, 7.6), (18, 3.6), (16, .6), (2, .4)), '#4d3b33', 3.8, tex=.7, bias=.08)
        cv.part(P((-10.6, 13), (5, 13.4), (5.4, 17), (-10, 17)), '#eadfc4', 1.8, ow=1, tex=1.2)
        cv.part(LN(2, (-10, 7), (4, 7.6)), '#8a6a52', .9, ow=.7)
        cv.flat(P((-10, -.2), (-10, 1.8), (17, 1.8), (17, -.2)), INK, .9)

    def hand(s, cv, kind):
        hands(cv, kind, s.skin, 7.2, 4)
        # fingerless glove
        cv.part(SM((-8, 6), (-2, 7), (1.6, 5), (2.4, 0), (1.6, -5), (-2, -7), (-8, -6)), '#4d3b33', 2.4, ow=1, tex=.7, bias=.05)
        cv.flat(LN(1, (-3, 4), (-3, -4)), '#a58a72', .8)

    def brow(s, cv):
        cv.part(SM((18, 82), (23, 86.6), (30, 85), (34, 80.6), (29, 81.6), (23, 82)), '#5d4a38', 1.8, ow=1)

    def item(s, cv):
        """A firecracker from the fair, striped like a stick of rock: no tobacco in this war."""
        tube = P((0, -4.6), (24.6, -4.8), (24.6, 4.8), (0, 4.6))
        cv.part(tube, RED[1], 3, tex=.7, bias=.16, ow=1.5)
        for x in (3.4, 11.4, 19.4):
            cv.part(P((x, -4.7), (x + 3.4, -4.7), (x + 5.6, 4.7), (x + 2.2, 4.7)), '#e9e2cf', 1, ow=0, tex=.6, clip=True)
        cv.flat(LN(1.5, (0, -4.6), (24.6, -4.8)), INK); cv.flat(LN(1.5, (0, 4.6), (24.6, 4.8)), INK)
        cv.part(EL(24.6, 0, 1.9, 4.7), GOLD, 1, ow=1.1)
        cv.flat(LN(2.6, (25.4, 0), (29, -1.8), (32, 0)), INK)
        cv.flat(LN(1.2, (25.4, 0), (29, -1.8), (32, 0)), '#d9c69a')


# ------------------------------------------------------------------------------------------------
# Хвост: butcher, dirty apron, hook on the belt, tattoos and a calm smile
# ------------------------------------------------------------------------------------------------

class Hvost:
    team, size = 1, 1.0
    fur, furl, skin = '#8d7670', '#c7aca0', '#dcae9d'
    rig = dict(neck=(0, 52), shN=(-16, 55), shF=(16, 53), hipN=(-11, 18), hipF=(12, 18), footN=-13, footF=14, arm=(18, 19), leg=(9.5, 8.5), armW=17, legW=16,
               eye=(16, 71.5), eyeR=(6, 4.8), pupil=2.2, brow=(16, 78), jaw=(13, 54), hat=(-2, 79), mouth=(37, 54), band=(-20, 77), pack=(-24, 24), hang=(20, 21))

    HEAD = SM((-21, 54), (-22, 70), (-15, 84), (0, 89.6), (14, 84), (24, 75), (34, 69), (43, 66.6), (47, 62.6), (45, 57.6), (38, 56), (30, 55), (22, 57), (17, 62), (15, 55), (10, 48), (0, 43), (-12, 44))

    def head(s, cv):
        cv.part(s.HEAD, s.fur, 9, tex=.8, bias=.04)
        cv.part(SM((17, 61), (25, 63), (38, 63.6), (46, 60.4), (39, 56.4), (30, 55.4), (22, 57.4)), s.furl, 4, ink=False, tex=.7, clip=True)
        strokes(cv, s.HEAD, 19, 90, s.furl, (-20, 46, 40, 86))
        cv.flat(LN(1.7, (30, 55.4), (22, 57), (17, 61.6), (14.6, 66)), INK)       # the smile goes a long way up
        cv.flat(LN(1.2, (12, 63.4), (14, 67), (17.6, 67.4)), INK, .9)
        cv.part(EL(9, 60, 5.6, 4.4, 20), '#c98c80', 3, ink=False, tex=.4, clip=True)                       # a rosy cheek
        nose(cv, 45.6, 62.8, 5, 4.4)
        for i in range(3):
            cv.flat(LN(.6, (35 - i * 2, 61 + i), (30 - i * 3, 67 + i * 2)), INK, .7)
        cv.part(SM((-14, 70), (-17, 79), (-11, 84), (-5, 79), (-6, 71)), s.fur, 3, tex=.7, ow=1.3)
        cv.flat(SM((-12, 73), (-14, 79), (-10.6, 81), (-7.4, 77.6), (-8.4, 73)), '#a8604c')
        cv.flat(LN(2.2, (-12, 71), (-13.6, 67.6), (-11, 66), (-9.4, 69)), INK); cv.flat(LN(1, (-12, 71), (-13.6, 67.6), (-11, 66), (-9.4, 69)), GOLD)
        for q in (((-18, 58), (-8, 55), (0, 57)), ((-17, 51), (-6, 48.6), (4, 50.6))):
            cv.flat(LN(1.3, *q), INK, .75)

    def jaw(s, cv):
        cv.flat(P((10, 55), (39, 56), (37, 65), (13, 67)), MOUTH)
        cv.flat(SM((17, 54), (25, 57.4), (33, 56), (34, 52.6), (23, 51.6)), TONGUE)
        for x in (19, 23.4, 27.8, 32.2):
            tooth(cv, x, 52.6, 3.8, -5, CLAW, 0, sharp=.35)
        cv.part(SM((8, 57), (15, 55), (27, 53), (38, 54), (41, 50.6), (36, 45.6), (23, 41.4), (8, 42)), s.furl, 4, tex=.8, bias=.06)
        cv.flat(LN(1.2, (14, 46), (24, 44), (32, 46.4)), INK, .7)                 # a second chin

    def hat(s, cv):
        """A blue spotted kerchief."""
        cv.part(SM((-22, 72), (-23, 82), (-15, 92), (0, 96), (14, 90), (22, 81), (12, 82.6), (-2, 80.6), (-14, 74)), RED[1], 7, tex=.7, bias=.1)
        for x, y in ((-15, 82), (-6, 88), (5, 91), (4, 84.6), (13, 86.6), (-9, 79.6), (-18, 77)):
            cv.flat(EL(x, y, 1.9, 1.7), '#f2ead6')
        cv.part(LN(3, (-21, 72.6), (-12, 76), (0, 80.6), (12, 82), (21, 80.6)), RED[1], 1.4, ow=1, bias=.14)
        cv.part(SM((-26, 72), (-27, 78), (-21, 81), (-17, 76.4), (-20, 71)), RED[1], 2.4, bias=.08)

    def torso(s, cv):
        T = SM((-26, 12), (-33, 28), (-32, 46), (-22, 59), (-4, 63), (14, 60), (27, 48), (33, 32), (28, 12), (14, 8), (0, 10), (-14, 8))
        cv.part(T, '#dfe4e2', 11, tex=.7, bias=.05)
        for i in range(12):                       # blue butcher's stripes
            x = -33 + i * 5.6
            cv.flat(LN(2.4, (x + 4 - i * .6, 62), (x - 2, 34), (x + 1, 9)), RED[1], .95, clip=True)
        cv.flat(LN(2.4, (-31, 28), (-27, 12)), INK, .35, blur=1, clip=True)
        # the apron over the belly
        A = SM((-10, 56), (2, 57.6), (14, 56), (20, 44), (32, 32), (31, 14), (18, 6.4), (0, 6), (-16, 8), (-20, 20), (-17, 36))
        cv.part(A, '#d8c7a2', 11, tex=1, bias=.07)
        r = random.Random(12)
        for x, y, a, b in ((4, 30, 8, 5), (18, 22, 6, 7), (-6, 18, 5, 4), (9, 45, 4, 3), (24, 34, 3, 4)):
            cv.flat(SM(*[(x + a * r.uniform(.6, 1.2) * math.cos(t), y + b * r.uniform(.6, 1.2) * math.sin(t)) for t in np.linspace(0, 6.28, 9)[:-1]]), '#7a5230', .85, clip=True)
        for i in range(16):
            cv.flat(EL(r.uniform(-12, 27), r.uniform(10, 48), r.uniform(.5, 1.3), r.uniform(.5, 1.3)), '#7a5230', .85, clip=True)
        for q in (((4, 25), (4.6, 17)), ((18, 15), (18, 10))):
            cv.flat(LN(1.8, *q), '#7a5230', .85)
        cv.part(LN(3.4, (-32, 25), (-14, 21), (8, 20), (32, 25)), '#5b4030', 1.6, ow=1.1)
        cv.part(P((2, 16.6), (10, 16.6), (10, 23.6), (2, 23.6)), GOLD, 1.6, ow=1.1, tex=.4)
        cv.flat(P((4.2, 18.6), (7.8, 18.6), (7.8, 21.6), (4.2, 21.6)), INK)

    def collar(s, cv):
        cv.part(SM((-22, 52), (-20, 60), (-8, 57), (6, 53), (18, 57), (22, 51), (10, 45), (-8, 47)), '#dfe4e2', 3.4, tex=.8)
        cv.flat(LN(1.6, (-16, 57), (-14, 50)), RED[1], .95); cv.flat(LN(1.6, (-6, 55), (-5, 48)), RED[1], .95); cv.flat(LN(1.6, (13, 54), (12, 47.4)), RED[1], .95)

    def hang(s, cv):
        """The hook on his belt."""
        cv.part(LN(3, (20, 22), (20, 15)), '#5b4030', 1, ow=1)
        cv.part(EL(20, 14.4, 2.6, 2.6), '#a9a59a', 1, ow=1.1)
        p = [(20, 12), (20, 6), (22, 1), (27, 0), (30, 4), (29, 8)]
        cv.flat(LN(4.6, *p), INK)
        cv.flat(LN(2.3, *p), '#c9c5ba')
        cv.flat(P((27.4, 7.6), (30.6, 7.6), (28.4, 12)), INK); cv.flat(P((28.2, 7.8), (29.8, 7.8), (28.8, 10)), '#c9c5ba')

    def arm(s, cv):
        cv.part(tube(16, 35, -1, 1), s.fur, 6, tex=.8, bias=.06, bump=.85)
        # tattoos on the forearm: an anchor and a ring of barbs
        cv.flat(LN(1.3, (19.6, 0), (26, 0)), '#27507c'); cv.flat(LN(1.3, (24.6, 3.2), (26.2, 0), (24.6, -3.2)), '#27507c'); cv.flat(EL(18.8, 0, 1.4, 1.4), '#27507c'); cv.flat(LN(1.2, (21, 2), (21, -2)), '#27507c')
        cv.flat(LN(1.2, (30, 6.4), (31, 3), (30, 0), (31, -3), (30, -6.4)), '#27507c')
        cv.part(P((-4, 9), (12, 9.4), (14, 0), (12.4, -9.4), (-4, -9), (-8, 0)), '#dfe4e2', 6, tex=.6, bias=.06, bump=.85)
        for y in (6, 1.4, -3.2, -7):
            cv.flat(LN(2, (-6, y), (13, y)), RED[1], .95, clip=True)
        cv.part(P((9.6, 10.4), (15, 10), (16.6, 0), (15.2, -10), (10, -10.4), (11.4, 0)), '#dfe4e2', 2, ow=1.1, tex=.6)
        return None

    def leg(s, cv):
        cv.part(tube(16, 17, -1), '#54606d', 5, tex=.8, bias=.05)

    def boot(s, cv):
        """Rubber boots."""
        cv.part(SM((-10, 0), (-10.6, 13), (-2, 15.6), (6, 13.6), (8.4, 8.6), (16, 7), (19, 3), (17, 0)), '#6e7d5a', 4, tex=.6, bias=.06)
        cv.flat(LN(1.5, (-7, 11), (-7, 5)), '#c8d3b0', .9)
        cv.part(P((-11, -.2), (-11, 2.2), (18.6, 2.2), (18.6, -.2)), '#3f4534', 1, ow=.8)

    def hand(s, cv, kind):
        hands(cv, kind, s.skin, 8, 4, w=2.2)

    def brow(s, cv):
        cv.part(SM((7, 79), (12, 83), (20, 81.6), (26, 77), (20, 78), (13, 79)), '#4d3b37', 1.8, ow=1)


def hands(cv, kind, skin, r, n, w=2.0, skip=()):
    """fist: closed round a grip along +x; open: spread claws; point: one finger out. Wrist at the left."""
    if kind == 'open':
        claws(cv, 0, 0, r, 6, n, 28, 2.15, w, skip=skip)
        cv.part(SM((-r * .9, r * .62), (0, r * .95), (r * .95, r * .6), (r * 1.05, -r * .3), (r * .5, -r * .9), (-r * .5, -r * .85), (-r * .95, -r * .5)), skin, 4, tex=.9, bias=.05)
        cv.part(P((-r * .1, r * .7), (r * .3, r * 1.9), (r * .75, r * .75)), CLAW, 1.4, ow=.9)
    elif kind == 'point':
        claws(cv, 0, 0, r, 4, 1, 0, 2.5, w * 1.1)
        cv.part(SM((-r * .9, r * .62), (0, r * .9), (r * .9, r * .5), (r * .9, -r * .6), (0, -r * .95), (-r * .95, -r * .5)), skin, 4, tex=.9, bias=.05)
        for i in range(3):
            y = -r * (.1 + i * .3)
            cv.part(SM((r * .1, y + r * .2), (r * .9, y + r * .18), (r * .95, y - r * .12), (r * .1, y - r * .14)), skin, 1.4, ow=.8)
    else:
        cv.part(SM((-r * .9, r * .62), (0, r * .95), (r * .8, r * .7), (r * 1.0, 0), (r * .7, -r * .75), (0, -r * .95), (-r * .95, -r * .5)), skin, 4, tex=.9, bias=.05)
        for i in range(4):                # claws folded over the grip
            if i in skip:
                continue
            y = r * (.62 - i * .4)
            cv.part(P((r * .2, y + r * .17), (r * 1.0, y + r * .14), (r * 1.62, y - r * .16), (r * 1.0, y - r * .2), (r * .2, y - r * .17)), CLAW, 1.4, ow=.85, tex=.5, bias=.1)


WHO = dict(nyuh=Nyuh(), kopusha=Kopusha(), bur=Bur(), lopuh=Lopuh(), yamka=Yamka(), hvost=Hvost())
EYES = ('open', 'half', 'wide', 'shut', 'joy', 'pain')
FULL = (-62, -8, 66, 112)


def ribbon(cv, col, spots=False):
    """A strip of cloth along +x, 40 long: headband tails, the scarf, the kerchief."""
    cv.part(P((0, 2.6), (12, 3.6), (26, 3.2), (39, 5), (35, 1), (40, -3.6), (26, -3.4), (12, -3.4), (0, -2.6)), col, 3, tex=.7, bias=.1, ow=1.5)
    cv.flat(LN(.9, (4, .6), (18, .2), (30, 1.4)), INK, .55)
    if spots:
        for x in (8, 17, 27):
            cv.flat(EL(x, .4, 1.6, 1.4), '#f2ead6')


def scarf(cv):
    cv.part(P((0, 4.6), (14, 5.6), (30, 5.4), (45, 6.4), (45, -6), (30, -5.6), (14, -5), (0, -4.6)), RED[1], 4, tex=.7, bias=.1, ow=1.6)
    for x in (34, 39):
        cv.flat(LN(2, (x, 5.6), (x, -5.6)), BONEC, .95)
    for i in range(5):
        y = 5 - i * 2.5
        cv.flat(LN(2.4, (44, y), (50, y - .3)), INK); cv.flat(LN(1.1, (44, y), (49.6, y - .3)), RED[1])


def tail(cv):
    """The pink tail that gave Хвост his name, with a brass ring."""
    cv.part(P((0, 3.4), (14, 3), (28, 2.2), (42, .8), (42, -.8), (28, -2.2), (14, -3), (0, -3.4)), '#d59a8a', 2.4, tex=.8, bias=.06, ow=1.5)
    for i in range(9):
        cv.flat(LN(.8, (4 + i * 4, 2.6), (4.6 + i * 4, -2.6)), INK, .4)
    cv.part(ring(30, 5.4, 1.6, 0), GOLD, 1, ow=.9, bias=.1)


def parts(who):
    """All sprites of one mole: name -> (draw function, box, pivot)."""
    s = WHO[who]
    g = s.rig
    q = dict(head=(s.head, FULL, g['neck']), jaw=(s.jaw, FULL, g['jaw']), hat=(s.hat, FULL, g['hat']), torso=(s.torso, FULL, (0, 18)), collar=(s.collar, FULL, (0, 18)),
             leg=(s.leg, (-14, -14, 30, 14), (0, 0)), boot=(s.boot, (-20, -8, 30, 22), (0, 9)), brow=(s.brow, FULL, g.get('brow', (12, 82))))
    if hasattr(s, 'pack'):
        q['pack'] = (s.pack, FULL, g['pack'])
    if hasattr(s, 'hang'):
        q['hang'] = (s.hang, FULL, g['hang'])
    if hasattr(s, 'item'):
        q['item'] = (s.item, (-6, -12, 46, 16), (0, 0))
    if hasattr(s, 'patch'):
        q['patch'] = (s.patch, FULL, g['patch'])

    def arm(cv, near):
        b = s.arm(cv)
        if near and b:
            cv.part(ring(10, b[1], 3), RED[s.team], 4, tex=.5, ow=1, bias=.14)
    box = (-14, -14, 46, 14)
    q['armN'] = (lambda cv: arm(cv, True), box, (0, 0))
    q['armF'] = (lambda cv: arm(cv, False), box, (0, 0))
    for h in ('fist', 'open', 'point'):
        q['hand_' + h] = (lambda cv, h=h: s.hand(cv, h), (-22, -24, 30, 24), (0, 0))
    ex, ey = g['eye']
    rx, ry = g['eyeR']
    v = 7 if who == 'nyuh' else 0
    for e in EYES:
        q['eye_' + e] = (lambda cv, e=e: eye(cv, e, 0, 0, rx, ry, s.fur, slant=-9 if who == 'kopusha' else 0, veins=v), (-16, -16, 16, 16), (0, 0))
        if 'eye2' in g:
            q['eye2_' + e] = (lambda cv, e=e: eye(cv, e, 0, 0, *g['eye2R'], s.fur, veins=v // 2), (-16, -16, 16, 16), (0, 0))
    q['pupil'] = (lambda cv: pupil(cv, 0, 0, g['pupil'], g['pupil'] * 1.12), (-8, -8, 8, 8), (0, 0))
    if who == 'nyuh':
        q['ribbon'] = (lambda cv: ribbon(cv, RED[0]), (-8, -12, 54, 12), (0, 0))
    if who == 'yamka':
        q['ribbon'] = (scarf, (-8, -12, 58, 12), (0, 0))
    if who == 'hvost':
        q['ribbon'] = (lambda cv: ribbon(cv, RED[1], True), (-8, -12, 54, 12), (0, 0))
        q['tail'] = (tail, (-8, -12, 54, 12), (0, 0))
    return q


def grave(cv):
    """A mound and a crossed plank marker; the mole's own hat goes on top of it in the game."""
    cv.part(P((-3.4, 6), (3.4, 6), (3, 60), (-3.4, 61)), '#8a5f3a', 3, tex=1.1)
    cv.part(P((-19, 37), (19, 40), (19, 47.4), (-19, 45)), '#8a5f3a', 3, tex=1.1)
    for x in (-14, 14):
        cv.flat(EL(x, 42, 1.3, 1.3), INK)
    cv.flat(LN(1, (-9, 41.6), (-4, 43.6)), INK, .7); cv.flat(LN(1, (6, 41.8), (12, 43)), INK, .7)
    cv.part(SM((-33, 0), (-26, 9), (-9, 16), (6, 15), (23, 9.6), (33, 0)), '#6b5a49', 7, tex=1.3)
    for x, y, a, b, c in ((-20, 4, 3, 2, '#a39d92'), (-11, 9, 2, 1.4, '#d8cbb0'), (-2, 4, 2.4, 1.6, '#4b4038'), (7, 9, 1.8, 1.3, '#a39d92'), (14, 4, 2.8, 1.9, '#d8cbb0'), (22, 3, 1.9, 1.3, '#4b4038')):
        cv.part(EL(x, y, a, b), c, 1, ow=.8, clip=True)


def face(who, density, box=(-46, 38, 62, 112), item=None, bare=False):
    """The head with everything on it as one picture with alpha: (rgba, pivot in the middle)."""
    import build
    from comp import Comp
    s = WHO[who]
    g = s.rig
    q = parts(who)

    def sp(n):
        fn, box, piv = q[n]
        im, p, ppu = build.drawn(fn, box, .75, density, seed=3 + list(WHO).index(who))
        return im, (p[0] + piv[0] * density, p[1] + piv[1] * density), ppu
    lid = 'half' if who in ('kopusha', 'bur', 'hvost') else 'open'
    todo = [('torso', 0, 18, 1), ('jaw', *g['jaw'], 1)]
    if 'eye2' in g:
        l2 = (-.2, .5) if who == 'nyuh' else (.4, 0)
        todo += [('eye2_' + lid, *g['eye2'], 1), ('pupil', g['eye2'][0] + l2[0] * g['eye2R'][0] * .6, g['eye2'][1] + l2[1] * g['eye2R'][1], .85)]
    if 'item' in q:
        i = item or g['item']
        todo.append(('item', i[0], i[1], 1, i[2]))
    todo += [('head', *g['neck'], 1), ('eye_' + lid, *g['eye'], 1), ('pupil', g['eye'][0] + .5 * g['eyeR'][0] * .6, g['eye'][1] - (.3 if lid == 'half' else .1) * g['eyeR'][1], 1)]
    if 'patch' in q:
        todo.append(('patch', *g['patch'], 1))
    todo += [('brow', *g.get('brow', (12, 82)), 1), ('hat', *g['hat'], 1)]
    if bare:
        todo.pop()          # the game puts a hat from the shop on it
    if who == 'lopuh':
        todo.append(('hang', *g['hang'], 1))
    todo.append(('collar', 0, 18, 1))
    x0, y0, x1, y1 = box
    im = []
    for bg in (0, 255):
        c = Comp(x0, y0, x1, y1, density, (bg, bg, bg))
        for t in todo:
            c.sprite(sp(t[0]), t[1], t[2], t[4] if len(t) > 4 else 0, t[3], t[3])
        im.append(c.im)
    a = np.clip(1 - (im[1] - im[0]).mean(2) / 255, 0, 1)
    rgb = np.where(a[..., None] > 1 / 255, im[0] / np.maximum(a, 1e-3)[..., None], (13, 11, 12))
    out = np.clip(np.dstack([rgb, a * 255]), 0, 255).astype(np.uint8)
    return out, (out.shape[1] / 2, out.shape[0] / 2)
