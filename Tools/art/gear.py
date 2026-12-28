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


def trefoil(cv, x, y, r, col=INK, turn=0):
    """The sign of radiation: three blades round a dot."""
    for i in range(3):
        t = math.radians(turn + 90 + i * 120)
        q = np.linspace(-.5236, .5236, 7)
        cv.flat(P(*[(x + .30 * r * math.cos(t + a), y + .30 * r * math.sin(t + a)) for a in q], *[(x + r * math.cos(t + a), y + r * math.sin(t + a)) for a in q[::-1]]), col, 1)
    cv.flat(EL(x, y, r * .19, r * .19), col, 1)


def nuke(cv):
    """The great bomb: a fat yellow barrel with a tail like a stove pipe, nose at +27."""
    cv.part(P((-25, -4), (-40, -13), (-40, -9), (-31, 0), (-40, 9), (-40, 13), (-25, 4)), C['dark'], 2.4, tex=.9)
    cv.part(P((-41, -14), (-33, -14), (-33, 14), (-41, 14)), C['metal'], 2.6, rust=C['rust'])
    cv.part(SM((-27, -5), (-22, -13), (-8, -18), (10, -17), (22, -10), (28, 0), (22, 10), (10, 17), (-8, 18), (-22, 13), (-27, 5)), '#e0a92c', 9, tex=1.1, rust=C['rust'], bias=.05)
    cv.part(P((-20, -15), (-15, -17), (-15, 17), (-20, 15)), C['dark'], 1.4, ow=.8, clip=True)
    cv.part(SM((20, -11), (27, -4), (29, 0), (27, 4), (20, 11), (18, 0)), C['red'], 3, tex=.8, ow=1.2)
    trefoil(cv, 1.5, 0, 12.5)
    for x, y in ((-11, 14), (-11, -14), (14, 12), (14, -12)):
        cv.flat(EL(x, y, 1.2, 1.2), INK, .9)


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


# ---------------- the wider arsenal ----------------

def shotgun(cv):
    """Sawn-off double barrel."""
    cv.part(P((-30, -10), (-13, -3), (-9, 5), (-18, 6), (-31, -1)), C['wood'], 3, tex=.9)
    cv.part(P((-14, -1), (28, 1), (28, 10.5), (-14, 9)), C['metal'], 3, tex=1, rust=C['rust'])
    cv.flat(LN(1.3, (-12, 4.6), (28, 5.8)), INK, .95)
    cv.part(P((-1, -4), (16, -3), (16, 2), (-1, 1)), C['wood'], 1.8)
    for y in (3.4, 8.4):
        cv.part(EL(28.4, y, 1.8, 2.6), C['black'], .6, ow=1)
    cv.part(P((-13, 9), (-8, 14.5), (-5, 13), (-7, 8.6)), C['dark'], 1, ow=1)


def antitank(cv):
    """A rifle as long as the mole is tall."""
    cv.part(P((-44, -8), (-22, -3), (-20, 6), (-44, 5)), C['wood'], 3)
    cv.part(P((-48, -8), (-43, -8), (-43, 6), (-48, 6)), C['leather'], 1.4)
    cv.part(P((-24, -4), (8, -3), (8, 9), (-24, 9)), C['metal'], 3.4, tex=1, rust=C['rust'])
    cv.part(P((6, -.4), (62, .6), (62, 5.6), (6, 6.4)), C['metal'], 1.8, tex=.8)
    cv.part(P((60, -3.6), (75, -3.6), (75, 10), (60, 10)), C['dark'], 2.4)
    for x in (65, 70):
        cv.flat(LN(1.6, (x, -2.4), (x, 8.6)), INK, 1)
    cv.part(P((-18, 12), (6, 12), (6, 17.6), (-18, 17.6)), C['dark'], 1.6, ow=1.4)
    cv.part(EL(6.6, 14.8, 1.4, 3), C['cyan'], .6, ow=.8, bias=.3)
    for s in (0, 5):
        cv.part(LN(2, (24, 0), (12 + s, -11)), C['dark'], .8, ow=1)


def flamer(cv, flame_=True):
    """Flamethrower: fuel bottle, hose, burner with a pilot flame."""
    cv.part(LN(3.4, (-22, 2), (-32, -8), (-22, -17), (-8, -13)), C['black'], 1.2, ow=1)
    cv.part(SM((-14, -15), (-12, -5), (12, -5), (15, -10), (12, -15.5)), C['red'], 3.4, tex=1, rust=C['rust'])
    cv.part(P((-24, -1), (4, -1), (4, 8), (-24, 8)), C['metal'], 2.6, tex=1)
    tube(cv, 2, 40, 3.4, 5, C['brass'], tex=.9)
    cv.part(P((38, -2.6), (47, -5), (47, 12), (38, 9.6)), C['dark'], 2.4)
    cv.part(EL(-10, 11, 4.4, 4.4), C['bone'], 1.2, ow=1.2)
    cv.flat(LN(1, (-10, 11), (-8, 13.6)), INK)
    if flame_:
        cv.part(SM((47, -1), (56, -3), (66, 5), (57, 9), (47, 8)), C['orange'], 2, tex=.3, ow=1.3, bias=.25)
        cv.flat(SM((48, 1), (54, 1), (60, 5), (54, 7), (48, 6)), C['yellow'])


def tesla(cv, sparks=True):
    """Lightning thrower: copper coil and a charged ball."""
    cv.part(P((-13, -12), (-4, -12), (0, 0), (-10, 0)), C['wood'], 2.4)
    cv.part(P((-24, -3), (8, -4), (10, 10), (-24, 10)), C['dark'], 3.6, tex=1, rust=C['rust'])
    cv.part(EL(-15, 13, 6.4, 5), C['yellow'], 2, tex=.2, bias=.3, ow=1.4)
    for i, x in enumerate((13, 18.4, 23.8, 29)):
        cv.part(EL(x, 3.4, 2.6, 10.4 - i * 1.5), '#c4703a', 1.6, tex=.8, ow=1.2)
    cv.part(EL(38, 3.4, 8.4, 8.4), C['metal'], 4, tex=.6)
    if sparks:
        for p in (((44, 10), (51, 16), (50, 10.6), (60, 15)), ((46, 2), (54, 0), (53, 4.6), (64, 2)), ((42, -4), (47, -11), (49, -6.4), (57, -12))):
            cv.flat(LN(4, *p), INK)
            cv.flat(LN(1.9, *p), C['white'])


