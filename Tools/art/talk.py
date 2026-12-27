"""What the moles talk about: speech clouds of torn paper and the grim little pictures in them.
A picture is 100 x 100 with its centre at the origin. A cloud is drawn in world pixels, the tip of its tail at the origin."""
import random
import fx
import gear
import ui
from eng import *

RED, ORANGE, YELLOW, WHITE = '#d2342a', '#f0972e', '#fbe08a', '#fffbe8'
GOLD, BRASS, STEEL, DARK, BLACK = '#f2be2c', '#cf9d42', '#a8a49c', '#55524e', '#2a2427'
WOOD, GREEN, SLIME, CLOTH, PAPER = '#96683f', '#6f7f45', '#93d63c', '#f1e6cc', '#f3e6c6'
OW = 2.3


def shine(cv, *p, w=4, a=.85):
    cv.flat(LN(w, *p), WHITE, a)


# ---------------- signs ----------------

def rad(cv):
    """Danger: radiation."""
    cv.part([LN(17, (0, 33), (39, -34), (-39, -34), (0, 33)), P((0, 33), (39, -34), (-39, -34))], GOLD, 8, tex=.45, ow=OW + .5, bias=.19, bump=.8)
    cv.flat(LN(3.4, (0, 35), (40.5, -35), (-40.5, -35), (0, 35)), INK)
    gear.trefoil(cv, 0, -12, 23, INK, 60)


def bio(cv):
    """Danger: disease. Three claws round a ring."""
    cv.part(P((0, 48), (48, 0), (0, -48), (-48, 0)), ORANGE, 8, tex=.45, ow=OW + .5, bias=.18, bump=.8)
    at = lambda r, i: (r * math.cos(math.radians(90 + 120 * i)), r * math.sin(math.radians(90 + 120 * i)) - 1)
    for i in range(3):
        cv.flat(EL(*at(12.5, i), 14.5, 14.5), INK)
    for i in range(3):
        cv.flat(EL(*at(16.5, i), 10.4, 10.4), ORANGE)
        x, y = at(1, i); u, v = at(30, i)
        cv.flat(LN(5, at(20, i), at(30, i)), ORANGE)
    cv.flat(EL(0, -1, 4.2, 4.2), ORANGE)
    for i in range(3):
        cv.flat(LN(2.6, (0, -1), at(9, i)), ORANGE)
    t = np.linspace(0, 6.2832, 28)
    cv.flat(LN(3.4, *[(11.5 * math.cos(a), 11.5 * math.sin(a) - 1) for a in t]), INK)


def aim(cv):
    """Somebody is in the sights."""
    t = np.linspace(0, 6.2832, 40)
    ring = LN(8, *[(29 * math.cos(a), 29 * math.sin(a)) for a in t])
    cv.part([ring] + [LN(8, (17 * x, 17 * y), (45 * x, 45 * y)) for x, y in ((1, 0), (-1, 0), (0, 1), (0, -1))], RED, 4, tex=.3, ow=OW, bias=.16)
    cv.part(EL(0, 0, 5.4, 5.4), RED, 2, tex=.2, ow=OW - .4, bias=.2)


# ---------------- the dead ----------------

def _skull(cv, y=4, k=1.0, col=CLOTH):
    with cv.push(move(0, y) @ scale(k)):
        cv.part([SM((-25, 0), (-24, 18), (-13, 31), (0, 34), (13, 31), (24, 18), (25, 0), (16, -10), (-16, -10)), SM((-14, -6), (-13, -24), (0, -27), (13, -24), (14, -6))], col, 9, tex=.45, ow=OW, bias=.1)
        for s in (1, -1):
            cv.flat(SM((4 * s, 1), (6 * s, 9), (15 * s, 12), (20 * s, 4), (15 * s, -4), (7 * s, -5)), INK)
        cv.flat(P((-4, -9), (4, -9), (0, -1)), INK)
        for q in (-6.4, 0, 6.4):
            cv.flat(LN(2.4, (q, -14), (q, -25)), INK)


