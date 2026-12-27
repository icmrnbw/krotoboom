"""The cyborg: what is left of a mole, welded into a boiler. A lamp for an eye, a drill for a nose, a bear trap for
a jaw, and both legs set in a tub of concrete, which is why he never goes anywhere. The same parts serve both teams;
only the pan on his head, the shoulder of the boiler and the near arm are painted in the colour of the team.
Same coordinates as cast.py: he looks to the right, 100 units = the height of a mole.
"""
import math
import random
import numpy as np
from eng import *

PAINT = ('#d2342a', '#2b74c4')
IRON, DARK, PALE, RUST = '#8c8a85', '#5d5b5c', '#c9c5ba', '#8b4a26'
BOILER = '#a8937c'
FUR, FURL, SKIN = '#75604f', '#b0967a', '#d1a28c'
HOT, GLOW, EMBER = '#ffd98a', '#ff8a2a', '#c8361c'
BONEC = '#ecdcb6'
ZINC = '#a9b6b8'
UP = 6          # the head was drawn for a mole; on the boiler it sits this much higher


def rivets(cv, pts, r=1.05, col=PALE):
    for x, y in pts:
        cv.flat(EL(x, y, r + .75, r + .75), INK)
        cv.flat(EL(x, y, r, r), col)
        cv.flat(EL(x - r * .25, y + r * .3, r * .4, r * .35), '#fffbe8', .9)


def line(a, b, n, inset=.5):
    """n points evenly along a line."""
    return [(a[0] + (b[0] - a[0]) * (i + inset) / n, a[1] + (b[1] - a[1]) * (i + inset) / n) for i in range(n)]


def chips(cv, box, n, seed, col, a=.9, big=1.0):
    """Paint that has come off: small ragged spots."""
    r = random.Random(seed)
    for _ in range(n):
        x, y, q = r.uniform(box[0], box[2]), r.uniform(box[1], box[3]), r.uniform(.5, 1.7) * big
        cv.flat(P(*[(x + q * r.uniform(.6, 1.3) * math.cos(t), y + q * r.uniform(.5, 1.1) * math.sin(t)) for t in np.linspace(0, 6.28, 7)[:-1]]), col, a, clip=True)


def weld(cv, pts, w=1.5):
    """A bead of weld along a line."""
    p = np.array(pts, float)
    d = np.hypot(*np.diff(p, axis=0).T)
    L = np.concatenate([[0], np.cumsum(d)])
    n = max(3, int(L[-1] / (w * 1.15)))
    for i in range(n + 1):
        q = L[-1] * i / n
        x, y = np.interp(q, L, p[:, 0]), np.interp(q, L, p[:, 1])
        cv.flat(EL(x, y, w * .95, w * .8), INK)
    for i in range(n + 1):
        q = L[-1] * i / n
        x, y = np.interp(q, L, p[:, 0]), np.interp(q, L, p[:, 1])
        cv.flat(EL(x - .1, y + .2, w * .58, w * .42), '#b9ada0')


def bolt(cv, x, y, r, turn=0, col=IRON):
    """A hexagonal nut seen from the front."""
    q = [(x + r * math.cos(math.radians(turn + i * 60)), y + r * math.sin(math.radians(turn + i * 60))) for i in range(6)]
    cv.part(P(*q), col, 1.6, ow=1, tex=.5, rust=RUST, bias=.08)
    cv.flat(EL(x, y, r * .46, r * .46), INK)
    cv.flat(EL(x, y, r * .28, r * .28), PALE)