def mshell(cv):
    """Mortar bomb, nose at +15."""
    for s in (1, -1):
        cv.part(P((-9, s * 1.6), (-17, s * 7.6), (-15, s * 1.4)), C['dark'], 1.2, ow=1.4)
    cv.part(LN(3, (-15, 0), (-6, 0)), C['dark'], .8, ow=1)
    cv.part(SM((-8, -3), (0, -6.4), (9, -5), (15.5, 0), (9, 5), (0, 6.4), (-8, 3)), C['green'], 3, tex=1)
    cv.part(LN(2, (2, -6), (2, 6)), C['yellow'], .7, ow=.4)


def mortar(cv):
    """Hand mortar: a stubby barrel you could lose a paw in."""
    cv.part(P((-36, -11), (-14, -5), (-13, 5), (-36, -1)), C['wood'], 3)
    with cv.push(move(26, 1.6)):
        mshell(cv)
    cv.part(P((-17, -8), (24, -10.6), (24, 13.6), (-17, 11)), C['metal'], 6, tex=1, rust=C['rust'])
    cv.part(P((22, -13), (30, -13), (30, 16), (22, 16)), C['dark'], 2.4)
    for x in (-11, 6):
        cv.part(P((x, -9), (x + 3.4, -9), (x + 3.4, 12.4), (x, 12)), C['leather'], 1.4, ow=.6)


def minirocket(cv):
    """Salvo rocket, nose at +12."""
    for s in (1, -1):
        cv.part(P((-8, s * 1.6), (-14, s * 6), (-14, s * 1.6)), C['dark'], 1, ow=1.2)
    cv.part(P((-12, -2.8), (5, -2.8), (5, 2.8), (-12, 2.8)), C['green'], 1.8, tex=.8, ow=1.6)
    cv.part(SM((4, -3), (8, -2.6), (12.5, 0), (8, 2.6), (4, 3)), C['red'], 1.6, ow=1.6)


def salvo(cv, load=True):
    """Six-tube rocket rack."""
    cv.part(P((-16, -13), (-8, -13), (-5, -4), (-14, -4)), C['wood'], 2.2)
    for y in (-1.5, 7.5, 16.5):
        if load:
            with cv.push(move(27, y)):
                minirocket(cv)
        tube(cv, -30, 28, y, 8, C['metal'], tex=1, rust=C['rust'])
    for x in (-24, 14):
        cv.part(P((x, -7.4), (x + 5.4, -7.4), (x + 5.4, 22), (x, 22)), C['green'], 2.4, tex=.9)
    cv.part(EL(-32, 7.5, 3, 13), C['dark'], 1.6, ow=1.4)


def seeker(cv):
    """Homing rocket with an eye, nose at +20."""
    for s in (1, -1):
        cv.part(P((-9, s * 3), (-20, s * 11), (-19, s * 3)), C['dark'], 1.6)
        cv.part(P((6, s * 3), (1, s * 9), (0, s * 3)), C['dark'], 1.2, ow=1.4)
    cv.part(P((-19, -4), (6, -5), (6, 5), (-19, 4)), C['green'], 3, tex=1, rust=C['rust'])
    cv.part(EL(10, 0, 9.4, 8.6), C['metal'], 4, tex=.7)
    cv.flat(EL(13, .6, 5.6, 5.4), INK)
    cv.flat(EL(13.4, .6, 4.2, 4), C['yellow'])
    cv.flat(EL(14.6, .6, 1.2, 3.2), INK)
    cv.part(SM((6, 4), (12, 8.4), (18.6, 5), (12, 6)), C['metal'], 1.2, ow=.9)


def harpoon(cv):
    """The bolt itself: 48 long, point at +24."""
    cv.part(LN(3, (-24, 0), (14, 0)), C['wood'], 1.2, tex=.9, ow=1.7)
    cv.part(P((10, -7.6), (25, 0), (10, 7.6), (14, 0)), C['metal'], 1.8, tex=.7)
    cv.part(EL(-23, 0, 3, 3), C['metal'], .8, ow=1.2)


def harpoongun(cv, load=True):
    if load:
        with cv.push(move(38, 4.6)):
            harpoon(cv)
    cv.part(P((-36, -10), (-14, -3), (-12, 5), (-36, 0)), C['wood'], 3)
    cv.part(P((-18, -3), (26, -2), (26, 10), (-18, 9)), C['metal'], 3, tex=1, rust=C['rust'])
    cv.part(P((22, -5), (30, -5), (30, 13), (22, 13)), C['brass'], 2, tex=.8)
    cv.part(EL(3, -9, 9, 9), C['cloth'], 3, tex=.9)
    for a in (-5, -1.6, 1.8, 5.2):
        cv.flat(LN(1, (3 + a, -16), (3 + a + 1.6, -2)), INK, .85, clip=True)
    cv.part(EL(3, -9, 2.8, 2.8), C['dark'], 1, ow=1)


def ball(cv):
    """Cast-iron ball."""
    cv.part(EL(0, 0, 9.6, 9.6), '#5d5852', 5, tex=.8, bump=1.2)
    cv.flat(EL(-3.4, 4, 2.4, 1.6, 35), C['bone'], .85)