def _face(cv, col, holes):
    """A tiny skull, flat, for labels."""
    cv.flat([SM((-25, 0), (-24, 18), (-13, 31), (0, 34), (13, 31), (24, 18), (25, 0), (16, -10), (-16, -10)), P((-13, -6), (-12, -25), (12, -25), (13, -6))], col)
    for s in (1, -1):
        cv.flat(EL(11 * s, 4, 8, 8.6), holes)
    cv.flat(P((-4.4, -10), (4.4, -10), (0, -1)), holes)
    for q in (-6.4, 6.4):
        cv.flat(LN(3.6, (q, -15), (q, -26)), holes)


def bones(cv):
    """Skull and crossed bones."""
    for s in (1, -1):
        a, b = (-38 * s, -36), (38 * s, 14)
        cv.part([LN(9, a, b)] + [EL(x + u, y + v, 6.4, 6.4) for (x, y), q in ((a, -1), (b, 1)) for u, v in ((q * s * 5, q * -4), (q * s * -1, q * 7))], CLOTH, 5, tex=.4, ow=OW, bias=.1)
    _skull(cv, 9, .98)


def grave(cv):
    cv.part(SM((-25, -36), (-25, 14), (-20, 32), (0, 42), (20, 32), (25, 14), (25, -36), (0, -37)), STEEL, 9, tex=1.0, ow=OW, bias=.06)
    cv.flat(LN(6.4, (0, 28), (0, -12)), INK); cv.flat(LN(6.4, (-12, 15), (12, 15)), INK)
    cv.flat(LN(2, (12, -4), (7, -13), (12, -19), (9, -26)), INK)
    cv.part(SM((-42, -44), (-37, -32), (-16, -27), (8, -29), (31, -26), (42, -36), (44, -44), (0, -47)), '#6b5140', 5, tex=1.1, ow=OW, bias=.05)
    for x, h in ((-33, 12), (-28, 16), (30, 15), (35, 10)):
        cv.part(P((x - 3, -34), (x + 2.6, -34), (x + 1, -34 + h)), GREEN, 1.4, ow=1.2, bias=.1)


def coffin(cv):
    with cv.push(rot(-24)):
        cv.part(P((-11, 46), (11, 46), (25, 20), (13, -46), (-13, -46), (-25, 20)), WOOD, 7, tex=1.0, ow=OW, bias=.12)
        cv.flat(LN(2, (-8, 40), (8, 40), (19.5, 19), (9.5, -40), (-9.5, -40), (-19.5, 19), (-8, 40)), INK, .85)
        cv.part([LN(6.6, (0, 31), (0, -6)), LN(6.6, (-10, 19), (10, 19))], YELLOW, 2, tex=.2, ow=1.5, bias=.2)


# ---------------- iron ----------------

def ak(cv):
    """The best known of all rifles."""
    with cv.push(rot(27) @ move(-1, 1) @ scale(1.12)):
        cv.part(P((-20, 6), (-20, -3), (-32, -10), (-47, -14), (-48, -1), (-31, 4)), WOOD, 4, tex=.8, ow=1.9, bias=.14)     # stock
        cv.part(P((-13, -2), (-8, -2), (-10, -17), (-17, -17)), WOOD, 2.4, tex=.8, ow=1.8, bias=.12)                        # grip
        cv.part(SM((0, -1), (10, -1), (13, -11), (20, -22), (12, -27), (3, -16)), '#7d4a2c', 3.4, tex=.6, ow=1.9, bias=.14)  # the bent magazine
        for a, b in (((3, -9), (12, -9)), ((6, -16), (15, -16)), ((10, -22), (17, -21))):
            cv.flat(LN(1.4, a, b), INK, .8)
        cv.part(P((14, 3), (14, -1), (44, 0), (44, 3)), DARK, 1.6, ow=1.8, bias=.2)                                         # barrel
        cv.part(P((44, 4), (44, -1), (49, -1), (49, 4)), DARK, 1.2, ow=1.6, bias=.2)
        cv.part(P((36, 3), (38, 13), (41, 13), (41, 3)), DARK, 1.2, ow=1.6, bias=.2)                                        # sight
        cv.part(P((14, 5), (14, 9), (30, 9), (32, 5)), WOOD, 1.6, tex=.6, ow=1.6, bias=.16)
        cv.part(P((14, -3), (14, 4), (31, 4), (31, -2)), WOOD, 2, tex=.8, ow=1.8, bias=.14)
        cv.part(P((-22, 7), (-21, -3), (15, -3), (15, 7), (8, 10), (-18, 10)), '#6d6963', 3, tex=.6, ow=1.9, bias=.14)       # receiver
        cv.flat(LN(1.4, (-14, 3), (4, 3)), INK, .8); cv.flat(LN(2, (-6, -3), (-6, -8), (1, -8), (1, -3)), INK)