class Iron:
    size = 1.06
    rig = dict(neck=(-2, 52 + UP), shN=(-15, 57), shF=(14, 56), hipN=(-9, 23), hipF=(9, 23), footN=-10, footF=10, arm=(18, 19), leg=(9.5, 9.5), armW=13, legW=11,
               eye=(14.5, 72.5 + UP), eyeR=(8.2, 8.2), eye2=(28.5, 80.5 + UP), eye2R=(5.6, 5.9), pupil=2.4, brow=(15, 82 + UP), jaw=(12, 54 + UP), hat=(-4, 81 + UP), mouth=(36, 54 + UP),
               pack=(-20, 46), hang=(39, 66 + UP))

    def __init__(s, team):
        s.team = team

    # ---------------- head ----------------

    HEAD = SM((-20, 54), (-23, 66), (-19, 79), (-8, 87), (5, 88), (16, 84.5), (26, 78), (34, 74), (40.5, 72.6), (42, 66), (40, 59.4), (30, 57.4), (21, 57.6), (13, 51), (3, 45), (-10, 45.6))
    MASK = SM((-6, 88.4), (6, 88.6), (17, 84.8), (26, 78.4), (35, 74.4), (41, 72.8), (42.4, 66), (40.6, 59.4), (31, 57.2), (22, 57.4), (15, 60), (8, 60.6), (1, 64), (-3, 70), (-4, 77), (-9, 82))

    def head(s, cv):
        with cv.push(move(0, UP)):
            # an ear of flesh, torn, in front of the pan
            cv.part(P((-14, 78), (-23, 90), (-16.6, 89.4), (-15.4, 96), (-10, 90), (-4, 92), (-3, 82)), FUR, 3, tex=.9)
            cv.flat(P((-13, 81), (-18.6, 88), (-14, 87.6), (-12.4, 91), (-9, 87), (-7, 83)), '#a8604c')
            cv.part(s.HEAD, FUR, 7, tex=1, bias=.09)
            r = random.Random(11)
            for i in range(70):
                x, y = r.uniform(-20, 0), r.uniform(47, 82)
                q = r.uniform(2.4, 5)
                cv.flat(LN(.62, (x, y), (x - q, y - q * .5)), FURL if i % 5 < 2 else '#241a14', .6, clip=True)
            # the skin under the plate is sore, and stitched to it
            cv.flat(LN(4.4, (-8, 83), (-4.6, 77), (-3.6, 70), (.4, 64), (7.6, 60), (15, 59.4)), SKIN, .9, clip=True)
            cv.part(s.MASK, IRON, 5.6, tex=.9, rust=RUST, bias=.13, bump=1.05)
            for a, b in (((-9.6, 80), (-3, 78.6)), ((-8.4, 73.6), (-1.6, 74.4)), ((-5.6, 66.4), (1.4, 69.2)), ((-.6, 60.4), (4.6, 65.6)), ((7, 56.6), (9.4, 63))):
                cv.flat(LN(2.5, a, b), INK)
                cv.flat(LN(1.15, a, b), PALE)
            # the seam between two plates of the mask, and rivets
            cv.flat(LN(1.3, (24.6, 79.6), (27, 71), (25, 63), (25.4, 57.6)), INK, .9)
            rivets(cv, [(4.6, 84.6), (13, 82.4), (30, 72.6), (36.6, 70.6), (29.4, 61.4), (36.4, 61.6), (20.4, 61.4), (12, 63.2)], .95)
            # the ring the lamp sits in
            ex, ey = s.rig['eye'][0], s.rig['eye'][1] - UP
            cv.part(EL(ex, ey, 11.6, 11.6), DARK, 2.6, tex=.5, rust=RUST, ow=1.5)
            cv.flat(EL(ex, ey, 9.4, 9.4), INK)
            for i in range(6):
                t = math.radians(i * 60 + 12)
                cv.flat(EL(ex + 10.5 * math.cos(t), ey + 10.5 * math.sin(t), .75, .75), PALE)
            # upper teeth: a sawn strip of iron
            q = [(19.6, 59.2)]
            for i in range(6):
                q += [(20.4 + i * 3.3, 53.6 - (i % 2) * .9), (22.6 + i * 3.3, 58.8)]
            cv.part(P(*q, (39.6, 60.4), (20, 61.4)), PALE, 1.4, ow=1.1, tex=.5, rust=RUST, bias=.12)
            # scratches
            for a, b in (((29, 68), (35, 65.6)), ((31, 66.4), (34.4, 64.2)), ((-1, 80), (3, 76)), ((8, 87), (12, 84.8))):
                cv.flat(LN(.6, a, b), '#efe6d2', .75, clip=True)

    def jaw(s, cv):
        """The lower half of a bear trap on a bolt."""
        with cv.push(move(0, UP)):
            cv.flat(P((10, 54), (39, 56), (37, 63), (13, 64)), '#3a100d')
            cv.flat(SM((16, 53.6), (25, 57), (32, 55.4), (33, 52.4), (23, 51.4)), '#a8433a')
            q = [(13.6, 52)]
            for i in range(6):
                q += [(15.6 + i * 3.9, 58.8 - (i % 2) * 1.4), (17.6 + i * 3.9, 52.4)]
            cv.part(P(*q, (38.6, 49.6), (14, 48.6)), PALE, 1.4, ow=1.1, tex=.5, rust=RUST, bias=.12)
            cv.part(SM((7.6, 57), (12, 53.4), (24, 52), (36, 53.2), (41, 51.6), (39.4, 47.2), (31, 43.6), (19, 41.8), (9, 43.8), (5.4, 50)), IRON, 3.2, tex=.9, rust=RUST, bias=.14)
            cv.flat(LN(1, (20, 43.2), (18.6, 51.2)), INK, .8)
            rivets(cv, [(24.4, 47.4), (31, 48.6), (36.4, 49.8)], .85)
            bolt(cv, 11.4, 50.4, 3.9, 14, DARK)

    def hat(s, cv):
        """An enamelled pan with its handle still on, welded to the skull, and an aerial with a red bulb."""
        with cv.push(move(0, UP)):
            c = PAINT[s.team]
            # aerial: a spring and a wire
            cv.flat(LN(2.7, (-12, 95), (-14.4, 103), (-17, 108)), INK)
            cv.flat(LN(1.1, (-12, 95), (-14.4, 103), (-17, 108)), PALE)
            for i in range(4):
                cv.flat(LN(1.9, (-15 + i * .1, 95.4 + i * 1.7), (-9.6 - i * .3, 96.6 + i * 1.7)), INK)
                cv.flat(LN(.8, (-14.6 + i * .1, 95.5 + i * 1.7), (-10 - i * .3, 96.5 + i * 1.7)), PALE)
            cv.part(EL(-17.2, 108.4, 2.3, 2.3), '#ff4a2e', 1, ow=1.1, tex=0, bias=.3)
            cv.flat(EL(-17.8, 109.2, .8, .7), '#fff3c4')
            # the handle sticks out behind
            cv.part(P((-20, 88.4), (-33, 90.6), (-37, 93), (-38.4, 90), (-34, 86.4), (-20, 83.6)), DARK, 2.2, tex=.7, rust=RUST, ow=1.4)
            cv.flat(EL(-34.6, 89.6, 1.3, 1.1), INK)
            # the pan, upside down
            cv.part(SM((-22, 81), (-21, 92), (-17, 97.6), (-3, 99.4), (9, 97), (13.4, 91), (15.6, 81.6), (4, 84), (-9, 83.4)), c, 7, tex=.8, bias=.06, bump=1.15)
            cv.flat(LN(1.7, (-15.6, 93.6), (-9, 96.4), (-1, 97)), '#fff3dc', .75)
            chips(cv, (-20, 84, 13, 96), 15, 5, '#2d2322')
            chips(cv, (-20, 84, 13, 96), 9, 9, BONEC, .8, .7)
            cv.part(P((-24.4, 79.6), (-24, 83.4), (-9, 86.2), (5, 86.4), (18, 83.6), (17.6, 79.8), (5, 82.6), (-9, 82.4)), c, 2.2, tex=.6, ow=1.4, bias=.12)
            # a dent
            cv.flat(LN(1.2, (3, 95), (6.6, 91.4), (5, 88.6)), INK, .7)
            weld(cv, [(10.6, 83.2), (15, 82), (18.6, 80)], 1.25)

    def brow(s, cv):
        """A visor over the lamp: it makes him look angry even when he is not."""
        with cv.push(move(0, UP)):
            cv.part(P((2, 82.4), (3, 87), (12, 86.8), (25.6, 80.8), (27.4, 76.4), (24, 76), (13, 81.4)), DARK, 2, tex=.7, rust=RUST, ow=1.4, bias=.06)
            rivets(cv, [(6.4, 84.6), (22.8, 79)], .75)

    def lamp(s, cv, kind):
        """The near eye: a miner's lamp with a shutter."""
        o, r = 1.7, 8.2
        if kind in ('open', 'wide', 'half'):
            if kind == 'wide':
                for i in range(12):
                    t = math.radians(i * 30 + 8)
                    cv.flat(LN(1.5, (10.6 * math.cos(t), 10.6 * math.sin(t)), (13.8 * math.cos(t), 13.8 * math.sin(t))), '#ff6a3a')
                r = 9.1
            cv.flat(EL(0, 0, r + o, r + o), INK)
            cv.flat(EL(0, 0, r, r), '#8d1410')
            cv.flat(EL(.2, .2, r * .84, r * .84), '#d8281a')
            cv.flat(EL(.4, .3, r * .60, r * .60), '#ff5a2e')
            for i in range(3):        # rings of the lens
                cv.flat(LN(.55, *[(r * (.9 - i * .19) * math.cos(t), r * (.9 - i * .19) * math.sin(t)) for t in np.linspace(3.5, 5.6, 12)]), '#5d0d0b', .8)
            cv.flat(SM((-5.6, 2.4), (-3.4, 5.6), (.6, 6.6), (-1.8, 4.4), (-4, 1.6)), '#ffc9a0', .9)
            if kind == 'half':
                t = np.linspace(math.radians(168), math.radians(-6), 16)
                lid = [((r + .8) * math.cos(a), (r + .8) * math.sin(a)) for a in t]
                cv.part(P(*lid, (0, 1.6)), IRON, 1.6, ow=.9, tex=.7, rust=RUST)
                cv.flat(LN(2, (-r - .5, 1.9), (0, 2), (r + .5, -.6)), INK)
        elif kind == 'shut':
            cv.part(EL(0, 0, r + .4, r + .4), IRON, 2.2, ow=1.4, tex=.8, rust=RUST)
            for y in (-3.2, 0, 3.2):
                w = math.sqrt(max(0, 60 - y * y))
                cv.flat(LN(1.5, (-w, y), (w, y - .4)), INK)
            cv.flat(LN(.7, (-5.4, -.1), (5.4, -.5)), '#ff5a2e')
        else:
            cv.flat(EL(0, 0, r + o, r + o), INK)
            cv.flat(EL(0, 0, r, r), '#4d0f0d')
            if kind == 'joy':
                q = [(-5, -1.8), (-2.4, 3), (0, 4), (2.4, 3), (5, -1.8)]
            else:
                q = [(-4.6, 4), (3.8, .4), (-4.6, -3.8)]
            cv.flat(LN(3.4, *q), '#d8281a')
            cv.flat(LN(1.7, *q), '#ffb070')
            if kind == 'pain':          # the glass is cracked
                for a in ((-2, 7), (6.6, -3.4), (3, -7)):
                    cv.flat(LN(.7, (1, .6), (a[0] * .5 + .6, a[1] * .5 - .5), a), '#ffd9a0', .8)

    def spot(s, cv):
        """The filament: the bright point that looks at you."""
        cv.flat(EL(0, 0, 3.1, 3.1), '#ff9a4a')
        cv.flat(EL(0, 0, 2.2, 2.2), '#fff3c4')

    def drill(s, cv, turn):
        """The nose: a drill, seen in three positions of one turn."""
        with cv.push(move(0, UP)):
            tip, L, R = 65, 41.4, 6.9
            cv.part(P((37.4, 74.2), (42.4, 74.6), (43.2, 57.6), (38, 58)), DARK, 2.2, tex=.6, rust=RUST, ow=1.5)
            cone = P((42, 66 + R), (47, 66 + R * .92), (tip, 66), (47, 66 - R * .92), (42, 66 - R))
            cv.part(cone, PALE, 4, tex=.5, ow=1.5, bias=.04, bump=1.2)
            for i in range(-1, 5):          # the flutes wander to the tip
                x = L + (i + turn / 3) * 5.4
                h = lambda q: R * max(0, min(1, (tip - q) / (tip - 45)))
                a, b = x, x + 4.6
                if b < 42 or a > tip - 1.5:
                    continue
                a, b = max(a, 42), min(b, tip - .4)
                cv.flat(P((a, 66 + h(a)), (a + 2.1, 66 + h(a + 2.1)), (b + 1.6, 66 - h(b + 1.6)), (b, 66 - h(b))), INK, .92, clip=True)
            cv.flat(LN(.9, (44, 70), (tip - 7, 67.2)), '#fffbe8', .8, clip=True)

    # ---------------- body ----------------

    BODY = SM((-20.6, 25), (-26, 32), (-28, 45), (-25.6, 58), (-16, 66.6), (0, 69), (14, 66), (23, 57), (25.6, 44), (24, 32), (18.6, 25), (9, 21.4), (-1, 20.6), (-12, 21.4))

    def torso(s, cv):
        c = PAINT[s.team]
        cv.part(s.BODY, BOILER, 9, tex=1, rust=RUST, bias=.17, bump=1.0)
        # the painted shoulder of the boiler, and what is left of the paint
        cv.part(SM((-25.4, 57), (-16, 66.8), (0, 69), (14, 66), (22.6, 57.4), (18, 53), (0, 51.6), (-18, 52.4)), c, 5, tex=.8, ink=False, clip=True, bias=.1)
        cv.flat(LN(1.5, (-26.4, 54.6), (-14, 52), (0, 51.2), (14, 52), (25, 55)), INK, .95, clip=True)
        chips(cv, (-24, 54, 22, 67), 26, 3, '#5a4a40')
        chips(cv, (-24, 53, 22, 58), 12, 8, '#8b6a50', .9, 1.3)
        # hoops
        for y, w in ((48, 28.4), (27, 25)):
            p = [(x, y - 1.6 * (1 - (x / w) ** 2)) for x in np.linspace(-w, w - 1, 9)]
            cv.part(LN(4.4, *p), IRON, 1.8, tex=.6, rust=RUST, ow=1.2, clip=True, bias=.1)
            rivets(cv, [(x, y - 1.6 * (1 - (x / w) ** 2)) for x in np.linspace(-w + 4.6, w - 5, 8)], .85)
        # a seam down the side
        weld(cv, [(-17.6, 45), (-18.4, 38), (-17.4, 30)], 1.25)
        # rust running down
        for x, y, L in ((-23, 45, 9), (-7.4, 45, 5), (22, 45, 9), (-9, 24.6, 3)):
            cv.flat(LN(1.5, (x, y), (x + .4, y - L)), '#7a3d1c', .6, clip=True)
        # the furnace door: a grate with fire behind it
        fx, fy = 7.6, 37.4
        cv.part(EL(fx, fy, 11.2, 10.8), DARK, 2.4, tex=.6, rust=RUST, ow=1.5, bias=.1)
        cv.flat(EL(fx, fy, 8.6, 8.2), INK)
        cv.flat(EL(fx, fy - .3, 7.8, 7.4), EMBER)
        cv.flat(SM((fx - 7, fy - 3.4), (fx - 5.4, fy + 3.2), (fx - 3.4, fy + .4), (fx - 1, fy + 6), (fx + 1.4, fy + 1.2), (fx + 3.6, fy + 4.6), (fx + 6.8, fy - 2.6), (fx, fy - 7)), GLOW, 1, clip=True)
        cv.flat(SM((fx - 5, fy - 4.2), (fx - 1.6, fy + 2.4), (fx + .6, fy - 1), (fx + 3.2, fy + .8), (fx + 5, fy - 4.4), (fx, fy - 6.6)), HOT, 1, clip=True)
        for x in (-4.2, 0, 4.2):
            h = math.sqrt(72 - x * x)
            cv.flat(LN(1.9, (fx + x, fy - h + .6), (fx + x, fy + h - .8)), INK)
        rivets(cv, [(fx + 9.9 * math.cos(math.radians(t)), fy + 9.5 * math.sin(math.radians(t))) for t in (35, 90, 145, 215, 270, 325)], .75)
        cv.part(P((fx - 14.6, fy + 3.6), (fx - 9.8, fy + 3.6), (fx - 9.8, fy - 3.6), (fx - 14.6, fy - 3.6)), IRON, 1.4, ow=1, tex=.6, rust=RUST, bias=.1)   # hinge
        # a pressure gauge that has gone all the way round
        gx, gy = -13.6, 40.4
        cv.part(EL(gx, gy, 5.4, 5.4), DARK, 1.6, ow=1.2, tex=.4, bias=.1)
        cv.flat(EL(gx, gy, 4.1, 4.1), '#f4e8c8')
        cv.flat(P((gx, gy), (gx + 3.9, gy + .6), (gx + 3.6, gy - 1.7), (gx + 2.1, gy - 3.4)), '#d2342a', .95)
        cv.flat(LN(1, (gx, gy), (gx + 2.7, gy - 2)), INK)
        for t in (60, 110, 160, 210):
            a = math.radians(t)
            cv.flat(LN(.55, (gx + 3.7 * math.cos(a), gy + 3.7 * math.sin(a)), (gx + 2.7 * math.cos(a), gy + 2.7 * math.sin(a))), INK)

    def collar(s, cv):
        """The rim of the boiler, and the wires that go from the head into it."""
        with cv.push(move(0, UP)):
            for q, c in ((((-16, 60), (-22, 52), (-20, 43), (-13, 38)), '#b3261c'), (((-12, 61), (-17.6, 53), (-13.6, 45), (-6, 41)), '#d9a02c'), (((-8, 61), (-9, 53), (-3, 48.6), (4, 48)), '#3a3536')):
                p = smooth_open(q)
                cv.flat(LN(3.9, *p), INK)
                cv.flat(LN(2.1, *p), c)
                cv.flat(LN(.6, *[(x - .4, y + .5) for x, y in p]), '#fff3dc', .5)
            cv.part(P((-18.6, 55.6), (-17.4, 60.4), (-6, 57), (6, 56.6), (17, 59.4), (19.6, 54.8), (7, 51.4), (-7, 51.6)), IRON, 2.6, tex=.7, rust=RUST, ow=1.5, bias=.05)
            rivets(cv, [(-13.6, 57), (-4.6, 54.6), (4.6, 54.4), (13.4, 56.4)], .9)

    def pack(s, cv):
        """Two exhaust pipes out of his back."""
        for dx, top, w in ((-7.4, 78, 6.6), (.8, 69, 6.2)):
            cv.part(LN(w, (-16 + dx * .2, 34 - dx * .3), (-27 + dx, 36), (-29.4 + dx, 42), (-29.4 + dx, top - 5)), IRON, 2.8, tex=.8, rust=RUST, ow=1.5)
            cv.flat(LN(1, (-30.8 + dx, 44), (-30.8 + dx, top - 8)), '#fff3dc', .4)
            cv.part(P((-34 + dx, top - 6), (-24.8 + dx, top - 6), (-23.6 + dx, top), (-35.2 + dx, top)), DARK, 1.6, tex=.6, rust=RUST, ow=1.3)
            cv.flat(EL(-29.4 + dx, top - .2, 4.6, 1.3), INK)
            cv.flat(EL(-29.4 + dx, top - .6, 3, .7), EMBER, .9)
            cv.part(ring_(-29.4 + dx, 52, w + 2.4), DARK, 1, ow=1)

    # ---------------- limbs ----------------

    def armN(s, cv):
        """An arm off an excavator: the painted jib, the bright rod of the ram, a hose."""
        c = PAINT[s.team]
        cv.part(LN(5, (12, -.4), (33, 0)), PALE, 1.8, ow=1.4, tex=.4, bias=.1)
        cv.flat(LN(1, (13, 1), (31, 1.2)), '#fffbe8', .8)
        cv.part(P((26, 4.8), (36.5, 5.2), (37.5, 0), (36.5, -5.2), (26, -4.8), (24, 0)), DARK, 2, ow=1.3, tex=.7, rust=RUST)
        rivets(cv, [(30.6, 0)], 1.2)
        cv.part(P((-3, 7.4), (9, 7.2), (18, 5.4), (19.6, 0), (18, -5.4), (9, -7.2), (-3, -7.4), (-7.6, -4), (-8.4, 0), (-7.6, 4)), c, 4.6, tex=.8, ow=1.6, bias=.05)
        chips(cv, (-7, -6, 18, 6), 14, 4, '#54463e')
        cv.flat(LN(1.9, (8.4, 7), (8.4, -7)), BONEC, .95, clip=True); cv.flat(LN(1.9, (12, 6.6), (12, -6.6)), BONEC, .95, clip=True)
        bolt(cv, 0, 0, 3.7, 10)
        p = smooth_open(((3, -5.6), (12, -8.8), (22, -7.4), (29, -3.6)))
        cv.flat(LN(2.9, *p), INK); cv.flat(LN(1.3, *p), '#4d4648')

    def armF(s, cv):
        """The other arm is his own, and it itches."""
        n = 9
        up = [(32 * i / (n - 1), 4.6 + .7 * math.sin(math.pi * i / (n - 1))) for i in range(n)]
        cv.part(P(*up, *[(x, -y) for x, y in reversed(up)], (-4, -3), (-5, 0), (-4, 3)), FUR, 4, tex=1, bias=.05, bump=.8)
        r = random.Random(5)
        for i in range(28):
            x, y = r.uniform(1, 30), r.uniform(-2.6, 3)
            cv.flat(LN(.6, (x, y), (x + r.uniform(2, 4), y - .8)), FURL if i % 2 else '#241a14', .6)
        cv.part(P((16, 5.8), (25, 5.8), (24.4, -5.8), (15.4, -5.8)), '#e6dac0', 2, ow=1, tex=.9)
        for x in (17.6, 20.4, 23):
            cv.flat(LN(.7, (x + .6, 5.4), (x - 1.2, -5.4)), INK, .6)
        cv.flat(SM((18, 1.6), (20, 3), (22, 1.6), (21, -.6), (18.6, -.8)), '#a3271f', .75, clip=True)

    def leg(s, cv):
        """A pipe with a sleeve."""
        cv.part(LN(8, (0, 0), (18, 0)), IRON, 2.4, ow=1.5, tex=.8, rust=RUST)
        cv.flat(LN(1, (1, 2), (16, 2)), '#fff3dc', .5)
        cv.part(P((6, 5.8), (11.6, 5.8), (11.6, -5.8), (6, -5.8)), DARK, 1.6, ow=1.2, tex=.6, rust=RUST)
        rivets(cv, [(8.8, 2.6), (8.8, -2.6)], .8)

    def boot(s, cv):
        """Not a boot at all: a zinc tub full of concrete, and he stands in it."""
        # the back rim and the concrete
        cv.part(SM((-26, 18), (-18, 21.6), (-13, 24.6), (-7, 22), (1, 22.4), (7, 23), (12, 25), (17, 21.8), (24, 19.6), (28, 17.4), (12, 14), (-10, 14)), '#b3ada2', 3.4, tex=1.2, ow=1.5, bias=.05)
        r = random.Random(8)
        for i in range(26):
            x, y = r.uniform(-22, 24), r.uniform(16.6, 22)
            cv.flat(EL(x, y, r.uniform(.4, 1), r.uniform(.3, .7)), '#6d675f' if i % 3 else '#e9e2d2', .9, clip=True)
        cv.flat(LN(.9, (-4, 22), (-1, 19.6), (-2.4, 17)), INK, .8, clip=True)
        # the tub
        T = P((-28.4, 17), (-24, 0), (25.4, 0), (30.4, 17), (12, 15), (-10, 15))
        cv.part(T, ZINC, 4.4, tex=.9, rust=RUST, bias=.2, ow=1.7, bump=1.0)
        for k in (.36, .66):            # beads pressed into the zinc
            y = 17 - 17 * k
            x0, x1 = -28.4 + 4.4 * k, 30.4 - 5 * k
            cv.flat(LN(1.4, (x0, y), (0, y - 1.7), (x1, y)), INK, .55, clip=True)
            cv.flat(LN(.9, (x0, y + 1.1), (0, y - .6), (x1, y + 1.1)), '#eef2ee', .6, clip=True)
        cv.part(LN(3.6, (-29.4, 17.4), (-10, 15.4), (12, 15.4), (31.4, 17.4)), ZINC, 1.4, tex=.4, ow=1.4, bias=.14)
        # handles, and concrete that ran over the edge
        for x, d in ((-27.4, -1), (29.4, 1)):
            q = [(x, 14.4), (x + 5 * d, 13.6), (x + 5.6 * d, 8.6), (x - 1.4 * d, 8.4)]
            cv.flat(LN(3.5, *q), INK); cv.flat(LN(1.4, *q), PALE)
        cv.part(SM((-15.4, 18), (-16, 11), (-14.4, 7.4), (-12.4, 10), (-11.6, 13.4), (-9.6, 11.6), (-8, 15), (-8, 18)), '#b3ada2', 1.8, tex=1, ow=1.1, bias=.08)
        cv.part(SM((14, 17.6), (14, 12.4), (15.6, 9.6), (17.4, 12.6), (18.4, 17.6)), '#b3ada2', 1.6, tex=1, ow=1.1, bias=.08)

    def hand(s, cv, kind):
        """A grab with three steel fingers."""
        def finger(a, L=1.0, bend=26):
            x0, y0 = 4.2 * math.cos(math.radians(a)), 4.2 * math.sin(math.radians(a))
            m = (x0 + 6.4 * L * math.cos(math.radians(a)), y0 + 6.4 * L * math.sin(math.radians(a)))
            t = (m[0] + 6.6 * L * math.cos(math.radians(a - bend)), m[1] + 6.6 * L * math.sin(math.radians(a - bend)))
            n = lambda q, w: (-math.sin(math.radians(q)) * w, math.cos(math.radians(q)) * w)
            u, v = n(a, 2.1), n(a - bend * .5, 1.7)
            cv.part(P((x0 + u[0], y0 + u[1]), (m[0] + v[0], m[1] + v[1]), t, (m[0] - v[0], m[1] - v[1]), (x0 - u[0], y0 - u[1])), PALE, 1.5, ow=1.1, tex=.5, rust=RUST, bias=.1)
            cv.flat(EL(m[0], m[1], .7, .7), INK)
        if kind == 'open':
            finger(48, 1, 40); finger(2, 1.1, 8); finger(-44, 1, -40)
        elif kind == 'point':
            finger(-36, .7, 70); finger(-14, .75, 60); finger(6, 1.5, 4)
        cv.part(SM((-6.6, 4.2), (0, 6.2), (5, 4.8), (6.4, 0), (4.8, -4.8), (0, -6.2), (-6.6, -4.2)), DARK, 3, ow=1.5, tex=.7, rust=RUST, bias=.05)
        if kind == 'fist':
            for y in (3.9, .1, -3.7):         # folded over the grip
                cv.part(P((1, y + 1.7), (7.4, y + 1.8), (11.4, y - .4), (7.4, y - 1.9), (1, y - 1.7)), PALE, 1.4, ow=1, tex=.5, rust=RUST, bias=.1)
        bolt(cv, -1.6, 0, 2.6, 20)