def cannon(cv, spark_=True):
    """A ship's gun cut down to carry."""
    with cv.push(move(34, 2.4)):
        ball(cv)
    cv.part(EL(-23, 2, 5, 5), C['dark'], 2)
    cv.part(P((-20, -11), (28, -9), (28, 13), (-20, 15)), '#6b655d', 7, tex=1, rust=C['rust'])
    for x in (-14, 6):
        cv.part(P((x, -11.4), (x + 5, -11), (x + 5, 15), (x, 15.4)), C['brass'], 2, tex=.8, ow=1)
    cv.part(P((26, -12), (34, -13), (34, 17), (26, 16)), '#6b655d', 2.6)
    cv.flat(LN(1.6, (-16, 14), (-18, 20), (-14, 23)), INK)
    if spark_:
        cv.flat(star(-13, 25, 7.4, 3, 7, 3), INK); cv.flat(star(-13, 25, 5.6, 2.2, 7, 3), C['orange']); cv.flat(star(-13, 25, 3, 1.4, 6, 4), C['white'])


def sticky(cv):
    """Limpet charge dripping with tar."""
    cv.part(SM((-9, -4), (-12, -11), (-7, -9), (-4, -14), (0, -9.5), (5, -15), (7, -9), (12, -10), (9.4, -3)), '#2c2622', 1.6, tex=.4, ow=1.4)
    cv.part(EL(0, 0, 10, 9.4), '#8a9a4e', 4.6, tex=.8, bias=.14)
    cv.flat(EL(-4, 4, 2.4, 1.6, 35), C['bone'], .8)
    for a in (20, 90, 160):
        x, y = 10.6 * math.cos(math.radians(a)), 10 * math.sin(math.radians(a))
        cv.part(LN(3.4, (x * .86, y * .86), (x * 1.34, y * 1.34)), C['metal'], 1, ow=1.2)
    cv.part(EL(2.4, -2.4, 2.6, 2.6), C['red'], 1, ow=1, bias=.2)


def gascan(cv):
    """Gas canister."""
    cv.part(P((-3, 9), (3, 9), (3, 14.6), (-3, 14.6)), C['brass'], 1.2, ow=1.4)
    cv.part(LN(2.6, (-6.6, 15.6), (6.6, 15.6)), C['dark'], .8, ow=1.2)
    cv.part(SM((-7.4, -11), (-7.6, 5), (-5, 10), (5, 10), (7.6, 5), (7.4, -11), (0, -12.4)), '#77803f', 3.6, tex=1, rust=C['rust'])
    cv.part(P((-7.4, -5.4), (7.4, -5.4), (7.4, 4), (-7.4, 4)), C['yellow'], 1.4, tex=.8, ow=.5)
    cv.flat(EL(0, .4, 3.4, 3), INK)
    for s in (-1.3, 1.3):
        cv.flat(EL(s, .8, .9, 1), C['yellow'])
    cv.flat(P((-1.8, -1.6), (1.8, -1.6), (1.5, -4.2), (-1.5, -4.2)), INK)


def vacuum(cv):
    """Implosion bomb: iron ribs around a cold core."""
    cv.part(EL(0, 0, 10.4, 10.4), C['cyan'], 4, tex=.3, bias=.15)
    cv.flat(EL(-1, 1, 4.6, 4.6), C['white'], .95)
    for x, w in ((-7.6, 2.6), (0, 2.6), (7.6, 2.6)):
        cv.part(SM((x - w / 2, -9.6 + abs(x) * .4), (x * 1.2 - w / 2, 0), (x - w / 2, 9.6 - abs(x) * .4), (x + w / 2, 9.6 - abs(x) * .4), (x * 1.2 + w / 2, 0), (x + w / 2, -9.6 + abs(x) * .4)), C['metal'], 1.2, tex=.8, ow=.8)
    for y in (11, -11):
        cv.part(P((-5, y - 2), (5, y - 2), (5, y + 2), (-5, y + 2)), C['metal'], 1.2, ow=1.3)


def mine(cv):
    """Pressure mine lying on y = 0."""
    for x, a in ((-4.4, -14), (0, 0), (4.4, 14)):
        cv.part(LN(1.8, (x, 8), (x + a * .24, 16)), C['metal'], .7, ow=1)
    cv.part(P((-15, 0), (15, 0), (13.6, 7), (-13.6, 7)), C['green'], 3, tex=1, rust=C['rust'])
    cv.part(P((-7, 6), (7, 6), (6, 10.4), (-6, 10.4)), C['dark'], 1.6, ow=1.4)
    cv.part(EL(9.4, 3.6, 1.9, 1.9), C['red'], .7, ow=.9, bias=.3)


def rat(cv, f=0):
    """A rat with a charge on its back; runs right, feet on y = 0; frames 0..2."""
    fur = '#75685c'
    legs = (((-10, 0), (8, 1)), ((-15, 3), (13, 4)), ((-5, 2), (4, 0)))[f]
    y = (0, 2.4, 1.2)[f]
    cv.flat(LN(3.6, (-15, 8 + y), (-26, 6 + y), (-34, 12 + y - f * 2), (-41, 10 + y)), INK)
    cv.flat(LN(1.7, (-15, 8 + y), (-26, 6 + y), (-34, 12 + y - f * 2), (-41, 10 + y)), '#c99a86')
    for lx, ly in legs:
        cv.part(P((lx - 3, 7 + y), (lx + 3, 7 + y), (lx + 5.6, ly), (lx, ly)), fur, 1.4, ow=1.3)
    cv.part(SM((-17, 7 + y), (-12, 15 + y), (0, 17 + y), (12, 15.6 + y), (22, 11 + y), (29, 6.6 + y), (22, 3.4 + y), (6, 3 + y), (-10, 2.6 + y)), fur, 5, tex=1.1)
    cv.part(EL(12.4, 16.4 + y, 3.8, 4.2), '#c99a86', 1.2, ow=1.2)
    cv.flat(EL(20.4, 10.4 + y, 1.9, 1.7), '#ff4a34')
    cv.flat(EL(29, 6.8 + y, 1.7, 1.5), INK)
    cv.flat(P((23, 4.4 + y), (25.4, 4.6 + y), (24.4, 1.4 + y)), C['bone'])
    for q in (14, 19.4):
        cv.part(LN(4.6, (-13, q + y), (6, q + 1 + y)), C['red'], 1.8, tex=.8, ow=1.3)
    cv.part(LN(2.4, (-4, 11 + y), (-4, 22.6 + y)), C['black'], .7, ow=.3)
    cv.flat(LN(1.4, (-13, 19 + y), (-18, 24 + y)), INK)
    cv.flat(star(-19, 26 + y, 6.4, 2.6, 7, f), INK); cv.flat(star(-19, 26 + y, 4.8, 2, 7, f), C['orange']); cv.flat(star(-19, 26 + y, 2.4, 1.2, 6, f), C['white'])