def bullet(cv):
    for x, y in ((-26, -3), (0, 4), (26, -3)):
        with cv.push(move(x, y)):
            cv.part(P((-10, -40), (10, -40), (10, -34), (8, -31), (10, -27), (10, 10), (-10, 10), (-10, -27), (-8, -31), (-10, -34)), BRASS, 4, tex=.4, ow=OW, bias=.13)
            cv.part(SM((-9.4, 9), (-9, 22), (-5, 33), (0, 40), (5, 33), (9, 22), (9.4, 9), (0, 8)), '#b9603a', 4, tex=.4, ow=OW, bias=.12)
            shine(cv, (-5, -22), (-5, 4), w=2.6)


def grenade(cv):
    with cv.push(rot(-14) @ move(1, -4)):
        cv.part(SM((-24, -10), (-21, 9), (-10, 19), (10, 19), (21, 9), (24, -10), (15, -33), (0, -38), (-15, -33)), GREEN, 9, tex=.7, ow=OW, bias=.13)
        for q in (-11, 0, 11):
            cv.flat(LN(2.4, (q * .8, 18), (q * 1.12, -8), (q * .8, -35)), INK, .85)
        for y, w in ((6, 21), (-8, 23), (-22, 20)):
            cv.flat(LN(2.4, (-w, y), (0, y - 2), (w, y)), INK, .85)
        cv.part(P((-9, 18), (9, 18), (8, 29), (-8, 29)), DARK, 2.4, ow=1.8, bias=.18)
        cv.part(P((-8, 28), (12, 30), (26, 20), (31, 2), (26, 0), (20, 14), (9, 22), (-8, 22)), STEEL, 2.4, ow=1.8, bias=.12)
        t = np.linspace(0, 6.2832, 24)
        cv.part(LN(4.6, *[(-20 + 9.6 * math.cos(a), 32 + 9.6 * math.sin(a)) for a in t]), STEEL, 1.6, ow=1.6, bias=.2)


def knife(cv):
    with cv.push(rot(-45)):
        cv.part(P((-9, -6), (-9, 30), (-4, 44), (9, 54), (9, -6)), STEEL, 5, tex=.5, ow=OW, bias=.15)
        cv.flat(P((-9, -4), (-3.4, -4), (-3.4, 31), (1, 44), (-4, 43), (-9, 30)), WHITE, .8)
        for i in range(4):
            cv.flat(P((9.6, 2 + i * 9), (3.6, 6.5 + i * 9), (9.6, 11 + i * 9)), INK)
        cv.part(P((-18, -6), (18, -6), (17, -14), (-17, -14)), DARK, 2, ow=2, bias=.18)
        cv.part(SM((-7, -13), (-8, -30), (-7, -44), (0, -49), (7, -44), (8, -30), (7, -13)), '#7a3b26', 4, tex=.7, ow=OW, bias=.1)
        for y in (-22, -31, -40):
            cv.flat(LN(2, (-7, y), (7, y - 2)), INK, .8)


def axe(cv):
    with cv.push(rot(-32) @ move(-6, 0)):
        cv.part(P((-5, -48), (5, -48), (6, 40), (-4, 41)), WOOD, 3.4, tex=.9, ow=OW, bias=.13)
        cv.part(SM((-9, 37), (-9, 13), (5, 12), (19, 6), (33, -8), (37, 14), (34, 43), (17, 36)), STEEL, 6, tex=.6, ow=OW, bias=.12)
        cv.part(P((-10, 37), (-10, 13), (7, 13), (7, 37)), RED, 3, tex=.6, ow=1.8, bias=.12)
        cv.flat(SM((33, -5), (36, 14), (33.4, 40), (28, 37), (30, 14), (28, 0)), WHITE, .85)


