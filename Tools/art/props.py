"""Scenery: trench props, tower furniture, flags. Origin = middle of the foot, sample units."""
import random
from eng import *

C = dict(conc='#d8cbb0', brick='#b2503a', wood='#a8835c', steel='#a39d92', sand='#d4c193', dirt='#6b5a49', near='#1d1415',
         rust='#6b4227', red='#d2342a', blue='#2b74c4', bone='#ecd9ae', green='#6f7a4a', cloth='#e6dac0', lamp='#ffe7a0')


def plank(cv, x0, y0, x1, y1, col=None, seed=0, **kw):
    """A board or bar with nicked edges, drawn along the segment's bounding box."""
    r = random.Random(seed + int(x0 * 7 + y0 * 13))
    w, h = x1 - x0, y1 - y0
    N, M = max(2, int(w / 12)), max(2, int(h / 12))
    nick = lambda: r.uniform(1, 2.6) if r.random() < .16 else r.uniform(0, .6)
    e = [(x0 + w * i / N, y0 + nick()) for i in range(N)] + [(x1 - nick(), y0 + h * i / M) for i in range(M)]
    e += [(x1 - w * i / N, y1 - nick()) for i in range(N)] + [(x0 + nick(), y1 - h * i / M) for i in range(M)]
    cv.part(P(*e), col or C['wood'], 3, tex=1.1, **kw)
    long = w > h
    n = max(1, round((h if long else w) / 5))
    for i in range(1, n):
        a = ((x0 + 1, y0 + h * i / n), (x1 - 1, y0 + h * i / n + r.uniform(-.6, .6))) if long else ((x0 + w * i / n, y0 + 1), (x0 + w * i / n + r.uniform(-.6, .6), y1 - 1))
        cv.flat(LN(.8, *a), INK, .65, clip=True)


def sandbags(cv, n, rows):
    for r in range(rows):
        for i in range(n - r):
            x = (i - (n - r - 1) / 2) * 17
            y = 4.5 + r * 8.2
            cv.part(SM((x - 9, y - 3.5), (x - 8.5, y + 3.4), (x, y + 4.8), (x + 8.5, y + 3.4), (x + 9, y - 3.5), (x, y - 4.6)), C['sand'], 3.4, tex=1.1, ow=1.6)
            cv.flat(LN(.9, (x - 6.5, y + 3), (x - 6.5, y - 3)), INK, .8)


def wire(cv, n=3):
    """Crossed stakes with barbed wire strung between them."""
    w = 40
    x0 = -(n - 1) * w / 2
    for i in range(n):
        x = x0 + i * w
        for s in (1, -1):
            cv.flat(LN(4.2, (x - 7 * s, -2), (x + 7 * s, 30)), INK)
            cv.flat(LN(1.4, (x - 7 * s - .6, 0), (x + 7 * s - .6, 29)), '#6d4c32')
    rnd = random.Random(4)
    for yb, sag in ((25, 5), (14, 4)):
        pts = []
        for i in range(n - 1):
            for k in range(9):
                t = k / 8
                pts.append((x0 + (i + t) * w, yb - sag * 4 * t * (1 - t) + rnd.uniform(-.6, .6)))
        cv.flat(LN(1.3, *pts), INK)
        for p in pts[2::3]:
            cv.flat(LN(1.1, (p[0] - 2.4, p[1] - 2.4), (p[0] + 2.4, p[1] + 2.4)), INK)
            cv.flat(LN(1.1, (p[0] - 2.4, p[1] + 2.4), (p[0] + 2.4, p[1] - 2.4)), INK)


def coil(cv, w=64):
    p = []
    n = int(w / 1.0)
    for i in range(n):
        a = i * .42
        p.append((-w / 2 + w * i / n + 8 * math.cos(a), 10 + 10 * math.sin(a)))
    cv.flat(LN(1.4, *p), INK)
    for q in p[::7]:
        cv.flat(LN(1.1, (q[0] - 2.2, q[1] - 2.2), (q[0] + 2.2, q[1] + 2.2)), INK)


def hedgehog(cv):
    for a, b in (((-20, -2), (17, 30)), ((20, -2), (-17, 30)), ((-3, -3), (4, 38))):
        cv.part(LN(6.4, a, b), C['steel'], 2.4, tex=1, rust=C['rust'])
    cv.part(EL(0, 14.6, 4, 4), C['steel'], 2, rust=C['rust'])


