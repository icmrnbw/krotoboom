"""The moles: bodies in every pose, arms with weapons as separate layers, portraits, graves."""
import random
import numpy as np
import gear
from eng import *

PAL = dict(fur='#7a6a5c', furl='#b5a48c', skin='#d9b9a0', claw='#f1e6cc', coat=('#8b8a5a', '#7d8f9c'), coatd=('#5f5f40', '#56666f'),
           band=('#d2342a', '#2b74c4'), steel='#a9a58e', steelb='#93a4ad', leather='#6d4c32', metal='#8d8a84', wood='#8c6240',
           eye='#fff2b8', nose='#2a1e20', cloth='#e6dac0')
KINDS = ('lean', 'heavy', 'small')
KX = dict(heavy=1.24, lean=.92, small=1.0)
HY = dict(heavy=-4, lean=5, small=-2)
SIZE = dict(heavy=1.0, lean=1.0, small=.88)

# boots: (dx, dy, toe angle) for the back and the front boot
POSES = {
    'idle': dict(),
    'walk1': dict(boots=((-9, 2.5, -24), (8, 1.5, 14)), bob=-1.2, lean=-3),
    'walk2': dict(boots=((9, 0, 0), (-10, 6, -18)), bob=2, lean=-3),
    'jump': dict(boots=((-5, 1, -34), (7, 9, -6)), bob=3, lean=-6, head=5, eye='wide', mouth='line'),
    'scared': dict(boots=((-9, 4, -40), (9, 10, 28)), bob=3, lean=10, head=8, eye='wide', mouth='shout'),
    'blink': dict(eye='closed'),
    'aim': dict(boots=((-7, 0, 0), (6, 0, 0)), bob=-2, lean=-4, head=-3, eye='aim', mouth='grit'),
    'hurt': dict(boots=((-4, 0, 0), (4, 0, 0)), bob=-4, lean=9, head=-10, eye='pain', mouth='grit'),
    'happy': dict(bob=1, lean=4, head=9, eye='narrow', mouth='grin'),
}
POSE_ORDER = ('idle', 'walk1', 'scared', 'walk2', 'jump', 'blink', 'aim', 'hurt', 'happy')
SHOULDER = (40, 54)       # where the arm layer is attached, before the kind's own shift


def shoulder(kind):
    """The arm pivot of a kind, in body units."""
    return 50 + (SHOULDER[0] - 50) * KX[kind], SHOULDER[1] + HY[kind] * SHOULDER[1] / 60


def helmet(cv, team, U, rnd):
    c = PAL
    band = c['band'][team]
    if team == 0:
        cv.part(SM(*U([(31, 80), (34, 92), (45, 99), (57, 97), (66, 88), (68, 80), (50, 79)])), c['steel'], 8, tex=1, rust='#6b4227', bump=1.2)
        cv.part(SM(*U([(20, 79), (28, 84), (48, 84.5), (66, 81), (79, 73.5), (70, 75), (50, 78.5), (30, 77)])), c['steel'], 3, tex=1, rust='#6b4227')
        cv.part(LN(3.6, *U([(33, 85.5), (48, 87.5), (66, 84)])), band, 1.5, ow=.6, bias=.15)
    else:
        cv.part(SM(*U([(32, 76), (33, 90), (43, 99), (55, 98), (65, 89), (68, 79), (50, 79)])), c['steelb'], 8, tex=1, rust='#59493d', bump=1.2)
        cv.part(SM(*U([(35, 93), (42, 103), (52, 104), (63, 93), (54, 99), (44, 99)])), c['steelb'], 2.5, tex=1)
        cv.part(SM(*U([(24, 73), (31, 79), (36, 80), (33, 74)])), c['steelb'], 2.5)
        cv.part(SM(*U([(60, 81), (70, 79), (78, 73), (69, 75.5), (60, 78)])), c['steelb'], 2.5)
        cv.part(LN(3.2, *U([(34, 82), (48, 84), (66, 81)])), c['leather'], 1.5, ow=.5)
        cv.part(EL(*U([(56, 89)])[0], 5, 5), band, 2, ow=.7, bias=.15)
    for i in range(6):
        a = rnd.uniform(37, 60)
        b = rnd.uniform(86, 95)
        cv.flat(LN(.6, *U([(a, b), (a + rnd.uniform(2, 5), b + rnd.uniform(-2, 2))])), '#efe6cf' if i % 2 else INK, .7, clip=True)