def saw(cv):
    p = []
    n = 11
    for i in range(n):
        t = 6.2832 * i / n
        p += [(46 * math.cos(t), 46 * math.sin(t)), (33 * math.cos(t + .12), 33 * math.sin(t + .12)), (33 * math.cos(t + .42), 33 * math.sin(t + .42))]
    cv.part(P(*p), STEEL, 8, tex=.7, ow=OW, bias=.13)
    cv.flat(EL(0, 0, 9.5, 9.5), INK); cv.part(EL(0, 0, 6, 6), PAPER, 1, tex=0, ow=0, ink=False, bias=.2)
    for i in range(3):
        a = 6.2832 * i / 3 + .5
        cv.flat(LN(2.6, *[(22 * math.cos(a + q), 22 * math.sin(a + q)) for q in np.linspace(0, 1.1, 8)]), INK, .8)


def tank(cv):
    with cv.push(move(0, -3)):
        cv.part(P((2, 21), (44, 29), (45, 23), (4, 12)), DARK, 2, ow=2, bias=.2)
        cv.part(P((43, 31), (49, 32), (50, 22), (44, 21)), DARK, 1.4, ow=1.8, bias=.2)
        cv.part(SM((-23, 6), (-20, 26), (-5, 32), (10, 28), (17, 6)), GREEN, 6, tex=.8, ow=OW, bias=.1)
        cv.part(P((-42, -4), (-34, 9), (35, 9), (44, -4), (38, -14), (-38, -14)), GREEN, 5, tex=.8, ow=OW, bias=.1)
        cv.part(SM((-45, -18), (-37, -8), (37, -8), (45, -18), (35, -34), (-35, -34)), BLACK, 5, tex=.5, ow=OW, bias=.16)
        for x in (-29, -10, 10, 29):
            cv.part(EL(x, -21, 8.4, 8.4), STEEL, 3, tex=.5, ow=1.5, bias=.1); cv.flat(EL(x, -21, 2.6, 2.6), INK)
        with cv.push(move(-4, 15) @ scale(.30)):
            _face(cv, CLOTH, INK)


# ---------------- fire ----------------

def boom(cv):
    with cv.push(scale(.45)):
        fx.boom(cv, 1)


def bomb(cv):
    cv.part(SM((13, 12), (24, 25), (35, 25), (39, 34), (36, 32), (26, 30), (15, 21)), '#8a7355', 2, ow=1.6, bias=.15)
    cv.part(EL(-7, -11, 32, 32), '#3a3437', 12, tex=.4, ow=OW, bias=.18)
    cv.part(P((5, 13), (17, 3), (25, 13), (13, 23)), '#3a3437', 3, ow=OW, bias=.24)
    cv.flat(SM((-27, 1), (-20, 11), (-11, 14), (-13, 9), (-20, 4), (-23, -4)), WHITE, .95)
    with cv.push(move(38, 34)):
        cv.flat(gear.star(0, 0, 19, 8, 8, 3), INK); cv.flat(gear.star(0, 0, 14.6, 6, 8, 3), ORANGE); cv.flat(gear.star(0, 0, 8, 4, 7, 5), WHITE)


def flame(cv):
    with cv.push(move(-1, -47) @ scale(1.52, 1.5)):
        fx.flame(cv, 1)