def deadtree(cv, seed):
    """A shelled tree: split trunk, bare branches."""
    r = random.Random(seed)
    lean = r.uniform(-8, 8)
    H0 = 78 + r.uniform(0, 26)
    def branch(x, y, a, L, w, depth):
        px, py = x, y
        n = 4
        pts = [(x, y)]
        for i in range(n):
            a += r.uniform(-.3, .3)
            px += math.cos(a) * L / n
            py += math.sin(a) * L / n
            pts.append((px, py))
            if depth and i >= 1 and r.random() < .75:
                branch(px, py, a + r.choice((-1, 1)) * r.uniform(.6, 1.1), L * .55, w * .55, depth - 1)
        q = np.array(pts)
        t = np.gradient(q, axis=0)
        t /= np.hypot(t[:, 0], t[:, 1])[:, None]
        nrm = np.stack([-t[:, 1], t[:, 0]], 1)
        ws = np.linspace(w, w * .18, len(q))[:, None] * .5
        cv.part(('p', np.vstack([q + nrm * ws, (q - nrm * ws)[::-1]])), '#4b3a30', max(1.2, w * .4), tex=1, ow=1.4)
    branch(lean * .7, H0 * .55, math.pi / 2 + .75, 34, 5.4, 1)
    branch(lean * .5, H0 * .42, math.pi / 2 - .85, 38, 6, 1)
    branch(lean * .85, H0 * .74, math.pi / 2 - .5, 26, 4.4, 1)
    cv.part(P((-9, -2), (-5.4, 12), (-5 + lean * .5, H0 * .5), (-4 + lean, H0 * .9), (-1 + lean, H0), (0 + lean, H0 * .9), (3 + lean, H0 * 1.04), (4 + lean, H0 * .86), (5.4 + lean * .5, H0 * .5), (6, 12), (11, -2)), '#4b3a30', 4.4, tex=1.2)
    for i in range(7):
        y = r.uniform(8, H0 * .85)
        cv.flat(LN(.9, (lean * y / H0 + r.uniform(-3, 2), y), (lean * y / H0 + r.uniform(-2, 3), y + r.uniform(5, 12))), INK, .9, clip=True)
    cv.part(SM((-15, -3), (-9, 3), (-2, 5), (7, 4), (16, -3)), C['dirt'], 3, tex=1.2)


def crate(cv):
    cv.part(P((-15, 0), (15, 0), (15, 25), (-15, 25)), C['wood'], 4, tex=1)
    for x in (-5, 5):
        cv.flat(LN(1, (x, 1), (x, 24)), INK, .7)
    cv.part(LN(5, (-12, 3), (12, 22)), C['wood'], 1.6, tex=.8, ow=1)
    for a in (((-15, 0), (15, 0), (15, 5), (-15, 5)), ((-15, 20), (15, 20), (15, 25), (-15, 25))):
        cv.part(P(*a), C['wood'], 1.8, ow=1.1)
        for x in (-12, 12):
            cv.flat(EL(x, (a[0][1] + a[2][1]) / 2, 1, 1), INK)


def ammo(cv):
    cv.part(P((-19, 0), (19, 0), (19, 14), (-19, 14)), C['green'], 3, tex=1)
    cv.part(P((-20, 12), (20, 12), (20, 17), (-20, 17)), C['green'], 1.8, ow=1.3)
    skull(cv, 0, 7, .36)
    for x in (-14, 14):
        cv.part(P((x - 2, 8), (x + 2, 8), (x + 2, 14), (x - 2, 14)), C['steel'], 1, ow=.9)


def skull(cv, x, y, k, col=None):
    col = col or C['bone']
    with cv.push(move(x, y) @ scale(k)):
        cv.flat(SM((-11, 0), (-10, 10), (0, 15), (10, 10), (11, 0), (6, -5), (5, -11), (-5, -11), (-6, -5)), col)
        for s in (1, -1):
            cv.flat(EL(4.6 * s, 2, 3.2, 3.8), INK)
        cv.flat(P((-1.6, -3.4), (1.6, -3.4), (0, .2)), INK)
        for q in (-2.4, 0, 2.4):
            cv.flat(LN(1, (q, -7), (q, -11)), INK)


def barrel(cv, red=False):
    cv.part(SM((-12, 1), (-13, 8), (-12.6, 24), (-12, 31), (0, 33), (12, 31), (12.6, 24), (13, 8), (12, 1), (0, -1)), C['red'] if red else C['steel'], 6, tex=1.1, rust=C['rust'])
    for y in (10, 21):
        cv.part(LN(2.4, (-13, y), (0, y - 1.4), (13, y)), C['steel'], 1, ow=.8)
    cv.part(EL(0, 31.4, 11.4, 2.6), '#55524e', 1, ow=1)
    if red:
        skull(cv, 0, 15.4, .32)


