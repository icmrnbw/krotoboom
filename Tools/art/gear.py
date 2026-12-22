"""Weapons, projectiles and other hand-sized things. Each draws around the origin, in mole units
(a mole is 100 units tall), pointing right."""
import math
import random
from eng import *

C = dict(metal='#8d8a84', dark='#55524e', wood='#8c6240', leather='#6d4c32', cloth='#e6dac0', bone='#f1e6cc',
         red='#d2342a', orange='#f0972e', yellow='#fbe08a', white='#fffbe8', rust='#6b4227', green='#6f7a4a',
         cyan='#7fe0d2', glass='#6f8a5a', brass='#c79a4a', black='#1c1719')


def star(cx, cy, r0, r1, n, seed=0, sq=1.0):
    q = random.Random(seed)
    p = []
    for i in range(n * 2):
        a = math.pi * i / n + q.uniform(-.06, .06)
        R = (r1 if i % 2 else r0) * q.uniform(.8, 1.15)
        p.append((cx + R * math.cos(a), cy + R * math.sin(a) * sq))
    return P(*p)


def rocket(cv):
    """34 long, nose at +17."""
    for s in (1, -1):
        cv.part(P((-10, s * 3), (-19, s * 9.5), (-20, s * 3)), C['red'], 1.6, tex=.8)
    cv.part(P((-19, -2.6), (-14, -4), (-14, 4), (-19, 2.6)), C['dark'], 1.6)
    cv.part(P((-15, -4.4), (6, -4.6), (6, 4.6), (-15, 4.4)), C['metal'], 3, tex=1, rust=C['rust'])
    cv.part(SM((5, -5), (11, -4.4), (17.5, 0), (11, 4.4), (5, 5)), C['red'], 3, tex=.8)
    cv.part(LN(2.2, (-7, -4.6), (-7, 4.6)), C['bone'], .8, ow=.4)


def shell(cv):
    """Air-dropped bomb, nose at +16."""
    for s in (1, -1):
        cv.part(P((-9, s * 2), (-20, s * 10), (-15, s * 2)), C['dark'], 1.6)
    cv.part(SM((-12, -4), (-2, -7.4), (9, -6), (17, 0), (9, 6), (-2, 7.4), (-12, 4)), C['metal'], 4, tex=1, rust=C['rust'])
    cv.part(LN(2.4, (4, -6.8), (4, 6.8)), C['red'], .8, ow=.4)


def grenade(cv):
    """A ribbed hand grenade, pin on top."""
    cv.part(P((-3, 7), (3, 7), (3.6, 13), (-3.6, 13)), C['metal'], 1.4)
    cv.part(SM((-1, 13), (7, 13.5), (10.5, 7), (9, 6), (5, 11), (-1, 11)), C['metal'], 1.2, ow=1.2)
    cv.part(SM((-6, -7), (-8.4, 0), (-5.4, 7), (0, 9), (5.4, 7), (8.4, 0), (6, -7), (0, -9.5)), C['green'], 4, tex=1)
    for y in (-4, 1, 5.4):
        cv.flat(LN(.9, (-8, y), (0, y - 1), (8, y)), INK, .9, clip=True)
    for x in (-3.4, 3.4):
        cv.flat(LN(.9, (x * .8, -9), (x * 1.2, 0), (x * .8, 8)), INK, .9, clip=True)
    cv.part(EL(-7, 13.5, 3, 3), C['metal'], .8, ow=1)
    cv.flat(EL(-7, 13.5, 1.5, 1.5), INK, 1)


def cluster(cv):
    """A drum of small bombs strapped together."""
    for x, y in ((-6, -5), (6, -5), (0, -8), (-7, 4), (7, 4), (0, 8)):
        cv.part(EL(x, y, 5.2, 5.2), C['metal'], 2.4, tex=.9, rust=C['rust'])
    cv.part(EL(0, 0, 6.4, 6.4), C['red'], 3, tex=.8)
    cv.part(LN(2.4, (-11, 1.5), (0, 3.2), (11, 1.5)), C['leather'], 1, ow=.5)


def bomblet(cv):
    cv.part(EL(0, 0, 6, 6), C['metal'], 2.6, tex=.9, rust=C['rust'])
    cv.part(LN(2, (-6, 1), (6, 1)), C['red'], .8, ow=.4)