def mush(cv):
    """The cloud over the great bomb."""
    cap = [EL(-22, 14, 21, 18), EL(0, 24, 25, 21), EL(22, 14, 21, 18), EL(-34, 8, 12, 11), EL(34, 8, 12, 11), EL(0, 10, 28, 14)]
    cv.part(SM((-11, 6), (-9, -18), (-20, -38), (-38, -44), (38, -44), (20, -38), (9, -18), (11, 6)), ORANGE, 5, tex=.5, ow=OW, bias=.1)
    cv.flat(SM((-4, 2), (-3, -20), (-10, -40), (10, -40), (3, -20), (4, 2)), YELLOW)
    cv.part([EL(0, -9, 24, 6.4)], RED, 2, tex=.4, ow=1.9, bias=.16)
    cv.part(cap, RED, 9, tex=.4, ow=OW, bias=.1)
    cv.flat([EL(-21, 19, 14, 11), EL(1, 30, 17, 12), EL(20, 19, 12, 10)], ORANGE)
    cv.flat([EL(-20, 23, 7.6, 6), EL(-1, 34, 10, 7)], YELLOW)


def rocket(cv):
    with cv.push(rot(-42) @ move(0, 2)):
        with cv.push(move(0, -17) @ scale(.42, -.56)):
            fx.flame(cv, 2)
        for s in (1, -1):
            cv.part(P((8 * s, 4), (22 * s, -12), (22 * s, -20), (7 * s, -13)), RED, 3, tex=.4, ow=2, bias=.13)
        cv.part(SM((-11, -14), (-13, 8), (-9, 28), (0, 45), (9, 28), (13, 8), (11, -14), (0, -17)), CLOTH, 6, tex=.6, ow=OW, bias=.12)
        cv.part(SM((-9.6, 25), (-5, 38), (0, 45.6), (5, 38), (9.6, 25), (0, 22)), RED, 3, tex=.4, ow=1.6, bias=.14)
        cv.part(EL(0, 9, 5, 5), DARK, 1.4, ow=1.6, bias=.1)


def clock(cv):
    """Three sticks and a clock: not much time left."""
    for x in (-20, 0, 20):
        cv.part(SM((x - 9.4, -40), (x - 9.4, 24), (x - 7, 29), (x + 7, 29), (x + 9.4, 24), (x + 9.4, -40), (x, -42)), RED, 4, tex=.6, ow=OW, bias=.12)
    cv.part(P((-31, -26), (31, -26), (31, -34), (-31, -34)), BLACK, 2, ow=1.4, bias=.2)
    cv.part(LN(3, (-18, 28), (-24, 41), (-6, 45), (4, 36)), '#3f8fd0', 1, ow=1.4, bias=.2)
    cv.part(LN(3, (18, 28), (26, 40), (12, 46), (0, 34)), GOLD, 1, ow=1.4, bias=.2)
    cv.part(EL(0, 5, 23, 23), CLOTH, 6, tex=.3, ow=OW, bias=.16)
    for i in range(12):
        a = i * .5236
        cv.flat(LN(2.4, (16 * math.cos(a), 5 + 16 * math.sin(a)), (19.6 * math.cos(a), 5 + 19.6 * math.sin(a))), INK)
    cv.flat(LN(4, (0, 5), (0, 19)), INK); cv.flat(LN(4, (0, 5), (-9, 13)), RED); cv.flat(EL(0, 5, 3.6, 3.6), INK)


# ---------------- poison ----------------

def poison(cv):
    cv.part(P((-7, 22), (7, 22), (8, 37), (-8, 37)), GREEN, 2.6, ow=OW, bias=.14)
    cv.part(P((-8.6, 35), (8.6, 35), (7, 46), (-7, 46)), WOOD, 2.4, tex=.9, ow=2, bias=.14)
    cv.part(SM((-9, 23), (-25, 8), (-28, -16), (-22, -39), (0, -43), (22, -39), (28, -16), (25, 8), (9, 23)), GREEN, 9, tex=.5, ow=OW, bias=.12)
    cv.flat(SM((-24, -5), (-12, -1), (2, -6), (14, -2), (24, -5), (25, -18), (19, -36), (0, -39), (-19, -36), (-25, -18)), SLIME)
    cv.part(P((-18, 2), (18, 3), (17, -30), (-17, -31)), CLOTH, 2.4, tex=.4, ow=1.7, bias=.14)
    with cv.push(move(0, -16) @ scale(.43)):
        _face(cv, INK, CLOTH)
    shine(cv, (-20, 8), (-22, -3), w=4)