def head(cv, team, kind, U, rnd, eye, mouth):
    c = PAL
    shape = SM(*U([(31, 58), (31, 72), (38, 86), (52, 90), (65, 83), (76, 72), (88, 65), (95, 62), (95, 57), (88, 53), (76, 50), (64, 46), (48, 46)]))
    if mouth in ('shout', 'grin'):   # the lower jaw drops behind the muzzle
        d = 9 if mouth == 'shout' else 3
        cv.part(SM(*U([(64, 53), (68, 46 - d * .4), (80, 45 - d), (89, 47 - d), (90, 51 - d * .6), (80, 53), (70, 56)])), c['furl'], 3, tex=.8)
        cv.flat(SM(*U([(68, 55), (74, 49 - d * .45), (84, 48.6 - d * .8), (89, 51 - d * .5), (92, 56), (80, 55)])), '#3a0f0e', 1)
        if mouth == 'shout':
            cv.flat(SM(*U([(73, 49), (79, 43.4), (85, 43.6), (82, 48)])), '#b0453c', 1)
    cv.part(shape, c['fur'], 9, tex=.9)
    cv.part(SM(*U([(62, 54), (72, 60), (86, 59.5), (93, 58), (87, 53.5), (76, 50.5), (66, 48)])), c['furl'], 4, ink=False, tex=.7, clip=True)
    for i in range(130):
        a = rnd.uniform(36, 84)
        b = rnd.uniform(50, 86)
        if b > 86 - max(0, a - 52) * .62 or b < 50 + max(0, a - 70) * .25:
            continue
        L = rnd.uniform(2.5, 5.5)
        cv.flat(LN(.6, *U([(a, b), (a - L, b - L * .45)])), c['furl'] if rnd.random() < .45 else '#241a14', .5, clip=True)
    # collar turned up around the neck
    cv.part(SM(*U([(30, 46), (28, 57), (36, 60), (50, 54), (62, 54), (66, 50), (63, 43), (48, 42)])), c['coatd'][team], 4, tex=.8)
    # mouth
    if mouth == 'line':
        cv.flat(LN(1.2, *U([(90, 55), (82, 53.5), (74, 55.5), (70, 58.5)])), INK, .95)
        for tx in (83.5, 86.8):
            cv.part(P(*U([(tx, 53.6), (tx + 2.8, 54), (tx + 2.6, 49), (tx + .4, 49.2)])), c['claw'], 1, ow=.7)
    elif mouth == 'grit':
        cv.flat(SM(*U([(91, 56), (82, 55.6), (72, 58.6), (70, 56), (76, 51), (86, 50.4), (91, 52.6)])), INK, 1)
        for i in range(6):
            x = 73 + i * 3
            cv.flat(P(*U([(x, 55.6 - i * .1), (x + 2.3, 55.4 - i * .1), (x + 2.2, 51.8), (x + .1, 52)])), c['claw'], 1)
    else:
        for i in range(5):
            x = 73.5 + i * 3.5
            cv.flat(P(*U([(x, 55), (x + 2.8, 55), (x + 1.8, 50.6), (x + .8, 50.6)])), c['claw'], 1)
        cv.flat(LN(1.2, *U([(91, 56), (82, 55), (74, 56.4), (69, 60)])), INK, .95)
    cv.part(EL(*U([(94.5, 60)])[0], 4.2, 3.7, -12), c['nose'], 2.2, tex=.2, bump=1.4)
    cv.flat(EL(*U([(94, 61.8)])[0], 1.3, .8), '#c9b6b0', .8)
    for i in range(4):
        cv.flat(LN(.45, *U([(84, 57 + i * .8), (80 - i, 64 - i * 4.2 + 2)])), INK, .6)
    # eye and brow
    if eye == 'closed':
        cv.flat(LN(1.5, *U([(61.5, 70), (66, 68.4), (72.5, 69.4)])), INK, 1)
    elif eye == 'pain':
        cv.flat(LN(1.8, *U([(62, 73), (71.5, 70), (62, 66.6)])), INK, 1)
    elif eye == 'wide':
        cv.flat(EL(*U([(67.4, 70.6)])[0], 6.2, 5.6), INK, 1)
        cv.flat(EL(*U([(67.6, 70.6)])[0], 4.9, 4.3), c['eye'], 1)
        cv.flat(EL(*U([(69.4, 70.4)])[0], 1.3, 1.5), INK, 1)
    else:
        dy = -.4 if eye == 'aim' else 0
        cv.flat(SM(*U([(60.4, 70), (66, 74), (73.6, 70), (67, 66.4)])), INK, .98)
        cv.flat(EL(*U([(67.6, 69.8 + dy)])[0], 3, 1.4 if eye == 'aim' else 1.9), c['eye'], 1)
        cv.flat(EL(*U([(68.8, 69.8 + dy)])[0], 1.05, 1.7), INK, 1)
    if eye in ('wide', 'closed'):
        lift = 4.6 if eye == 'wide' else 0
        cv.part(SM(*U([(56, 74.5 + lift * .6), (62, 78.4 + lift), (70, 76.5 + lift), (75, 72 + lift * .8), (69, 74 + lift), (62, 75.4 + lift)])), c['fur'], 2, ow=.9)
    else:
        cv.part(SM(*U([(56, 73.5), (62, 78), (70, 74.5), (75.5, 69.5), (69, 71.3), (62, 73)])), c['fur'], 2, ow=.8)
    if kind == 'lean':       # an old scar through the brow
        cv.flat(LN(1.7, *U([(63, 82), (66.5, 74), (72, 61)])), '#d59c88', 1)
        for q in ((64.6, 78), (69.6, 66.5)):
            cv.flat(LN(.8, *U([(q[0] - 2.6, q[1] - .8), (q[0] + 2.6, q[1] + .8)])), '#d59c88', 1)
    if kind == 'heavy':      # grey stubble and a chewed match
        for i in range(60):
            a = rnd.uniform(66, 84)
            b = rnd.uniform(48.5, 53)
            cv.flat(LN(.5, *U([(a, b), (a - .8, b - 2.2)])), '#d9ccb6' if i % 2 else INK, .8, clip=True)
        if mouth in ('line', 'grit'):
            cv.flat(LN(2.4, *U([(86, 54), (96, 49.4)])), INK, 1)
            cv.flat(LN(1.2, *U([(86, 54), (96, 49.4)])), '#e2c88e', 1)
            cv.flat(EL(*U([(96.6, 49.2)])[0], 1.8, 1.6), '#7d2019', 1)
    if kind == 'small':      # field dressing over one ear
        cv.part(SM(*U([(33, 64), (36, 76), (47, 80), (52, 76), (42, 70), (38, 60)])), c['cloth'], 2.5)
        cv.flat(EL(*U([(41, 72)])[0], 3, 2.2), '#a02a20', .85)