def molotov(cv, flame=True):
    if flame:
        cv.part(SM((-3, 15), (-6.5, 21), (-2.5, 27), (0, 34), (3, 26), (6, 21), (3, 15)), C['orange'], 2.5, tex=.4, ow=1.4, bias=.2)
        cv.flat(SM((-1.6, 17), (-2.8, 21), (0, 27), (2.6, 21), (1.6, 17)), C['yellow'], 1)
    cv.part(P((-2.6, 10), (2.6, 10), (3.2, 17), (-3.2, 17)), C['cloth'], 1.2, tex=.8)
    cv.part(SM((-6, -11), (-6.6, 0), (-5.4, 5), (-2.4, 8), (-2.2, 13), (2.2, 13), (2.4, 8), (5.4, 5), (6.6, 0), (6, -11), (0, -12)), C['glass'], 3.4, tex=.7)
    cv.flat(LN(1.4, (-4, -7), (-4.2, 1)), C['bone'], .8)
    cv.part(P((-5.6, -7), (5.6, -7), (5.6, -.5), (-5.6, -.5)), C['cloth'], 1, ow=.5, tex=.9)


def dynamite(cv, sparks=True):
    """Three sticks tied with wire; stands on y = 0."""
    for x in (-6.4, 6.4, 0):
        cv.part(P((x - 3.6, 0), (x + 3.6, 0), (x + 3.6, 25), (x - 3.6, 25)), C['red'], 2.6, tex=.8)
        cv.part(EL(x, 25, 3.6, 1.6), C['cloth'], .8, ow=.8)
    cv.part(LN(3, (-10.4, 8), (10.4, 9)), C['black'], .8, ow=.4)
    cv.part(LN(3, (-10.4, 17), (10.4, 18)), C['black'], .8, ow=.4)
    cv.flat(LN(1.5, (0, 25), (1.5, 30), (5, 33), (5.5, 37)), INK, 1)
    if sparks:
        cv.flat(star(6, 39, 8.4, 3.4, 7, 3), INK)
        cv.flat(star(6, 39, 6.6, 2.6, 7, 3), C['orange'])
        cv.flat(star(6, 39, 3.6, 1.6, 6, 4), C['white'])


def megabomb(cv):
    """The fat one with teeth, nose at +26."""
    for s in (1, -1):
        cv.part(P((-16, s * 5), (-33, s * 17), (-31, s * 3)), C['red'], 3, tex=.9)
    cv.part(P((-33, -3), (-20, -5), (-20, 5), (-33, 3)), C['dark'], 2)
    cv.part(SM((-22, -8), (-8, -15), (10, -14.5), (22, -8), (28, 0), (22, 8), (10, 14.5), (-8, 15), (-22, 8)), C['metal'], 8, tex=1.1, rust=C['rust'])
    cv.part(LN(3.4, (-10, -14.6), (-10, 14.6)), C['red'], 1.2, ow=.6)
    # shark mouth and eye
    cv.flat(SM((25, -1), (17, -3), (8, -9), (13, -11.5), (21, -7.6), (27, -2)), INK, 1)
    for i in range(4):
        x = 10.5 + i * 3.7
        cv.flat(P((x, -8.4 + i * 1.8), (x + 3, -7 + i * 1.8), (x + 1.4, -10.4 + i * 1.6)), C['bone'], 1)
    cv.flat(SM((13, 3), (17, 7), (22, 4), (18, 2.4)), INK, 1)
    cv.flat(EL(18, 4, 1.8, 1.3), C['yellow'], 1)


def drill(cv):
    """Rocket-driven drill, tip at +22."""
    for s in (1, -1):
        cv.part(P((-13, s * 3), (-21, s * 10), (-22, s * 3)), C['dark'], 1.6)
    cv.part(P((-20, -6), (2, -7), (2, 7), (-20, 6)), C['orange'], 3.4, tex=1, rust=C['rust'])
    cv.part(P((1, -8.4), (5, -8.4), (5, 8.4), (1, 8.4)), C['dark'], 1.4)
    cv.part(P((5, -7.6), (23, 0), (5, 7.6)), C['metal'], 3, tex=.8)
    for x in (8, 12, 16):
        h = 7.6 * (23 - x) / 18
        cv.flat(LN(1.5, (x - 1, -h), (x + 2.4, h * .9)), INK, .95, clip=True)


def tube(cv, x0, x1, y, h, col, **kw):
    cv.part(P((x0, y - h / 2), (x1, y - h / 2), (x1, y + h / 2), (x0, y + h / 2)), col, h * .45, **kw)