def acid(cv):
    """Drops that eat holes."""
    drop = lambda x, y, k: SM((x, y + 27 * k), (x - 8 * k, y + 9 * k), (x - 14 * k, -5 * k + y), (x - 9 * k, y - 16 * k), (x, y - 19 * k), (x + 9 * k, y - 16 * k), (x + 14 * k, y - 5 * k), (x + 8 * k, y + 9 * k))
    cv.part(P((-45, -22), (-24, -22), (-17, -34), (-5, -29), (4, -36), (16, -32), (24, -22), (45, -22), (44, -45), (-44, -45)), STEEL, 4, tex=1.0, ow=OW, bias=.14)
    cv.part(SM((-26, -18), (-10, -12), (8, -13), (27, -18), (19, -29), (4, -32), (-6, -26), (-17, -30)), SLIME, 4, tex=.3, ow=2, bias=.18)
    for x, y, k in ((-17, 15, .86), (17, 20, .98)):
        cv.part(drop(x, y, k), SLIME, 6, tex=.3, ow=OW, bias=.15)
        shine(cv, (x - 6 * k, y + 1), (x - 7.6 * k, y - 7 * k), w=3.6)
    for x, y, r in ((-35, -9, 4), (37, -7, 5)):
        cv.part(EL(x, y, r, r), SLIME, 1.4, ow=1.7, bias=.2)


def mask(cv):
    """A gas mask."""
    cv.part(SM((-34, 12), (-31, 33), (-14, 45), (14, 45), (31, 33), (34, 12), (27, -8), (17, -17), (-17, -17), (-27, -8)), '#4b4d42', 10, tex=.5, ow=OW, bias=.16)
    for s in (1, -1):
        cv.part(EL(15.4 * s, 16, 12.6, 13.4), DARK, 2, ow=2, bias=.14); cv.part(EL(15.4 * s, 16, 9, 9.8), '#b9dcc6', 4, tex=.2, ow=1, bias=.1)
        cv.flat(P((15.4 * s - 6, 17), (15.4 * s - 2, 23), (15.4 * s + 1, 23), (15.4 * s - 5, 14)), WHITE)
        cv.part(EL(23 * s, -13, 10, 8, 25 * s), '#4b4d42', 3, ow=2, bias=.16); cv.flat(LN(2, (18 * s, -9), (27 * s, -16)), INK)
    cv.part(P((-15, -7), (15, -7), (17, -26), (-17, -26)), '#4b4d42', 4, ow=2.1, bias=.16)
    cv.part(P((-16, -20), (16, -20), (18, -43), (-18, -43)), GREEN, 5, tex=.7, ow=OW, bias=.12)
    for y in (-27, -34):
        cv.flat(LN(2.2, (-17, y), (17, y)), INK, .85)


# ---------------- moods ----------------

def fist(cv):
    """A paw that has something to say."""
    fur, col = '#8d6a50', '#a57d5e'
    cv.part(P((-21, -47), (20, -47), (21, -18), (-22, -18)), RED, 5, tex=.6, ow=OW, bias=.12)
    cv.part(SM((-28, -20), (-30, 6), (-22, 18), (20, 18), (27, 4), (24, -18), (0, -25)), fur, 7, tex=.7, ow=OW, bias=.1)
    for i, x in enumerate((-22, -7.4, 7.2, 21)):
        cv.part(SM((x - 7.6, -2), (x - 8, 18), (x - 5, 29 + (i in (1, 2)) * 4), (x + 5, 29 + (i in (1, 2)) * 4), (x + 8, 18), (x + 7.6, -2), (x, -5)), col, 4, tex=.6, ow=2, bias=.12)
        cv.part(P((x - 3.6, -2), (x + 3.6, -2), (x + 1, -10)), CLOTH, 1, ow=1.3, bias=.2)
    cv.part(SM((-31, -4), (-27, 6), (-10, 3), (6, -3), (9, -11), (-6, -13), (-24, -15)), col, 4, tex=.6, ow=2, bias=.13)
    for a in (35, 62, 118, 145):
        x, y = math.cos(math.radians(a)), math.sin(math.radians(a))
        cv.flat(LN(4, (40 * x, 6 + 40 * y), (49 * x, 6 + 46 * y)), INK)