def club(cv):
    """Trench club with nails; grip at the origin."""
    cv.part(LN(5, (-16, 0), (32, 0)), C['wood'], 2, tex=1)
    cv.part(P((-13, -3), (6, -3), (6, 3), (-13, 3)), C['leather'], 1.2, ow=.7)
    r = random.Random(4)
    for x in (33, 40, 47):
        for s in (1, -1):
            cv.part(P((x - 1.6, s * 6), (x + 1.6, s * 6), (x + r.uniform(-2, 3), s * r.uniform(13, 15.6))), C['metal'], .8, ow=1)
    cv.part(P((50, -2), (60, .6), (50, 2.6)), C['metal'], .8, ow=1)
    cv.part(SM((27, -5), (40, -8.4), (52, -6.4), (54, 0), (52, 6.4), (40, 8.4), (27, 5)), C['wood'], 4.4, tex=1.1)
    for x in (31, 44):
        cv.part(P((x, -8), (x + 3.6, -8.4), (x + 3.6, 8.4), (x, 8)), C['dark'], 1.2, ow=.6)


def spanner(cv):
    """A big adjustable wrench with a red handle; grip at the origin."""
    cv.part(SM((-20, -3.6), (-22.4, 0), (-20, 3.6), (-8, 3.2), (8, 3.2), (8, -3.2), (-8, -3.2)), C['red'], 2.6, tex=.9, ow=1.5)
    cv.flat(EL(-17.4, 0, 1.6, 1.5), INK)
    cv.flat(LN(1, (-13, 1.4), (4, 1.4)), '#ffd9c0', .7)
    cv.part(P((7, -2.8), (30, -3.6), (30, 3.6), (7, 2.8)), C['metal'], 2.2, tex=.7, rust=C['rust'], ow=1.4)
    # head with two jaws, the lower one on a worm
    cv.part(SM((27, -5), (31, -10.4), (38, -11), (41, -7.4), (41.4, 1), (45, 3.4), (56, 5), (57, 11.4), (46, 12.6), (36, 11.6), (29, 7)), C['metal'], 4, tex=.8, rust=C['rust'], ow=1.7, bias=.06)
    cv.part(P((40, -10.6), (55.6, -11.6), (57, -6.4), (46, -4.6), (40.6, -4)), C['metal'], 2.2, tex=.7, rust=C['rust'], ow=1.4, bias=.1)
    cv.part(P((31.4, -7.4), (38.4, -7.4), (38.4, -2.4), (31.4, -2.4)), C['dark'], 1, ow=.9)
    for i in range(4):
        cv.flat(LN(.9, (32.6 + i * 1.7, -7), (31.8 + i * 1.7, -2.8)), '#d8d3c6', .9)


def napalm(cv):
    """Fire tank dropped from a plane, nose at +18."""
    for s in (1, -1):
        cv.part(P((-13, s * 3), (-22, s * 10), (-19, s * 3)), C['dark'], 1.4)
    cv.part(SM((-17, -5), (-13, -7.6), (9, -7.6), (18, 0), (9, 7.6), (-13, 7.6), (-17, 5)), C['orange'], 4, tex=1, rust=C['rust'])
    for x in (-8, 2):
        cv.part(LN(3, (x, -7.2), (x, 7.2)), C['black'], .8, ow=.3)


def flaregun(cv):
    """Signal pistol."""
    cv.part(P((-10, -15), (-1, -15), (3, -2), (-7, 0)), C['wood'], 2.2)
    cv.part(P((-8, -3), (24, -3), (24, 7.6), (-8, 7.6)), C['brass'], 3, tex=1)
    cv.part(P((22, -5), (28, -5), (28, 9.6), (22, 9.6)), C['dark'], 1.6)
    cv.part(EL(29, 2.4, 2, 5), C['red'], 1, ow=.9, bias=.2)


def binoculars(cv):
    """Held to the eyes, looking right."""
    for y in (-3.4, 4.4):
        cv.part(P((-13, y - 3.4), (0, y - 3.4), (0, y + 3.4), (-13, y + 3.4)), C['dark'], 2)
        cv.part(P((-1, y - 4.6), (13, y - 5.6), (13, y + 5.6), (-1, y + 4.6)), C['leather'], 2.6, tex=.9)
        cv.part(EL(13.4, y, 2, 5), C['cyan'], .8, ow=1, bias=.25)


def pendant(cv):
    """Crane control box on a cable."""
    cv.flat(LN(3.4, (0, 16), (-3, 28), (4, 40), (1, 54)), INK)
    cv.part(P((-7.6, -14), (7.6, -14), (7.6, 17), (-7.6, 17)), C['yellow'], 3, tex=.8, bias=-.05)
    for i in range(3):
        cv.flat(P((-7.4, -13 + i * 3.6), (7.4, -8 + i * 3.6), (7.4, -9.6 + i * 3.6), (-7.4, -14.6 + i * 3.6)), INK, .9, clip=True)
    for y, c in ((10, C['green']), (1.6, C['red'])):
        cv.part(EL(0, y, 3.4, 3.4), c, 1.2, ow=1.1)


def dish(cv):
    """Satellite uplink: handset with a little dish."""
    cv.part(P((-7, -13), (7, -13), (7.6, 12), (-7, 12)), C['dark'], 3, tex=1)
    cv.part(P((-4.4, 1), (4.6, 1), (4.6, 8.4), (-4.4, 8.4)), '#7fd45a', 1, tex=.3, ow=1, bias=.2)
    for x in (-3, 0.2, 3.4):
        for y in (-3, -7.4):
            cv.flat(EL(x, y, 1.1, 1.1), C['bone'])
    cv.flat(LN(2.6, (1, 12), (4, 20)), INK)
    with cv.push(move(6, 25) @ rot(-40)):
        cv.part(SM((-13, 6), (0, -5), (13, 6), (0, 1)), C['bone'], 2.4, tex=.7)
        cv.flat(LN(1.6, (0, 0), (0, 12)), INK)
        cv.part(EL(0, 13, 2.4, 2.4), C['red'], .8, ow=1)