def body(cv, team, kind, pose='idle', seed=0):
    """Everything but the arms. Feet at the origin."""
    c = PAL
    q = POSES[pose]
    rnd = random.Random(seed + team * 7 + KINDS.index(kind) * 31)
    kx, hy = KX[kind], HY[kind]
    B = lambda p: [(50 + (a - 50) * kx, b + (hy * b / 60 if b > 20 else 0)) for a, b in p]
    U = lambda p: [(a + (2 if kind == 'heavy' else 0), b + hy) for a, b in p]
    coat, coatd = c['coat'][team], c['coatd'][team]
    boots = q.get('boots', ((0, 0, 0), (0, 0, 0)))
    bob, lean, tilt = q.get('bob', 0), q.get('lean', 0), q.get('head', 0)
    with cv.push(scale(SIZE[kind]) @ move(-50, 0)):
        # legs swing under the coat, behind the pack
        for bx, (dx, dy, an) in zip((39, 60), boots):
            top = bx + dx * .3
            x = bx + dx
            cv.part(SM((x - 8, 8 + dy), (top - 7, 24 + bob), (top + 7, 24 + bob), (x + 8, 8 + dy)), coatd, 4)
            with cv.push(move(0, dy) @ rot(an, x, 8)):
                cv.part(SM((x - 9, 0), (x - 10, 9), (x - 3, 13), (x + 6, 10), (x + 15, 6), (x + 15, 0)), c['leather'], 3.5)
                cv.flat(P((x - 9, -.5), (x - 9, 1.8), (x + 14.5, 1.8), (x + 14.5, -.5)), INK, .9)
        with cv.push(move(0, bob) @ rot(lean, 50, 16)):
            cv.part(SM(*B([(20, 30), (17, 46), (21, 60), (34, 62), (38, 44), (34, 28)])), c['leather'], 5)
            cv.part(EL(*B([(25, 64)])[0], 10, 6, 12), c['cloth'], 4)
            cv.part(LN(1.8, *B([(22, 58), (21, 70)])), c['leather'], 1, ink=False)
            cv.part(SM(*B([(27, 13), (25, 30), (27, 48), (35, 62), (50, 66), (64, 60), (71, 46), (72, 28), (75, 12), (62, 9), (50, 11), (38, 8)])), coat, 11, tex=.8)
            cv.flat(LN(1.4, *B([(57, 62), (60, 40), (59, 12)])), INK, .7, clip=True)
            for by in (22, 44, 52):
                cv.part(EL(*B([(63, by)])[0], 1.7, 1.7), c['metal'], 1, ow=.5)
            cv.part(LN(5, *B([(26.5, 33), (45, 30), (72, 33)])), c['leather'], 2.5)
            cv.part(P(*B([(55, 28.5), (62, 28.5), (62, 35), (55, 35)])), c['metal'], 2, ow=.6)
            for px in (36, 46):
                cv.part(P(*B([(px - 4, 24), (px + 4, 23.5), (px + 4, 31), (px - 4, 31.5)])), c['leather'], 2)
            with cv.push(rot(tilt, 48, 52 + hy)):
                head(cv, team, kind, U, rnd, q.get('eye', 'narrow'), q.get('mouth', 'line'))
                helmet(cv, team, U, rnd)