def grin(cv):
    """Two eyes and a lot of teeth in the dark."""
    for s in (1, -1):
        cv.part(P((8 * s, 15), (16 * s, 30), (41 * s, 38), (38 * s, 20), (26 * s, 11)), GOLD, 4, tex=.2, ow=OW + .5, bias=.14)
        cv.flat(EL(21 * s, 21, 4.4, 6.4), INK)
    m = [(-45, 8), (-30, -8), (-12, -14), (0, -15), (12, -14), (30, -8), (45, 8), (36, -22), (18, -37), (0, -41), (-18, -37), (-36, -22)]
    cv.part(SM(*m), '#4a0f10', 5, tex=.3, ow=OW + .5, bias=.1)
    for i in range(8):
        x = -35 + i * 10
        y = -14 + (x / 35.) ** 2 * 13.4
        cv.flat(P((x - 5, y + 2), (x + 5, y + 2), (x, y - 13 + abs(i - 3.5) * 1.2)), WHITE)
        x += 5
        if i < 7:
            y = -38 + (x / 35.) ** 2 * 15
            cv.flat(P((x - 4.6, y - 1), (x + 4.6, y - 1), (x, y + 11 - abs(i - 3) * .8)), WHITE)


def swear(cv):
    """What cannot be said in front of children."""
    t = np.linspace(.6, 2.35 * 6.2832, 60)
    cv.flat(LN(9.4, *[(-24 + 1.62 * a * math.cos(a), 21 + 1.62 * a * math.sin(a)) for a in t]), INK)
    cv.flat(LN(4.6, *[(-24 + 1.62 * a * math.cos(a), 21 + 1.62 * a * math.sin(a)) for a in t]), RED)
    with cv.push(move(21, 20) @ rot(-8)):
        for q in (-6.4, 6.4):
            cv.flat(LN(6.6, (q - 2.6, -21), (q + 2.6, 21)), INK); cv.flat(LN(6.6, (-19, q - .4), (19, q + .4)), INK)
    with cv.push(move(23, -26) @ rot(-10)):
        cv.part(P((-7.4, 21), (7.4, 21), (4, -4), (-4, -4)), RED, 2.4, tex=.2, ow=2, bias=.16); cv.part(EL(0, -13, 5.4, 5.4), RED, 2, tex=.2, ow=2, bias=.16)
    cv.part(gear.star(-20, -26, 22, 10, 5, 4), GOLD, 4, tex=.3, ow=2.1, bias=.12)


def bolt(cv):
    cv.part(P((8, 48), (-27, -4), (-5, -4), (-15, -48), (30, 10), (7, 10), (23, 48)), GOLD, 6, tex=.35, ow=OW + .4, bias=.13)
    cv.flat(P((8, 42), (-18, 1), (-9, 1), (15, 42)), WHITE, .85)


def bat(cv):
    w = [(0, 14), (6, 25), (9, 13), (20, 24), (47, 27), (38, 9), (40, -9), (27, -3), (19, -17), (9, -7), (0, -27)]
    cv.part(P(*w, *[(-x, y) for x, y in w[-2:0:-1]]), '#38303a', 6, tex=.4, ow=OW, bias=.17)
    for s in (1, -1):
        cv.flat(P((2 * s, 9), (8 * s, 13), (7 * s, 6)), RED); cv.flat(P((1.6 * s, 1), (4.8 * s, 1), (3.4 * s, -6)), WHITE)
        cv.flat(LN(2, (12 * s, 10), (28 * s, 20)), INK, .8); cv.flat(LN(2, (12 * s, 6), (33 * s, 6)), INK, .8)