def sign(cv, words=True):
    cv.part(P((-2.6, -2), (2.6, -2), (2.2, 44), (-2.4, 43)), C['wood'], 2, tex=1)
    with cv.push(rot(-6, 0, 36)):
        cv.part(P((-21, 25), (20, 24), (22, 47), (-20, 49)), C['wood'], 3.4, tex=1)
        skull(cv, 0, 37.5, .62)


def bomb(cv):
    """A dud stuck nose down in the mud."""
    with cv.push(rot(-20)):
        cv.part(P((-4, 30), (-12, 42), (-12, 54), (-3, 46), (3, 46), (12, 54), (12, 42), (4, 30)), C['steel'], 2.5, rust=C['rust'])
        cv.part(SM((0, -8), (-10, 3), (-11, 20), (-5, 36), (5, 36), (11, 20), (10, 3)), C['steel'], 6, rust=C['rust'])
        cv.part(LN(3, (-10.5, 23), (10.5, 23)), C['red'], 1.5, ow=.8)
    cv.part(SM((-24, -4), (-15, 3), (-4, 5), (9, 4), (22, -4)), C['dirt'], 3.4, tex=1.2)


def table(cv):
    for x in (-19, 15):
        cv.part(P((x, 0), (x + 4, 0), (x + 4, 17), (x, 17)), C['wood'], 1.6)
    plank(cv, -23, 16, 23, 21)
    cv.part(P((-14, 21), (7, 21), (10, 24), (-11, 23.4)), C['cloth'], 1, ow=1, tex=.8)
    cv.flat(LN(.8, (-8, 21.8), (-2, 22.8), (4, 22)), C['red'])
    cv.part(P((13, 21), (18, 21), (18.4, 27.4), (12.6, 27.4)), C['steel'], 1.6, ow=1.2)


def stool(cv):
    for a, b in (((-7, 0), (-4, 13)), ((7, 0), (4, 13))):
        cv.part(LN(3, a, b), C['wood'], 1, ow=1.2)
    plank(cv, -9, 12, 9, 16)


def bunk(cv):
    for x in (-27, 23):
        cv.part(P((x, 0), (x + 4, 0), (x + 4, 24 if x < 0 else 18), (x, 24 if x < 0 else 18)), C['steel'], 1.6, rust=C['rust'])
    cv.part(P((-25, 6), (25, 6), (25, 10), (-25, 10)), C['steel'], 1.4, rust=C['rust'])
    cv.part(SM((-24, 9), (-24, 16), (-6, 16), (10, 17), (25, 15), (25, 9), (0, 8)), C['green'], 4, tex=1.1)
    cv.part(SM((-23, 14), (-23, 20), (-13, 21), (-9, 16), (-14, 13)), C['cloth'], 2.6)


def stove(cv):
    cv.part(P((-3.6, 24), (3.6, 24), (3.6, 62), (-3.6, 62)), C['steel'], 2, rust=C['rust'])
    for x in (-9, 7):
        cv.part(P((x, 0), (x + 3, 0), (x + 3, 6), (x, 6)), C['steel'], 1)
    cv.part(SM((-12, 4), (-13, 14), (-11, 26), (0, 28), (11, 26), (13, 14), (12, 4), (0, 3)), '#6a655e', 5, tex=1, rust=C['rust'])
    cv.part(P((-7, 8), (7, 8), (7, 17), (-7, 17)), '#3a1512', 1, ow=1.3, emit=True)
    cv.flat(SM((-5, 9), (-4.4, 13), (-2, 11.6), (0, 16), (2.6, 12), (4.6, 14), (5, 9)), '#f0972e')
    cv.flat(SM((-2.6, 9), (-1, 12.4), (1.6, 10.6), (2.8, 9)), '#fbe08a')


def shelf(cv):
    for x in (-15, 12):
        cv.part(P((x, 0), (x + 3, 0), (x + 3, 48), (x, 48)), C['wood'], 1.4)
    r = random.Random(3)
    for row in range(3):
        y = 5 + row * 15
        x = -11
        while x < 9:
            w = r.uniform(3.4, 5)
            h = r.uniform(7, 11)
            if row == 1:
                cv.part(SM((x, y + 3), (x, y + h * .7), (x + w * .5, y + h + 1), (x + w, y + h * .7), (x + w, y + 3)), '#c79a4a', 1.4, ow=1)
            else:
                cv.part(P((x, y + 3), (x + w, y + 3), (x + w, y + 3 + h), (x, y + 3 + h)), r.choice([C['red'], C['green'], C['cloth'], '#56666f']), 1.3, ow=1)
            x += w + .6
        plank(cv, -16, y, 16, y + 3.4)