def smooth_open(q, n=8):
    """A curve through a few points, its ends included."""
    p = np.array([q[0], *q, q[-1]], float)
    out = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
        for k in range(n):
            t = k / n
            out.append(tuple(.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3)))
    return out + [tuple(p[-2])]


def ring_(x, y, w, h=1.8):
    return P((x - w / 2, y - h), (x + w / 2, y - h), (x + w / 2, y + h), (x - w / 2, y + h))


def scrap(cv):
    """What is left of him: the tub, the furnace door still glowing, a bent pipe, springs and bolts."""
    cv.part(SM((-36, 0), (-30, 8), (-18, 13), (-4, 15), (12, 14), (25, 10), (35, 0)), '#54494a', 6, tex=1.3, rust=RUST)
    cv.part(LN(6, (-27, 5), (-20, 17), (-23, 29)), IRON, 2.6, tex=.8, rust=RUST, ow=1.5)
    cv.flat(EL(-23.4, 30, 3.4, 1.4, 14), INK)
    with cv.push(move(17, 11) @ rot(-17)):
        cv.part(P((-15, 11), (-12, -6), (13, -6), (17, 11)), ZINC, 5, tex=.9, rust=RUST, ow=1.6)
        cv.part(LN(3, (-16, 11), (18, 11)), ZINC, 1.2, tex=.4, ow=1.2, bias=.14)
        cv.part(SM((-13, 12), (-6, 15), (2, 13.6), (9, 15.4), (15, 12)), '#b3ada2', 2, tex=1, ow=1.2)
    with cv.push(move(-7, 13) @ rot(12)):
        cv.part(EL(0, 0, 10.4, 9.8), DARK, 2.8, tex=.6, rust=RUST, ow=1.5)
        cv.flat(EL(0, 0, 7.4, 6.9), INK); cv.flat(EL(0, -.4, 6.5, 6), '#7a1d10'); cv.flat(SM((-5, -4), (-2, .6), (1, -2.4), (4.6, -1), (4, -5), (-1, -6)), GLOW, .9)
        for x in (-3.8, 0, 3.8):
            cv.flat(LN(2, (x, -6.6), (x, 6.6)), INK)
    p = [(3 + i * 1.9, 21 + (3.4 if i % 2 else -3.4) + i * .7) for i in range(8)]
    cv.flat(LN(3.2, *p), INK); cv.flat(LN(1.3, *p), PALE)
    bolt(cv, 28, 4.4, 4, 12); bolt(cv, -32, 3.6, 3.4, 40, DARK); bolt(cv, 2, 4, 3, 5)
    cv.part(P((-17, 1), (-6, 3), (-5, 6.4), (-17, 5)), IRON, 1.4, ow=1.1, tex=.7, rust=RUST)