# ---------------- acid, foam and the teleporter ----------------

ACID = '#9fd83c'


def acid(cv):
    """A round flask of acid with a skull on it; a cork that barely holds."""
    cv.part(P((-3.2, 8), (3.2, 8), (3.6, 17), (-3.6, 17)), '#cfe0c0', 1.4, tex=.4, ow=1.4)
    cv.part(P((-3, 15.4), (3, 15.4), (3.8, 21.4), (-3.8, 21.4)), C['wood'], 1.4, tex=.9, ow=1.2)
    cv.part(EL(0, 0, 11, 10.6), '#cfe0c0', 4, tex=.3, bias=.1)
    cv.flat(SM((-9.4, 2.6), (-3, 4), (3, 2), (9.4, 3.4), (8.6, -4.6), (3, -9.4), (-4, -9.4), (-8.8, -4)), ACID)
    cv.flat(LN(1, (-9.4, 2.6), (-3, 4), (3, 2), (9.4, 3.4)), INK)
    cv.flat(LN(1.8, (-7.4, 4.6), (-5, 7.4)), C['white'], .95)
    for x, y, r in ((-5, -1, 1.4), (5.6, -.4, 1.1), (6.4, -5, 1.4), (-6, -5.4, 1.0)):
        cv.flat(EL(x, y, r, r), '#e9ffae')
    cv.flat(EL(0, -2.4, 3.8, 3.4), INK)
    cv.flat(P((-2, -4.4), (2, -4.4), (1.7, -7.6), (-1.7, -7.6)), INK)
    for x in (-1.5, 1.5):
        cv.flat(EL(x, -2.2, 1, 1.1), ACID)


def acidbarrel(cv):
    """A drum of acid, already leaking."""
    cv.part(P((-11, -15), (11, -15), (11, 15), (-11, 15)), '#4f5a44', 5, tex=1.1, rust=C['rust'])
    for y in (-15, -5, 5, 14):
        cv.part(P((-12.4, y - 1.3), (12.4, y - 1.3), (12.4, y + 1.3), (-12.4, y + 1.3)), '#6b775b', 1, ow=1)
    cv.part(P((0, 9.4), (8.4, -5.4), (-8.4, -5.4)), C['yellow'], 1.4, tex=.5, ow=1.2)
    cv.flat(EL(0, .4, 2.8, 2.5), INK); cv.flat(P((-1.6, -1), (1.6, -1), (1.3, -3.6), (-1.3, -3.6)), INK)
    cv.part(SM((-13, 17), (-6, 19), (2, 17), (10, 18), (13, 14), (11, 6), (9, 12), (6, 12), (5, 2), (3, 10), (-4, 12), (-7, 6), (-8, 12), (-12, 13)), ACID, 2, tex=.3, ow=1.4, bias=.15)
    cv.flat(LN(1.3, (-8, 16.4), (-2, 16.6)), '#e9ffae')


def soda(cv):
    """The Sodomet: a soda bottle rack with a gramophone horn."""
    for x, y in ((-24, 12), (-13, 14)):
        cv.part(SM((x - 5.4, y - 14), (x - 5.6, y - 1), (x - 2.4, y + 4), (x - 2, y + 9), (x + 2, y + 9), (x + 2.4, y + 4), (x + 5.6, y - 1), (x + 5.4, y - 14)), '#7fc4d8', 2.4, tex=.4, bias=.12, ow=1.5)
        cv.part(P((x - 5.6, y - 10), (x + 5.6, y - 10), (x + 5.6, y - 3), (x - 5.6, y - 3)), C['cloth'], 1, ow=.6)
        cv.flat(LN(1.2, (x - 3, y - 2), (x - 3, y + 1.6)), C['white'], .95)
        cv.part(P((x - 2.6, y + 8), (x + 2.6, y + 8), (x + 2.6, y + 11), (x - 2.6, y + 11)), C['red'], .8, ow=1)
    cv.part(P((-34, -4), (8, -5), (8, 5), (-34, 6)), C['metal'], 3, tex=1, rust=C['rust'])
    cv.part(P((-10, -14), (-2, -14), (1, -3), (-7, -3)), C['wood'], 2)
    tube(cv, 6, 20, 0, 6, C['brass'], tex=.8)
    cv.part(SM((18, -4), (30, -6), (42, -14), (46, -16), (47, 0), (46, 16), (42, 14), (30, 6), (18, 4)), C['brass'], 4, tex=.8, bias=.04)
    cv.part(EL(45.6, 0, 3.4, 15), C['dark'], 1.6, ow=1.2)
    cv.flat(EL(44, 9, 2, 3), '#eef6f4'); cv.flat(EL(46, -8, 2.4, 3.4), '#eef6f4'); cv.flat(EL(46.4, 1, 2, 2.6), '#eef6f4')


def foamgun(cv):
    """Building foam: a fat can screwed on a long nozzle."""
    cv.part(P((-22, 6), (-4, 6), (-3, 32), (-23, 32)), '#e08a2e', 4, tex=.9, bias=.05)
    cv.part(P((-22.6, 13), (-3.4, 13), (-3.2, 24), (-22.8, 24)), C['cloth'], 1.6, ow=.8, tex=.7)
    for i, (x, y) in enumerate(((-17, 19), (-12.6, 20), (-8.6, 18.4))):
        cv.part(EL(x, y, 3, 3), C['yellow'], 1, ow=.9, tex=.2, bias=.15)
    cv.part(SM((-23, 32), (-19, 37), (-13, 38.6), (-7, 37), (-3, 32)), C['metal'], 2, tex=.8)
    cv.part(P((-26, -3), (10, -3), (10, 7), (-26, 7)), C['dark'], 3, tex=1, rust=C['rust'])
    cv.part(P((-20, -15), (-11, -15), (-8, -2), (-17, -2)), C['wood'], 2.2)
    tube(cv, 8, 44, 2, 5, C['metal'], tex=.9)
    cv.part(P((42, -3), (50, -1.6), (50, 5.6), (42, 7)), C['yellow'], 1.6, tex=.6)
    cv.part(SM((48, -2), (54, -5), (58, 0), (56, 6), (50, 7)), '#f3dfa4', 2, tex=.3, bias=.1, ow=1.3)