def radio(cv):
    cv.part(P((-13, 0), (13, 0), (13, 20), (-13, 20)), C['green'], 3, tex=1)
    cv.part(EL(-5.4, 11, 4.4, 4.4), C['cloth'], 1.4, ow=1)
    cv.flat(LN(.9, (-5.4, 11), (-2.6, 13)), C['red'])
    for y in (7, 11, 15):
        cv.flat(LN(1.3, (2, y), (10, y)), INK)
    cv.flat(LN(1.4, (9, 20), (17, 46)), INK)


def lamp(cv):
    """Hangs down from the origin."""
    cv.flat(LN(1.8, (0, 0), (0, -13)), INK)
    cv.part(P((-9.6, -23), (9.6, -23), (3, -13), (-3, -13)), C['steel'], 2.2, ow=1.6)
    cv.flat(EL(0, -24, 4, 3.2), INK)
    cv.flat(EL(0, -24, 3, 2.4), C['lamp'])


def poster(cv, k):
    with cv.push(rot(-4 if k else 3)):
        cv.part(P((-9, -13), (9, -13), (9, 13), (-9, 13)), C['cloth'] if k else C['red'], 1.4, ow=1.2, tex=.9)
        if k:
            skull(cv, 0, 2, .5, C['red'])
            cv.flat(LN(1.6, (-6, -9), (6, -9)), INK)
        else:
            cv.flat(P((-5, -4), (0, 9), (5, -4), (1.6, -4), (1.6, -10), (-1.6, -10), (-1.6, -4)), C['bone'])


def pole(cv, h=58):
    cv.part(LN(3, (0, 0), (0, h)), C['steel'], 1.4, ow=1.4)
    cv.part(EL(0, h + 1, 2.8, 2.8), '#c79a4a', 1.2, ow=1.2)


def flag(cv, team, f):
    """Torn banner, three frames of flutter; the hoist is at x = 0, top at y = 0."""
    ph = f * 2.094
    top = []
    bot = []
    for i in range(9):
        x = i * 5
        k = i / 8
        top.append((x, -1 + 3 * k * math.sin(ph - i * .9)))
        bot.append((x, -24 + 3.4 * k * math.sin(ph - i * .9 - .5) + (2.6 if i % 2 else -1.4) * (k > .2)))
    end = [(42 + 2 * math.sin(ph), -6 + 3 * math.sin(ph - 7)), (35 + math.sin(ph), -11 + 3 * math.sin(ph - 6.4)), (44 + 2 * math.sin(ph + 1), -16 + 3 * math.sin(ph - 7.4)), (37, -19 + 2 * math.sin(ph - 6.6))]
    cv.part(P(*top, *end, *bot[::-1]), C['red'] if team == 0 else C['blue'], 4, tex=1.2, ow=1.6)
    with cv.push(move(16, -12.5 + 1.2 * math.sin(ph - 2.9))):
        if team == 0:   # crossed claws for red, a wing for blue
            for a in (-35, 0, 35):
                with cv.push(rot(a, 0, -7)):
                    cv.flat(SM((-1.9, -6), (0, 8), (1.9, -6)), C['bone'])
        else:
            for i in range(3):
                cv.flat(SM((-7, 3 - i * 3.6), (1, 5 - i * 3.6), (9 - i * 2.4, 4.6 - i * 3.6), (1, 1.6 - i * 3.6)), C['bone'])


def shade(cv, w, h):
    """The black wedge of shadow inside a room, with inked hatching on its slanted edge."""
    cv.flat(P((0, 0), (w, 0), (w * .6, h), (0, h)), '#120b0c')
    r = random.Random(5)
    for i in range(26):
        y = h * (i + .5) / 26
        x = w - w * .4 * y / h
        L = r.uniform(5, 20)
        cv.flat(P((x - 4, y - 1.5), (x + L, y - .5), (x - 4, y + 1.7)), '#120b0c')


# ---------------- pieces of the towers; units are world pixels ----------------