def robot(cv):
    """The iron one."""
    cv.part(LN(5, (0, 32), (0, 41)), DARK, 1, ow=1.8, bias=.2); cv.part(EL(0, 44, 5.4, 5.4), RED, 1.6, tex=.2, ow=1.8, bias=.2)
    for s in (1, -1):
        cv.part(P((30 * s, 12), (39 * s, 9), (39 * s, -7), (30 * s, -10)), DARK, 2, ow=2, bias=.2)
    cv.part(SM((-30, 24), (-18, 34), (18, 34), (30, 24), (31, -14), (22, -36), (-22, -36), (-31, -14)), STEEL, 9, tex=.8, ow=OW, bias=.1)
    cv.flat(SM((-25, 17), (-23, 1), (-5, 3), (-3, 14), (-13, 19)), INK); cv.flat(SM((25, 17), (23, 1), (5, 3), (3, 14), (13, 19)), INK)
    for s in (1, -1):
        cv.flat(EL(14 * s, 9.6, 6.2, 5.4), RED); cv.flat(EL(14 * s, 10.4, 2.8, 2.6), YELLOW)
    cv.part(P((-19, -11), (19, -11), (17, -28), (-17, -28)), BLACK, 2, ow=1.4, bias=.1)
    for x in (-11.4, -3.8, 3.8, 11.4):
        cv.flat(P((x - 2.8, -13), (x + 2.8, -13), (x + 2.8, -26), (x - 2.8, -26)), CLOTH)


def dark(cv):
    """Somebody has switched off the sun."""
    with cv.push(scale(1.25)):
        ui.ICONS['dead'](cv)


ICONS = dict(rad=rad, bones=bones, ak=ak, boom=boom, bomb=bomb, knife=knife, grave=grave, fist=fist, bolt=bolt, poison=poison, coffin=coffin, grenade=grenade, flame=flame, mush=mush, grin=grin,
             axe=axe, bullet=bullet, rocket=rocket, aim=aim, mask=mask, bio=bio, tank=tank, clock=clock, saw=saw, swear=swear, bat=bat, acid=acid, robot=robot, dark=dark)


# ---------------- the clouds ----------------

STEP = 40       # from picture to picture, world pixels


def middle(n):
    """Where the middle of the pictures is, seen from the tip of the tail."""
    return (n * STEP * .5 + 1, 71)


def cloud(cv, n, loud):
    """Paper for n pictures. The tail points down to the left, to somebody's mouth."""
    cx, cy = middle(n)
    a, b = n * STEP / 2 + 5, 24
    r = random.Random(n * 7 + loud)
    if loud:
        q, k = [], n * 5 + 9
        for i in range(k):
            for j in (0, 1):
                t = 6.2832 * (i + .5 * j + r.uniform(-.07, .07)) / k
                c, s = math.cos(t), math.sin(t)
                e = 1 / (abs(c) ** 2.6 + abs(s) ** 2.6) ** (1 / 2.6)
                o = r.uniform(17, 24) if j == 0 else 5
                q.append((cx + (a + o) * e * c, cy + (b + o * .82) * e * s))
        body = [P(*q)]
        tail = P((0, 0), (17, 30), (13, 34), (24, 54), (46, 54), (31, 33), (35, 30))
        cv.part(body + [tail], INK, 1, tex=0, ow=3.4, emit=True)
        cv.part(body + [tail], PAPER, 6, tex=.2, ow=1.6, bias=.3, bump=.62)
    else:
        q = [P((cx - a, cy - b), (cx + a, cy - b), (cx + a, cy + b), (cx - a, cy + b))]
        k = n + 2
        for i in range(k):
            x = cx - a + 2 * a * (i + .5) / k
            for s in (1, -1):
                w = 2 * a / k * .5 + r.uniform(5, 8)
                q.append(EL(x + r.uniform(-3, 3), cy + s * (b - 5 + r.uniform(-1.5, 1.5)), w, r.uniform(13, 17)))
        for s in (1, -1):
            for y in (11, -11):
                q.append(EL(cx + s * (a - 2), cy + y + r.uniform(-2, 2), r.uniform(13, 16), r.uniform(15, 18)))
        tail = SM((0, 0), (7, 17), (18, 29), (17, 46), (38, 46), (32, 28), (18, 12))
        cv.part(q + [tail], PAPER, 6, tex=.2, ow=2.5, bias=.3, bump=.62)


CLOUDS = {f'{"yell" if loud else "say"}{n}': (n, loud) for n in (2, 3) for loud in (False, True)}