def teleporter(cv):
    """A box with one big button and two forks that hum."""
    cv.part(P((-13, -9), (13, -9), (13, 9), (-13, 9)), '#5d6a72', 4, tex=1, rust=C['rust'])
    cv.part(SM((-6, 9), (-5, 13.6), (0, 15), (5, 13.6), (6, 9)), C['red'], 2, tex=.3, bias=.12, ow=1.3)
    cv.flat(EL(-1.6, 12.6, 1.6, 1), C['white'], .9)
    for s in (1, -1):
        cv.part(LN(2.4, (s * 11, 8), (s * 12, 18), (s * 8, 25)), C['brass'], .9, ow=1.2)
        cv.part(EL(s * 7.6, 26, 2.8, 2.8), C['cyan'], 1.2, ow=1.1, tex=.2, bias=.3)
    cv.part(EL(-6, -1, 4.4, 4.4), C['bone'], 1.2, ow=1)
    cv.flat(LN(1.1, (-6, -1), (-3.6, 1.6)), INK)
    for x in (2, 6, 10):
        cv.flat(EL(x, 2.6, 1.2, 1.2), C['yellow']); cv.flat(LN(1.3, (x, -1.4), (x, -5.4)), INK, .9)


# ---------------- what moles do with their paws when nobody needs them ----------------

def rugby(cv):
    """An old rugby ball."""
    cv.part(SM((-15, 0), (-11, 6), (-4, 9), (4, 9), (11, 6), (15, 0), (11, -6), (4, -9), (-4, -9), (-11, -6)), '#a9683a', 5, tex=1, bias=.06)
    cv.part(P((-9.6, 7), (-6.4, 8.6), (-6.4, -8.6), (-9.6, -7)), C['bone'], 1, ow=.6)
    cv.part(P((9.6, 7), (6.4, 8.6), (6.4, -8.6), (9.6, -7)), C['bone'], 1, ow=.6)
    cv.flat(LN(1.3, (-5, 3.4), (5, 3.4)), INK)
    for x in (-3.4, 0, 3.4):
        cv.flat(LN(1.5, (x, 5.4), (x, 1.4)), C['white'])


def cleaver(cv):
    """A butcher's cleaver, handle at the origin, blade to the right."""
    cv.part(LN(5.4, (-9, 0), (9, 0)), C['wood'], 1.8, tex=.9)
    for x in (-5, 1):
        cv.flat(EL(x, 0, 1, 1), C['brass'])
    cv.part(P((8, 4.4), (34, 5.6), (35, -13), (10, -11.4)), '#a9aaa4', 3.4, tex=.7, bias=.06)
    cv.flat(P((10.4, -9), (34.6, -10.6), (35, -13), (10, -11.4)), C['white'], .95)
    cv.flat(EL(30.4, 1.8, 1.7, 1.7), INK)


def steel(cv):
    """A sharpening steel; handle at the origin."""
    cv.part(LN(5, (-8, 0), (6, 0)), C['wood'], 1.8, tex=.9)
    cv.part(P((5, -4), (8, -4), (8, 4), (5, 4)), C['brass'], .9, ow=1)
    cv.part(LN(3, (8, 0), (38, 0)), C['metal'], 1.2, tex=.5, ow=1.4)


def coin(cv):
    cv.part(EL(0, 0, 6, 6), '#f2b632', 1.8, tex=.3, bias=.16, ow=1.5)
    cv.flat(EL(0, 0, 3.8, 3.8), INK, .35)
    cv.flat(P((0, 3), (2, 0), (.9, -2.6), (-.9, -2.6), (-2, 0)), INK, .9)


def matchstick(cv):
    """A match, held at the left end."""
    cv.part(LN(2.4, (0, 0), (17, 0)), '#e2c88e', .8, tex=.5, ow=1.2)
    cv.part(EL(18, 0, 2.6, 2.2), '#2a1e20', .8, ow=.8)


def matchflame(cv, i=0):
    s = (1, -1)[i]
    cv.part(SM((-3, 0), (-5, 5), (-2, 10), (s * 2.4, 17), (4, 9), (5, 4), (3, 0)), C['orange'], 2, tex=.2, ow=1.5, bias=.2)
    cv.flat(SM((-1.6, 1), (-2.6, 5), (s * 1.0, 10.6), (2.6, 5), (1.6, 1)), C['yellow'])


def beads(cv):
    """Prayer beads hanging from the paw."""
    for i in range(13):
        a = math.pi / 2 + (i + .5) * 2 * math.pi / 13
        cv.part(EL(5.4 * math.cos(a), -12 + 11.4 * math.sin(a), 2.3, 2.3), '#8e2a22' if i % 6 else '#f2b632', 1, ow=1, tex=.3, bias=.14)
    cv.part(LN(2, (0, -23), (0, -31)), '#8e2a22', .7, ow=1)
    cv.part(EL(0, -33, 1.8, 2.6), '#f2b632', .8, ow=1)


def glint(cv):
    """A four-pointed flash of light."""
    p = [((16 if i % 2 == 0 else 3) * math.cos(math.pi * i / 4), (16 if i % 2 == 0 else 3) * math.sin(math.pi * i / 4)) for i in range(8)]
    cv.flat(P(*[(x * 1.22 + (1.6 if x > 1 else -1.6 if x < -1 else 0), y * 1.22 + (1.6 if y > 1 else -1.6 if y < -1 else 0)) for x, y in p]), INK, .9)
    cv.flat(P(*p), '#fff6cf')