def stairs(cv, stage, d):
    """An open flight of wooden stairs climbing to the right (d = 1) or to the left (d = -1).
    The feet walk along the line from (0, 26) to (200, 150); the body of the block is the wedge below it."""
    r = random.Random(40 + stage * 3 + d)
    T = lambda x: 26 + .62 * x
    B = lambda x: 14 + .48 * x
    q = lambda *p: [(x * d, y) for x, y in p]
    W1, W2 = '#a07a52', '#b18a5e'
    def bar(a, b, w, col=W1, infl=2.2, ow=None):
        """A board from a to b (centre line), with nicked edges."""
        a, b = np.array(a, float), np.array(b, float)
        t = b - a
        L = math.hypot(*t)
        t /= L
        n = np.array([-t[1], t[0]])
        N = max(2, int(L / 14))
        jig = lambda: r.uniform(-.5, .5) + (r.uniform(.8, 1.8) if r.random() < .13 else 0)
        up = [a + t * L * i / N + n * (w / 2 - jig()) for i in range(N + 1)]
        dn = [a + t * L * i / N - n * (w / 2 - jig()) for i in range(N + 1)]
        cv.part(P(*q(*(up + dn[::-1]))), col, infl, tex=1.1, ow=ow)
        cv.flat(LN(.8, *q(a + t * 3 + n * .4, b - t * 3 + n * r.uniform(-.6, .6))), INK, .6, clip=True)
    # what holds the flight up
    for i, x in enumerate((38, 78, 118, 158)):
        if stage == 2 and i == 1:
            continue
        bar((x, B(x) + 2), (x + (5 if stage == 1 and i == 2 else 0), T(x) - 5), 4.4, '#8a6846', 1.6)
    for i, x in enumerate((78, 118, 158)):
        if stage == 0 or (stage == 1 and i != 1) or (stage == 2 and i == 2):
            bar((x + 2, B(x) + 4), (x + 38, T(x + 38) - 8), 3.4, '#7d5e40', 1.4)
    bar((196, B(196)), (196, T(196) - 1), 6.4, '#8a6846', 2)
    if stage == 2:
        bar((2, B(2) + 2.4), (92, B(92) + 1), 6, W1)
        bar((104, B(104) - 3), (199, B(199) + 2.4), 6, W1)
        bar((86, B(86) - 1), (70, B(70) - 24), 4.4, '#8a6846', 1.6)          # a board hanging by one nail
    else:
        bar((2, B(2) + 2.4), (199, B(199) + 2.4), 6, W1)
    bar((1, T(1) - 5), (199, T(199) - 5), 8.4, W2, 3)
    if stage:
        for x in ((64, 142) if stage == 1 else (30, 84, 128, 172)):
            y = T(x) - 5
            cv.flat(LN(1.3, *q((x - 3, y + 6), (x + 1.4, y + 2), (x - 1, y - 1), (x + 3, y - 6))), INK, clip=True)
    # treads
    n = 12
    run = 200 / n
    gone = {0: (), 1: (4,), 2: (2, 5, 6, 9)}[stage]
    broken = {0: (), 1: (8,), 2: (3, 10)}[stage]
    for k in range(n):
        x0, x1 = k * run, (k + 1) * run
        y = T((x0 + x1) / 2)
        if k in gone:
            cv.flat(EL((x0 + 5) * d, y - 4, .9, .9), INK)
            continue
        x2 = x0 + run * .55 if k in broken else x1 + 1.2
        cv.part(P(*q((x0 - 1, y - 3), (x0 + 8, y - 3), (x0 + 1, y - 10.5))), '#6d4f36', 1.2, ow=1.1)      # bracket
        e = [(x0 - 3, y - 3.8), (x2, y - 3.8), (x2 + (2 if k in broken else 0), y - 2), (x2 - (1.6 if k in broken else 0), y), (x0 - 3, y)]
        cv.part(P(*q(*e)), '#c09a6c', 1.8, tex=.9, ow=1.4, bias=.05)


def keg(cv):
    """A powder keg: staves, iron hoops, a skull and a stub of fuse."""
    cv.part(SM((-11, 1), (-14.4, 9), (-15.4, 17), (-14.4, 25), (-11, 33), (0, 34.4), (11, 33), (14.4, 25), (15.4, 17), (14.4, 9), (11, 1), (0, -.6)), '#9a5a34', 6, tex=1.1)
    for x in (-8, -3, 3, 8):
        cv.flat(LN(.9, (x * .8, 1.6), (x * 1.16, 17), (x * .8, 32.6)), INK, .75, clip=True)
    for y, w in ((5.4, 13.2), (28.6, 13.2)):
        cv.part(LN(3.2, (-w, y), (0, y - 1.3), (w, y)), C['steel'], 1.2, ow=.9, rust=C['rust'])
    cv.part(EL(0, 17, 8.4, 8.8), C['red'], 1.6, ow=1, tex=.8)
    skull(cv, 0, 15.6, .5)
    cv.flat(LN(1.7, (1, 33), (3, 38), (7, 40.4)), INK)
    cv.flat(LN(.8, (1, 33.4), (3, 38), (7, 40.2)), '#d9c08a')