SHARED = 'iron'
OWN = ('hat', 'torso', 'armN')          # painted in the colour of the team


def parts(team):
    """name -> (draw function, box, pivot), as in cast.parts; what is not painted belongs to both."""
    s = Iron(team)
    g = s.rig
    F = (-62, -8, 74, 124)
    q = dict(head=(s.head, F, g['neck']), jaw=(s.jaw, F, g['jaw']), hat=(s.hat, F, g['hat']), torso=(s.torso, F, (0, 18)), collar=(s.collar, F, (0, 18)), pack=(s.pack, F, g['pack']),
             leg=(s.leg, (-14, -14, 30, 14), (0, 0)), boot=(s.boot, (-44, -8, 46, 34), (0, 9)), brow=(s.brow, F, g['brow']),
             armN=(s.armN, (-16, -16, 48, 16), (0, 0)), armF=(s.armF, (-14, -14, 46, 14), (0, 0)), spot=(s.spot, (-8, -8, 8, 8), (0, 0)))
    for i in range(3):
        q[f'drill{i}'] = (lambda cv, i=i: s.drill(cv, i), F, g['hang'])
    for h in ('fist', 'open', 'point'):
        q['hand_' + h] = (lambda cv, h=h: s.hand(cv, h), (-22, -24, 30, 24), (0, 0))
    import cast
    for e in cast.EYES:
        q['eye_' + e] = (lambda cv, e=e: s.lamp(cv, e), (-17, -17, 17, 17), (0, 0))
        q['eye2_' + e] = (lambda cv, e=e: cast.eye(cv, e, 0, 0, *g['eye2R'], FUR, veins=6), (-16, -16, 16, 16), (0, 0))
    q['pupil'] = (lambda cv: cast.pupil(cv, 0, 0, 2.3, 2.6), (-8, -8, 8, 8), (0, 0))
    return q