def hand(cv, cx, cy, r, ang, spread=21):
    c = PAL
    for j in range(4):
        an = math.radians(ang + (j - 1.5) * spread)
        a0 = (cx + math.cos(an) * r * .6, cy + math.sin(an) * r * .6)
        a1 = (cx + math.cos(an) * r * 2, cy + math.sin(an) * r * 2 - 1)
        nx, ny = -math.sin(an) * 1.9, math.cos(an) * 1.9
        cv.part(P((a0[0] + nx, a0[1] + ny), a1, (a0[0] - nx, a0[1] - ny)), c['claw'], 1.3, ow=.8, tex=.9)
    cv.part(EL(cx, cy, r * 1.05, r * .86, ang), c['skin'], 4, tex=1)


def arm(cv, team, sh, el, ha, near, r=7.2, ang=20, band=True, spread=21):
    c = PAL
    col = c['coat'][team] if near else c['coatd'][team]
    w = 14.5 if near else 11
    d = np.array(ha, float) - np.array(el, float)
    d /= np.hypot(*d) + 1e-6
    cv.part(LN(w, sh, el, (ha[0] - d[0] * 4, ha[1] - d[1] * 4)), col, 6 if near else 4, tex=.8)
    if near and band:
        m = ((sh[0] + el[0]) / 2, (sh[1] + el[1]) / 2)
        e = np.array(el, float) - np.array(sh, float)
        e /= np.hypot(*e) + 1e-6
        cv.part(LN(w + 1, (m[0] - e[0] * 2.4, m[1] - e[1] * 2.4), (m[0] + e[0] * 2.4, m[1] + e[1] * 2.4)), c['band'][team], 5, tex=.5, ow=.8, bias=.1)
    hand(cv, ha[0], ha[1], r, ang, spread)


GUNS = dict(rifle=gear.rifle, mg=gear.machinegun, launcher=gear.launcher, blaster=gear.blaster,
            mega=lambda cv: gear.launcher(cv, gear.megabomb), drill=lambda cv: gear.launcher(cv, gear.drill), shovel=gear.shovel,
            shotgun=gear.shotgun, antitank=gear.antitank, flamer=gear.flamer, tesla=gear.tesla, mortar=gear.mortar, salvo=gear.salvo,
            homing=lambda cv: gear.launcher(cv, gear.seeker), harpoon=gear.harpoongun, cannon=gear.cannon)
THROWN = dict(grenade=gear.grenade, cluster=gear.cluster, molotov=gear.molotov, sticky=gear.sticky, gas=gear.gascan, vacuum=gear.vacuum,
              club=gear.club, empty=None)
HELD = dict(radio=gear.radio, pendant=gear.pendant, dish=gear.dish)
RIGS = tuple(GUNS) + tuple(THROWN) + tuple(HELD) + ('dynamite', 'mine', 'rat', 'flare', 'binoc', 'swing', 'flail')