def ember(cv):
    """The glowing end of a fuse or a cigar."""
    cv.flat(star(0, 0, 8.4, 4.2, 7, 3), C['red'])
    cv.flat(star(0, 0, 6, 3, 7, 3), C['orange'])
    cv.flat(EL(0, 0, 2.8, 2.8), C['yellow'])



# ---------------- pictures that exist only as icons ----------------

def plane(cv, load=None):
    """A bomber seen from the side, flying right."""
    cv.part(P((-34, 3), (-42, 19), (-32, 19), (-22, 5)), C['green'], 2.4)
    cv.part(SM((-38, 1), (-30, 6), (0, 9), (26, 8), (36, 2), (28, -4), (0, -6), (-28, -2)), C['green'], 5, tex=1)
    cv.part(SM((10, 7), (15, 14), (24, 13), (28, 7)), C['cyan'], 2, ow=1.2, tex=.3)
    cv.part(P((-12, 0), (12, 0), (4, -6), (-16, -6)), C['dark'], 2)
    cv.flat(LN(2, (38, -11), (38, 14)), INK)
    cv.part(EL(37, 2, 3, 3), C['red'], 1, ow=1)
    for x in (-15, 2):
        with cv.push(move(x, -20) @ rot(-80) @ scale(.62)):
            (load or shell)(cv)


def satellite(cv):
    for s in (1, -1):
        cv.part(P((s * 12, 2), (s * 36, 9), (s * 36, 23), (s * 12, 16)), '#4d6f8a', 2.4, tex=.6)
        for q in (18, 24, 30):
            cv.flat(LN(1.1, (s * q, 3 + (q - 12) * .29), (s * q, 16 + (q - 12) * .29)), INK, .9)
    cv.part(P((-11, -2), (11, -2), (11, 20), (-11, 20)), C['brass'], 3.4, tex=1)
    cv.part(SM((-12, -10), (0, -2), (12, -10), (0, -7)), C['metal'], 2, ow=1.4)
    cv.flat(P((-3.4, -11), (3.4, -11), (8, -36), (-8, -36)), INK)
    cv.flat(P((-1.6, -11), (1.6, -11), (5, -34), (-5, -34)), C['red'])
    cv.flat(P((-.6, -11), (.6, -11), (2, -34), (-2, -34)), C['white'])


def howitzer(cv):
    cv.part(P((-34, -18), (-6, -4), (-2, -9), (-32, -23)), C['dark'], 2)
    cv.part(P((-16, 0), (38, 22), (40, 15), (-12, -8)), C['green'], 3, tex=1)
    cv.part(P((36, 23.6), (42, 26), (45, 16.6), (39, 14)), C['dark'], 1.8)
    cv.part(P((4, -6), (13, -8), (17, 19), (9, 22)), C['green'], 2.4, tex=1, rust=C['rust'])
    cv.part(EL(0, -9, 14, 14), C['wood'], 4, tex=1)
    cv.flat(EL(0, -9, 9.4, 9.4), INK)
    for i in range(6):
        a = i * math.pi / 3
        cv.part(LN(2.4, (0, -9), (10 * math.cos(a), -9 + 10 * math.sin(a))), C['wood'], .8, ow=.4)
    cv.part(EL(0, -9, 3.4, 3.4), C['metal'], 1.2, ow=.8)


def nukeicon(cv):
    """On its way up."""
    with cv.push(move(12, 23) @ rot(64) @ scale(1.0)):
        with cv.push(move(-41, 0) @ rot(90) @ scale(.62)):
            cv.part(SM((-13, 2), (-17, 16), (-8, 30), (-6, 24), (0, 50), (6, 26), (10, 33), (17, 15), (13, 2)), C['red'], 1, ow=2.2, emit=True)
            cv.flat(SM((-8, 2), (-10, 14), (-3, 22), (0, 36), (4, 21), (10, 13), (8, 2)), C['yellow'])
        nuke(cv)


def cyborgicon(cv):
    """His head: lamp, drill, trap and pan."""
    import cast
    import iron
    I, g = iron.Iron(0), iron.Iron.rig
    with cv.push(move(-4, -88) @ scale(1.1)):
        I.jaw(cv)
        with cv.push(move(*g['eye2'])):
            cast.eye(cv, 'open', 0, 0, *g['eye2R'], iron.FUR, veins=6)
        with cv.push(move(g['eye2'][0] + 1.4, g['eye2'][1] - .4)):
            cast.pupil(cv, 0, 0, 2.3, 2.6)
        I.head(cv)
        with cv.push(move(*g['eye'])):
            I.lamp(cv, 'half')
        with cv.push(move(g['eye'][0] + 2, g['eye'][1] - 2.4)):
            I.spot(cv)
        I.brow(cv); I.hat(cv); I.drill(cv, 1)


def slabicon(cv):
    cv.flat(LN(2.4, (-22, 0), (0, 30), (22, 0)), INK)
    cv.part(EL(0, 32, 4, 4), C['metal'], 1.2, ow=1.4)
    cv.part(P((-32, -17), (32, -17), (32, 2), (-32, 2)), '#a39a8a', 5, tex=1.2)
    for x in (-26, -9, 8, 24):
        cv.flat(LN(1.8, (x, 2), (x, 6)), INK)
    cv.flat(LN(1.4, (-14, 2), (-10, -5), (-15, -9), (-9, -17)), INK, .95)


def hook():
    """The grappling hook has a file of its own."""
    import hook as h
    return h


def grapnel(cv): hook().grapnel(cv)
def bitten(cv): hook().bitten(cv)
def cracks(cv): hook().cracks(cv)
def winch(cv): hook().winch(cv)
def peg(cv): hook().peg(cv)