def grass(cv, i):
    """A tuft of dry trench grass, 30 px wide, foot at the origin."""
    r = random.Random(80 + i)
    for k in range(9 + i % 3 * 3):
        x = r.uniform(-13, 13)
        h = r.uniform(5, 13) * (1 - abs(x) / 22)
        b = r.uniform(-5, 5)
        cv.flat(LN(r.uniform(.9, 1.5), (x, -2), (x + b * .3, h * .55), (x + b, h)), INK if k % 3 else '#4a3d31')


def foam_ink(cv):
    """What shows round a bubble of building foam: drawn under all of them, so the lumps melt together."""
    r = random.Random(1)
    cv.flat(SM(*[((57 + r.uniform(-1.4, 1.4)) * math.cos(a * .5236), (57 + r.uniform(-1.4, 1.4)) * math.sin(a * .5236)) for a in range(12)]), INK)


def foam(cv, i):
    """A bubble of building foam without an outline, radius 50."""
    r = random.Random(90 + i)
    p = [((49 + r.uniform(-3, 2.4)) * math.cos(a * .3927), (49 + r.uniform(-3, 2.4)) * math.sin(a * .3927)) for a in range(16)]
    cv.part(SM(*p), '#f0d68f', 17, tex=.75, ink=False, bias=.06, bump=.95)
    for k in range(4):      # smaller lumps on its face
        a, R, q = r.uniform(.6, 3.6), r.uniform(6, 28), r.uniform(8, 13)
        x, y = R * math.cos(a), R * math.sin(a)
        t0 = r.uniform(-1.6, -.4)
        cv.flat(LN(2.6, *[(x + q * math.cos(t0 - t * .2), y + q * math.sin(t0 - t * .2)) for t in range(8)]), '#7d5a26', .85, clip=True)
    for k in range(5):
        a, R = r.uniform(0, 6.28), r.uniform(8, 40)
        cv.flat(EL(R * math.cos(a), R * math.sin(a), 1.6, 1.6), INK, .9, clip=True)
    cv.flat(LN(4, *[(37 * math.cos(t), 37 * math.sin(t)) for t in np.linspace(1.9, 2.75, 7)]), '#fff6d4', .9, clip=True)


def bubble(cv):
    """Soda foam: a white bubble, radius 50."""
    cv.part(EL(0, 0, 44, 44), '#f4fbf6', 12, tex=.2, ow=9, bias=.14, bump=.7)
    cv.flat(LN(6, *[(28 * math.cos(t), 28 * math.sin(t)) for t in np.linspace(1.8, 2.9, 7)]), '#ffffff')


def acidpool(cv):
    """A steaming puddle, 34 px wide."""
    cv.part(SM((-17, 0), (-12, 3.6), (-4, 2.4), (3, 4.6), (11, 3), (17, 0), (9, -2.6), (-8, -2.8)), '#9fd83c', 2, tex=.2, ow=1.5, bias=.15)
    for x, y, q in ((-8, 2.8, 2.2), (4, 4.4, 2.8), (11, 2, 1.6)):
        cv.part(EL(x, y, q, q), '#d6f58a', .8, tex=.1, ow=1, bias=.2)


PIECES = dict(keg=keg, acidpool=acidpool)


ALL = dict(bags1=lambda c: sandbags(c, 3, 2), bags2=lambda c: sandbags(c, 4, 3), wire=wire, coil=coil, hedgehog=hedgehog,
           tree1=lambda c: deadtree(c, 2), tree2=lambda c: deadtree(c, 7), tree3=lambda c: deadtree(c, 12), crate=crate, ammo=ammo, barrel=barrel,
           barrel_red=lambda c: barrel(c, True), sign=sign, bomb=bomb, table=table, stool=stool, bunk=bunk, stove=stove, shelf=shelf,
           radioset=radio, lamp=lamp, poster0=lambda c: poster(c, 0), poster1=lambda c: poster(c, 1), pole=pole)