def rig(cv, team, what):
    """Both arms and what they hold, aimed to the right; the shoulder is the origin."""
    with cv.push(move(-SHOULDER[0], -SHOULDER[1])):
        if what in GUNS:
            arm(cv, team, (58, 52), (70, 42), (82, 36.5), False, 6.4, 35)
            with cv.push(move(62, 39.5)):
                GUNS[what](cv)
            arm(cv, team, (40, 54), (47, 33), (60, 35.5), True)
        elif what in THROWN:
            # wound up to throw: the near arm is cocked back over the shoulder, the far one points the way
            arm(cv, team, (58, 52), (72, 50), (88, 54), False, 6.4, 8)
            if THROWN[what]:
                with cv.push(move(17, 84) @ rot(72) if what == 'club' else move(17, 92) @ rot(18)):
                    THROWN[what](cv)
                arm(cv, team, (40, 54), (21, 60), (18, 82), True, ang=80)
            else:
                arm(cv, team, (40, 54), (58, 57), (76, 50), True, ang=-20)
        elif what == 'dynamite':
            arm(cv, team, (58, 52), (74, 40), (86, 32), False, 6.4, 120)
            with cv.push(move(76, 22) @ rot(-8)):
                gear.dynamite(cv)
            arm(cv, team, (40, 54), (46, 33), (66, 30), True, ang=30)
        elif what == 'mine':
            arm(cv, team, (58, 52), (76, 40), (92, 33), False, 6.4, 100)
            with cv.push(move(80, 32) @ rot(6) @ scale(1.15)):
                gear.mine(cv)
            arm(cv, team, (40, 54), (48, 33), (68, 31), True, ang=25)
        elif what == 'rat':
            arm(cv, team, (58, 52), (74, 38), (92, 33), False, 6.4, 60)
            with cv.push(move(78, 33) @ rot(8) @ scale(.95)):
                gear.rat(cv, 1)
            arm(cv, team, (40, 54), (47, 32), (70, 33), True, ang=40)
        elif what in HELD:
            arm(cv, team, (58, 52), (72, 46), (88, 52), False, 6.4, 20)
            with cv.push(move(68, 60) @ rot(-6)):
                HELD[what](cv)
            arm(cv, team, (40, 54), (48, 36), (64, 50), True, ang=50)
        elif what == 'flare':
            arm(cv, team, (58, 52), (70, 40), (60, 34), False, 6.4, 170)
            with cv.push(move(75, 88) @ rot(62)):
                gear.flaregun(cv)
            arm(cv, team, (40, 54), (60, 62), (74, 80), True, ang=70)
        elif what == 'binoc':
            arm(cv, team, (58, 52), (78, 50), (87, 64), False, 6.4, 90)
            with cv.push(move(80, 69) @ rot(4)):
                gear.binoculars(cv)
            arm(cv, team, (40, 54), (58, 44), (74, 62), True, ang=70)
        elif what == 'swing':
            arm(cv, team, (58, 52), (68, 40), (62, 34), False, 6.4, 200)
            with cv.push(move(80, 50) @ rot(-12)):
                gear.club(cv)
            arm(cv, team, (40, 54), (60, 57), (79, 50), True, ang=10)
        elif what == 'flail':
            arm(cv, team, (56, 52), (74, 62), (86, 80), False, 6.4, 60, spread=27)
            arm(cv, team, (40, 54), (22, 62), (14, 82), True, ang=108, spread=27)


def grave(cv, team):
    """A mound, a crossed plank marker and the helmet left on it."""
    rnd = random.Random(9 + team)
    cv.part(P((-3.4, 6), (3.4, 6), (3, 62), (-3.4, 61)), PAL['wood'], 3, tex=1)
    cv.part(P((-20, 38), (20, 40), (20, 47), (-20, 45)), PAL['wood'], 3, tex=1)
    for x in (-15, 15):
        cv.flat(EL(x, 42.4, 1.3, 1.3), INK, 1)
    with cv.push(rot(-9, 0, 60) @ scale(.86) @ move(-49, -12)):
        helmet(cv, team, lambda p: p, rnd)
    cv.part(SM((-31, 0), (-24, 9), (-8, 15), (6, 14), (22, 9), (31, 0)), '#6b5a49', 7, tex=1.3)
    for i in range(9):
        x = rnd.uniform(-22, 22)
        cv.part(EL(x, rnd.uniform(2, 9 - abs(x) * .2), rnd.uniform(1.4, 3), rnd.uniform(1, 2)), rnd.choice(['#d8cbb0', '#a39d92', '#4b4038']), 1, ow=.8, clip=True)