ICONS = dict(rocket=rocket, mortar=mortar, salvo=salvo, seeker=seeker, drill=drill, megabomb=megabomb, nuke=lambda cv: nukeicon(cv),
             rifle=rifle, machinegun=machinegun, shotgun=shotgun, antitank=antitank, flamer=flamer, blaster=blaster, tesla=tesla,
             harpoon=harpoongun, grapnel=lambda cv: hook().icon(cv), cannon=cannon, grenade=grenade, cluster=cluster, molotov=molotov, sticky=sticky, gascan=gascan, vacuum=vacuum,
             dynamite=dynamite, mine=mine, rat=rat, club=club, acid=acid, acidrain=lambda cv: plane(cv, acidbarrel), soda=soda, foamgun=foamgun, teleport=teleporter, plane=plane, napalm=lambda cv: plane(cv, napalm), howitzer=howitzer,
             slab=slabicon, cyborg=cyborgicon, satellite=satellite, shovel=shovel)


# ---------------- weapons as the moles hold them ----------------
# name -> (drawing, near paw, far paw, muzzle, what sits in the muzzle until the shot: (projectile, x, y)).
# Grips and muzzle are in the weapon's own units.

HELD = dict(
    rocket=(launcher, (-8, 0), (16, 0), (44, 6), ('rocket', 34, 6)),
    homing=(launcher, (-8, 0), (16, 0), (44, 6), ('seeker', 38, 6)),
    drill=(launcher, (-8, 0), (16, 0), (44, 6), ('drill', 40, 6)),
    megabomb=(launcher, (-8, 0), (16, 0), (44, 6), ('megabomb', 58, 6)),
    nuke=(launcher, (-8, 0), (16, 0), (44, 6), ('nuke', 62, 6)),
    mortar=(lambda cv: _mortar_empty(cv), (-22, -4), (8, -12), (32, 1.6), ('mshell', 26, 1.6)),
    salvo=(lambda cv: salvo(cv, False), (-10, -9), (16, -7), (30, 7.5), None),
    harpoon=(lambda cv: harpoongun(cv, False), (-20, -4), (22, -4), (32, 4.6), ('harpoon', 38, 4.6)),
    grapnel=(lambda cv: hook().gun(cv, False), (-22, -7), (20, -9), (33, 3), ('grapnel', 62, 3)),
    cannon=(lambda cv: _cannon_empty(cv), (-15, -9), (14, -10), (36, 2.4), ('ball', 34, 2.4)),
    rifle=(rifle, (-15, -3), (12, 0), (50, 4.2), None),
    machinegun=(machinegun, (-17, -4), (20, -2), (54, 2), None),
    shotgun=(shotgun, (-17, -3), (8, -3), (32, 6), None),
    antitank=(antitank, (-18, -4), (18, -1), (78, 3), None),
    flamer=(lambda cv: flamer(cv, False), (-18, -2), (18, 0), (50, 3.4), None),
    blaster=(blaster, (-7, -7), (12, -4), (48, 3.4), None),
    tesla=(lambda cv: tesla(cv, False), (-8, -8), (6, -5), (48, 3.4), None),
    club=(club, (-3, 0), (-13, 0), (46, 0), None),
    spanner=(spanner, (-3, 0), (-13, 0), (46, 0), None),
    grenade=(grenade, (0, -3), (0, -3), (0, 0), None),
    cluster=(cluster, (0, -3), (0, -3), (0, 0), None),
    molotov=(lambda cv: molotov(cv, False), (0, -4), (0, -4), (0, 17), None),
    acid=(acid, (0, 8), (0, -6), (0, 20), None),
    sticky=(sticky, (0, -3), (0, -3), (0, 0), None),
    gascan=(gascan, (0, -3), (0, -3), (0, 0), None),
    vacuum=(vacuum, (0, -3), (0, -3), (0, 0), None),
    foamgun=(foamgun, (-14, -8), (16, 0), (54, 2), None),
    soda=(soda, (-6, -8), (14, -1), (48, 0), None),
    dynamite=(lambda cv: dynamite(cv, False), (-9, 7), (9, 9), (5.5, 37), None),
    mine=(mine, (-13, 3), (13, 3), (0, 10), None),
    radio=(radio, (0, -5), (0, -5), (12, 50), None),
    flaregun=(flaregun, (-4, -9), (-4, -9), (30, 2.4), None),
    binoc=(binoculars, (-3, -8), (4, 9), (14, 0), None),
    pendant=(pendant, (-5, -8), (7, 3), (0, 54), None),
    dish=(dish, (0, -7), (0, -7), (10, 34), None),
    teleporter=(teleporter, (-13, -4), (13, -4), (0, 14), None),
    shovel=(shovel, (-26, 0), (4, 0), (44, 0), None),
)


def _mortar_empty(cv):
    cv.part(P((-36, -11), (-14, -5), (-13, 5), (-36, -1)), C['wood'], 3)
    cv.part(P((-17, -8), (24, -10.6), (24, 13.6), (-17, 11)), C['metal'], 6, tex=1, rust=C['rust'])
    cv.part(P((22, -13), (30, -13), (30, 16), (22, 16)), C['dark'], 2.4)
    for x in (-11, 6):
        cv.part(P((x, -9), (x + 3.4, -9), (x + 3.4, 12.4), (x, 12)), C['leather'], 1.4, ow=.6)


def _cannon_empty(cv):
    cv.part(EL(-23, 2, 5, 5), C['dark'], 2)
    cv.part(P((-20, -11), (28, -9), (28, 13), (-20, 15)), '#6b655d', 7, tex=1, rust=C['rust'])
    for x in (-14, 6):
        cv.part(P((x, -11.4), (x + 5, -11), (x + 5, 15), (x, 15.4)), C['brass'], 2, tex=.8, ow=1)
    cv.part(P((26, -12), (34, -13), (34, 17), (26, 16)), '#6b655d', 2.6)
    cv.flat(LN(1.6, (-16, 14), (-18, 20), (-14, 23)), INK)


# Small props for the idle occupations.
PROPS = dict(rugby=rugby, cleaver=cleaver, steel=steel, coin=coin, match=matchstick, mflame0=lambda cv: matchflame(cv, 0), mflame1=lambda cv: matchflame(cv, 1),
             beads=beads, glint=glint, ember=ember)