def face(team, density, box=(-46, 44, 74, 122)):
    """The head with everything on it as one picture with alpha: (rgba, pivot in the middle)."""
    import build
    from comp import Comp
    q, g = parts(team), Iron.rig

    def sp(n):
        fn, b, piv = q[n]
        im, p, ppu = build.drawn(fn, b, .75, density, seed=9)
        return im, (p[0] + piv[0] * density, p[1] + piv[1] * density), ppu
    todo = [('torso', 0, 18), ('jaw', *g['jaw']), ('eye2_open', *g['eye2']), ('pupil', g['eye2'][0] + 1.4, g['eye2'][1] - .4), ('head', *g['neck']), ('eye_half', *g['eye']), ('spot', g['eye'][0] + 2, g['eye'][1] - 2.4),
            ('brow', *g['brow']), ('hat', *g['hat']), ('drill1', *g['hang']), ('collar', 0, 18)]
    im = []
    for bg in (0, 255):
        c = Comp(*box, density, (bg, bg, bg))
        for n, x, y in todo:
            c.sprite(sp(n), x, y)
        im.append(c.im)
    a = np.clip(1 - (im[1] - im[0]).mean(2) / 255, 0, 1)
    rgb = np.where(a[..., None] > 1 / 255, im[0] / np.maximum(a, 1e-3)[..., None], (13, 11, 12))
    out = np.clip(np.dstack([rgb, a * 255]), 0, 255).astype(np.uint8)
    return out, (out.shape[1] / 2, out.shape[0] / 2)