def launcher(cv, load=None):
    """Shoulder launcher; grip at the origin."""
    if load:
        with cv.push(move(48, 6)):
            load(cv)
    tube(cv, -40, 34, 6, 8.4, C['metal'], tex=1, rust=C['rust'])
    cv.part(P((32, -.4), (41, -2), (41, 14), (32, 12.4)), C['metal'], 3, rust=C['rust'])
    cv.part(P((-40, .4), (-47, -1.6), (-47, 13.6), (-40, 11.6)), C['metal'], 2.6, rust=C['rust'])
    for q in (-28, -4, 18):
        cv.part(P((q, 1), (q + 3.4, 1), (q + 3.4, 11), (q, 11)), C['leather'], 1.5, ow=.6)
    cv.part(P((4, 10), (10.6, 10), (10.6, 16), (4, 15.4)), C['metal'], 1.5, ow=1.2)


def machinegun(cv):
    cv.part(P((-36, -6), (-18, -2), (-18, 5), (-36, 3)), C['wood'], 3)
    cv.part(P((-20, -4), (14, -3), (14, 7), (-20, 7)), C['metal'], 3, tex=1)
    cv.part(P((14, -1.2), (48, -.2), (48, 4), (14, 5)), C['metal'], 2)
    for x in (20, 27, 34):
        cv.flat(LN(1.4, (x, 0), (x, 3.6)), INK, .9)
    cv.part(EL(0, -6, 8.6, 8.6), C['metal'], 4, rust=C['rust'])
    cv.part(P((45, -1.6), (51.5, -1.6), (51.5, 5.6), (45, 5.6)), C['metal'], 1.5)


def rifle(cv):
    cv.part(P((-38, -7), (-16, -2), (-12, 3), (-18, 4.6), (-38, 2)), C['wood'], 3)
    cv.part(P((-18, -1.6), (20, 0), (20, 4.6), (-16, 4.6)), C['wood'], 2.5)
    cv.part(P((-6, 3), (46, 3), (46, 5.6), (-6, 5.6)), C['metal'], 1.4, ow=1.4)
    cv.part(P((44, 1.4), (62, 3), (44, 4.2)), '#a9a59b', 1.2, ow=.7)


def blaster(cv):
    """A trench-built ray gun: coil, glass bulb, brass muzzle."""
    cv.part(P((-12, -11), (-3, -11), (0, 1), (-10, 1)), C['wood'], 2.4)
    cv.part(P((-20, -2), (16, -3), (18, 10), (-20, 10)), C['metal'], 4, tex=1, rust=C['rust'])
    cv.part(EL(-6, 12, 8, 6.4), C['cyan'], 3, tex=.3, bias=.3)
    cv.flat(LN(1.4, (-9, 10), (-6, 14.4), (-4, 10), (-2, 13.4)), C['white'], 1)
    for x in (19, 25, 31):
        cv.part(EL(x, 3.4, 2.8, 8.4 - (x - 19) * .22), C['brass'], 1.6, tex=.8, ow=1.4)
    cv.part(P((33, -1.6), (44, -4), (44, 11), (33, 8.4)), C['brass'], 3, tex=.9)
    cv.part(EL(44, 3.4, 2.4, 7), C['cyan'], 1, tex=.2, ow=1, bias=.4)


def radio(cv):
    """Field handset with a whip aerial."""
    cv.flat(LN(2.6, (5, 15), (12, 50)), INK, 1)
    cv.flat(LN(1, (5, 15), (12, 50)), C['metal'], 1)
    cv.part(EL(12.4, 51, 2.8, 2.8), C['red'], 1, ow=1.2)
    cv.part(P((-7, -10), (7, -10), (8, 16), (-7, 16)), C['green'], 3.4, tex=1)
    for y in (4, 7.4, 10.8):
        cv.flat(LN(1.2, (-4, y), (4.6, y)), INK, .9)
    cv.part(EL(0, -4, 3.2, 3.2), C['red'], 1.2, ow=1)


def shovel(cv):
    """Entrenching spade; grip at the origin, blade ahead."""
    cv.part(LN(4.4, (-34, 0), (24, 0)), C['wood'], 1.8, tex=.9)
    cv.part(P((-38, -6), (-34, -6), (-34, 6), (-38, 6)), C['wood'], 1.4)
    cv.part(SM((22, -8), (24, -10), (38, -9), (49, 0), (38, 9), (24, 10), (22, 8)), C['metal'], 4.4, tex=1, rust=C['rust'])
    cv.flat(LN(1.2, (26, 0), (41, 0)), INK, .8)
