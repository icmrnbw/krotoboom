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


# ---------------- things of the campaign's places: world pixels, origin = middle of the block they cover ----------------

def wheel(cv):
    """An iron cart wheel, radius 50."""
    ring = lambda a, b, n=40: ('p', np.array([(a * math.cos(t), a * math.sin(t)) for t in np.linspace(0, 2 * math.pi, n)] + [(b * math.cos(t), b * math.sin(t)) for t in np.linspace(2 * math.pi, 0, n)]))
    for i in range(6):
        t = i * math.pi / 3 + .3
        cv.part(LN(9, (0, 0), (40 * math.cos(t), 40 * math.sin(t))), C['steel'], 4, tex=1, rust=C['rust'], ow=4)
    cv.part(ring(50, 36), C['steel'], 6, tex=1, rust=C['rust'], ow=4)
    cv.part(EL(0, 0, 13, 13), C['steel'], 5, rust=C['rust'], ow=4)
    cv.flat(EL(0, 0, 4.5, 4.5), INK)


def boulder(cv):
    """A rock that has rolled a good deal, radius 50."""
    r = random.Random(12)
    p = [((50 + r.uniform(-3, 2)) * math.cos(a * .3927), (50 + r.uniform(-3, 2)) * math.sin(a * .3927)) for a in range(16)]
    cv.part(P(*p), '#a89d88', 17, tex=1.5, ow=3)
    for q in (((-40, 14), (-24, 17), (-13, 6), (3, 10), (12, -3), (30, -2), (46, -12)), ((-13, 6), (-17, -9), (-8, -20), (-12, -38)), ((3, 10), (8, 24), (3, 34), (9, 46)), ((-24, 17), (-29, 30))):
        cv.flat(LN(2.2, *q), INK, .92, clip=True)
        cv.flat(LN(1.1, *[(x + 1.6, y - 2) for x, y in q]), '#d8cfba', .7, clip=True)
    for i in range(16):
        x, y = r.uniform(-34, 34), r.uniform(-34, 34)
        cv.flat(LN(1.6, (x, y), (x + r.uniform(-5, 5), y + r.uniform(-6, 6))), INK, .7, clip=True)
    for x, y, q in ((-20, 24, 9), (22, -6, 6), (-4, -36, 7)):     # moss
        cv.part(SM(*[(x + q * r.uniform(.7, 1.3) * math.cos(a * .9), y + q * .6 * r.uniform(.7, 1.3) * math.sin(a * .9)) for a in range(7)]), '#6f7a4a', 2, tex=1.2, ow=1)


def cabin(cv, col):
    """A gondola of the big wheel, 44 wide and 34 high, hung by its roof."""
    cv.part(P((-20, -17), (20, -17), (22, 0), (-22, 0)), col, 5, tex=.9, ow=2)
    for x in (-12, 0, 12):
        cv.flat(LN(1.4, (x * .95, -16), (x, -1)), INK, .8, clip=True)
    cv.part(LN(3.4, (-22.5, 1), (22.5, 1)), C['bone'], 1.4, ow=1.3)
    for x in (-19, 19):
        cv.part(LN(2.6, (x, 1), (x * .92, 13)), C['steel'], 1, ow=1.2)
    n = 6
    for i in range(n):
        a, b = -25 + 50 * i / n, -25 + 50 * (i + 1) / n
        cv.part(P((a, 11), (b, 11), (b * .18, 21), (a * .18, 21)), col if i % 2 else C['cloth'], 1.4, tex=.6, ow=1.3)
    for i in range(n):
        a, b = -25 + 50 * i / n, -25 + 50 * (i + 1) / n
        cv.part(SM((a, 11.6), (a + 1, 8), ((a + b) / 2, 6.6), (b - 1, 8), (b, 11.6)), col if i % 2 else C['cloth'], 1, tex=.4, ow=1.1)
    cv.part(EL(0, 21, 3, 3), C['steel'], 1, ow=1.2)


def sail(cv, k):
    """A patched canvas sail, 150 wide and 70 high."""
    r = random.Random(20 + k)
    w = 75
    L = [(-w + 5 * math.sin(math.pi * t / 6) + (r.uniform(0, 4) if 0 < t < 6 else 0), 35 - 70 * t / 6) for t in range(7)]
    R = [(-x, y) for x, y in L]
    B = [(-w + 2 * w * t / 9, -35 + 9 * math.sin(math.pi * t / 9) + r.uniform(-1, 3)) for t in range(1, 9)]
    cv.part(('p', np.array(L + B + R[::-1])), '#d9c9a2', 16, tex=1.0, ow=2.2, bump=1.2)
    for x in (-46, -16, 15, 45):
        cv.flat(LN(1.1, (x, 34), (x * 1.02 + 1.5, 0), (x * .97, -32)), INK, .55, clip=True)
    if k == 0:
        with cv.push(move(0, 3) @ scale(1.55)):
            skull(cv, 0, 0, 1, '#2a2020')
        for s in (1, -1):
            cv.flat(LN(5, (-24 * s, -21), (24 * s, -7)), '#2a2020', .92, clip=True)
    else:
        cv.part(P((18, 4), (42, 6), (40, 25), (16, 22)), '#b39a6c', 2, tex=1.2, ow=1.2)
        for q in range(5):
            cv.flat(LN(1.2, (18 + q * 5, 2.4), (18.6 + q * 5, 6.6)), INK, clip=True)
        for x, y in ((-44, 8), (-20, -14)):
            cv.flat(SM((x, y), (x + 6, y + 5), (x + 12, y - 2), (x + 5, y - 7)), INK, .95)
    cv.part(LN(4.4, (-w - 1, 34), (w + 1, 34)), C['cloth'], 1.6, ow=1.6)


def chute(cv):
    """A parachute, 104 wide; the load hangs at the origin."""
    n = 6
    x = lambda i: -52 + 104 * i / n
    for i in range(n + 1):
        cv.flat(LN(1.5, (x(i) * .98, 62), (0, 12)), INK)
    for i in range(n):
        a, b = x(i), x(i + 1)
        m = (a + b) / 2
        arc = [(q, 62 + 43 * math.sqrt(max(0, 1 - (q / 52) ** 2))) for q in np.linspace(a, b, 6)]
        lip = [(b, 62), (m, 67.5), (a, 62)]
        cv.part(('p', np.array(arc + lip)), C['red'] if i % 2 == 0 else C['cloth'], 9, tex=.8, ow=1.9)
    cv.part(EL(0, 105, 5, 2.6), C['bone'], 1, ow=1.4)


def ironbox(cv):
    """The crate the cyborg comes in, 46 x 36: bolted shut, and something in it is looking out."""
    import iron
    W, H = 23, 18
    r = random.Random(12)
    cv.part(P((-W, -H), (W, -H), (W, H), (-W, H)), '#9a958c', 5, tex=1.1, ow=1.8, rust=C['rust'], bias=.12)
    for x, y, L in ((-14.6, 3, 6), (15, 1, 5)):
        cv.flat(LN(1.6, (x, y), (x + .3, y - L)), '#7a3d1c', .55, clip=True)
    # keep away: a striped band
    cv.part(P((-W + 1.2, -16.6), (W - 1.2, -16.6), (W - 1.2, -9), (-W + 1.2, -9)), '#e6b23a', 1.6, tex=.8, ow=1.2, bias=.1)
    for i in range(-1, 7):
        x = -W + 2 + i * 7.4
        cv.flat(P((x, -16.2), (x + 3.7, -16.2), (x + 8.2, -9.4), (x + 4.5, -9.4)), INK, .95, clip=True)
    # a slot sawn in the wall, and what is behind it
    slot = SM((-12.6, -3.6), (-13.6, 4), (-11.4, 10.6), (0, 12), (11.4, 10.6), (13.6, 4), (12.6, -3.6), (0, -5))
    cv.part(slot, '#1a1012', 1, ow=2.6, tex=0, ink=True)
    cv.flat(EL(0, 3.6, 10.6, 7), '#3a0f0c')
    I = iron.Iron(0)
    with cv.push(move(0, 3.6) @ scale(.72)):
        I.lamp(cv, 'wide')
        with cv.push(move(2.2, .4)):
            I.spot(cv)
    # his claw holds the edge of the slot
    for i, x in enumerate((-11.6, -8, -4.4)):
        cv.part(P((x - 1.7, -5.4), (x + 1.7, -5.8), (x + 1.2, -.2 + i % 2), (x, 2.4 + i % 2), (x - 1.3, -.2 + i % 2)), '#d8d3c6', 1.2, ow=1.1, tex=.3, bias=.12)
    # straps, corners, rivets
    for x in (-18.6, 18.6):
        cv.part(P((x - 2.4, -H - .6), (x + 2.4, -H - .6), (x + 2.4, H + .6), (x - 2.4, H + .6)), '#6a6563', 1.4, ow=1.1, tex=.7, rust=C['rust'])
        for y in (-13.4, -3, 6, 14.4):
            cv.flat(EL(x, y, 1.5, 1.5), INK); cv.flat(EL(x, y, .95, .95), '#d8d3c6')
    cv.part(P((-W - .8, 14), (W + .8, 14), (W + .8, H + .8), (-W - .8, H + .8)), '#837d78', 1.6, ow=1.3, tex=.8, rust=C['rust'], bias=.06)
    for i in range(5):
        x = -16 + i * 8 + r.uniform(-.4, .4)
        cv.flat(EL(x, 16.4, 1.3, 1.3), INK); cv.flat(EL(x, 16.4, .8, .8), '#d8d3c6')


def box(cv, k):
    """A crate, 36 x 36."""
    cv.part(P((-18, -18), (18, -18), (18, 18), (-18, 18)), C['wood'], 5, tex=1.1, ow=1.4)
    for x in (-6.5, 0, 6.5):
        cv.flat(LN(1.1, (x, -17), (x + .3, 17)), INK, .75)
    if k == 0:
        cv.part(LN(6, (-13, -13), (13, 13)), '#bb9468', 1.8, tex=.8, ow=1.2)
    else:
        skull(cv, 0, 1, .62, '#2a2020')
    for a in (P((-18, -18), (18, -18), (18, -11.5), (-18, -11.5)), P((-18, 11.5), (18, 11.5), (18, 18), (-18, 18))):
        cv.part(a, '#b98f63', 2.2, tex=.9, ow=1.2)
    for x in (-14, 14):
        for y in (-14.6, 14.6):
            cv.flat(EL(x, y, 1.3, 1.3), INK)


def bale(cv):
    """A bale of straw, 52 x 36."""
    r = random.Random(31)
    cv.part(SM((-26, -17), (-26, 0), (-25, 17), (0, 18), (25, 17), (26, 0), (26, -17), (0, -18)), '#c9a55f', 7, tex=1.4, ow=1.6)
    for i in range(70):
        x, y, a, L = r.uniform(-24, 22), r.uniform(-16, 16), r.uniform(-.25, .25), r.uniform(5, 12)
        cv.flat(LN(.9, (x, y), (x + L, y + L * a)), INK if i % 3 else '#f0d68f', .8, clip=True)
    for i in range(12):
        s = r.choice((-1, 1))
        y = r.uniform(-15, 15)
        cv.flat(LN(1, (s * 24, y), (s * r.uniform(28, 32), y + r.uniform(-3, 4))), '#a4823f')
    for x in (-11, 11):
        cv.part(LN(2.6, (x, -18), (x + .6, 0), (x, 18)), '#7a3b2a', 1, ow=1.1)


def lava(cv, k):
    """A glowing rock flung out by a volcano (k = 0) or fallen from the sky (1), radius 50."""
    r = random.Random(50 + k)
    p = [((49 + r.uniform(-9, 3)) * math.cos(a * .4833), (49 + r.uniform(-9, 3)) * math.sin(a * .4833)) for a in range(13)]
    if k == 0:
        cv.part(P(*p), '#ff7a1f', 14, tex=.5, ow=5, bias=.2)
        q = [(x * .78 + r.uniform(-5, 5), y * .78 + r.uniform(-5, 5)) for x, y in p]
        cv.part(P(*q), '#3a2420', 10, tex=1.4, ow=1)
        for a in range(5):
            t = a * 1.26 + r.uniform(-.3, .3)
            m = (18 * math.cos(t + .3), 18 * math.sin(t + .3))
            cv.flat(LN(7, (0, 0), m, (44 * math.cos(t), 44 * math.sin(t))), '#ff8a2a', clip=True)
            cv.flat(LN(3, (0, 0), m, (42 * math.cos(t), 42 * math.sin(t))), '#ffe08a', clip=True)
        cv.flat(EL(0, 0, 7, 6), '#ffe9a8')
    else:
        cv.part(P(*p), '#8d867a', 13, tex=1.5, ow=5)
        for x, y, q in ((-16, 14, 10), (17, 4, 7), (-2, -22, 8), (22, 26, 5)):
            cv.part(EL(x, y, q, q * .9), '#4b4540', 3, ow=2, bump=-1)
        cv.flat(LN(6, *[(45 * math.cos(t), 45 * math.sin(t)) for t in np.linspace(-2.5, -.6, 9)]), '#ff9a3a', .95, clip=True)
        cv.flat(LN(2.4, *[(44 * math.cos(t), 44 * math.sin(t)) for t in np.linspace(-2.2, -.9, 7)]), '#ffe9a8', clip=True)


def earth(cv):
    """Home, seen from the moon: seas, lands, a few cities on fire. Radius 50."""
    r = random.Random(77)
    cv.part(EL(0, 0, 49, 49), '#5f97ad', 20, tex=.5, ow=2, bump=1.25)
    for c in (((-34, 26), (-18, 34), (-4, 26), (-10, 12), (-22, 2), (-32, 8)), ((-16, -4), (-4, -6), (2, -20), (-6, -38), (-14, -26), (-20, -14)), ((8, 36), (26, 32), (40, 16), (32, 4), (22, 10), (14, 20), (4, 24)), ((18, -8), (32, -10), (34, -24), (22, -30), (14, -20))):
        cv.part(SM(*c), '#8d9a5e', 4, tex=1.2, ow=1.1, clip=True)
    for a in ((-44, 12, -10, 20), (-8, -10, 26, -4), (-34, -24, -4, -30), (6, 28, 40, 24)):
        cv.flat(LN(3.4, (a[0], a[1]), ((a[0] + a[2]) / 2, a[1] + 4), (a[2], a[3])), '#efe6cf', .9, clip=True)
    for x, y in ((-20, 20), (22, 24), (-8, -22), (26, -18), (30, 12)):
        cv.flat(EL(x, y, 3.4, 3.4), '#ff7a2a', .9)
        cv.flat(EL(x, y, 1.6, 1.6), '#ffe9a8')


# ---------------- the building site above the clouds ----------------

CRANE = '#e0a02c'


def girder(cv, x0, y0, x1, y1, w=4.6):
    """One bar of a crane's lattice."""
    cv.part(LN(w, (x0, y0), (x1, y1)), CRANE, 1.5, tex=.9, ow=1.5, rust=C['rust'])


def mast(cv):
    """A section of a crane's mast, 56 x 157."""
    w, h = 25.4, 78.4
    for a, b in ((-h + 5, -26), (-26, 26), (26, h - 5)):        # crosses
        girder(cv, -w + 3, a, w - 3, b, 3.6)
        girder(cv, -w + 3, b, w - 3, a, 3.6)
    for y in (-26, 26):
        girder(cv, -w, y, w, y, 4)
    for x in (-w, w):
        girder(cv, x, -h, x, h, 5.6)
    for y in (-h + 3, h - 3):
        cv.part(P((-28, y - 3.4), (28, y - 3.4), (28, y + 3.4), (-28, y + 3.4)), CRANE, 2, tex=.8, ow=1.5, rust=C['rust'])
        for x in (-20, -7, 7, 20):
            cv.flat(EL(x, y, 1.2, 1.2), INK)


def arm(cv):
    """A section of a crane's arm, 166 x 36: a thick chord below, a thin one above, a zigzag between them."""
    w, h, n = 83, 18, 5
    for i in range(n):
        a = -w + 2 + (2 * w - 4) * i / n
        b = a + (2 * w - 4) / n
        m = (a + b) / 2
        girder(cv, a, -h + 5, m, h - 4, 3.2)
        girder(cv, m, h - 4, b, -h + 5, 3.2)
    girder(cv, -w, h - 3.4, w, h - 3.4, 4.6)
    cv.part(P((-w, -h), (w, -h), (w, -h + 8), (-w, -h + 8)), CRANE, 2.4, tex=.9, ow=1.6, rust=C['rust'])
    for i in range(n + 1):
        cv.flat(EL(-w + 5 + (2 * w - 10) * i / n, -h + 4, 1.3, 1.3), INK)
    for x in (-w + 2.6, w - 2.6):
        girder(cv, x, -h + 2, x, h - 2, 4)


def slew(cv):
    """Where the arm turns on the mast: a housing with a ring under it, 72 x 42."""
    cv.part(P((-34, -21), (34, -21), (34, -12), (-34, -12)), C['steel'], 2.6, tex=1, ow=1.6, rust=C['rust'])
    for i in range(9):
        cv.flat(LN(1.6, (-30 + i * 7.5, -20), (-30 + i * 7.5, -13)), INK, .9)
    cv.part(P((-36, -12), (36, -12), (31, 21), (-31, 21)), CRANE, 5, tex=1, ow=1.8, rust=C['rust'])
    for x in (-26, 26):
        cv.flat(EL(x, 14, 1.5, 1.5), INK); cv.flat(EL(x * 1.06, -6, 1.5, 1.5), INK)
    cv.part(P((-17, -5), (17, -5), (15, 14), (-15, 14)), C['near'], 1.6, tex=.6, ow=1.2)
    skull(cv, 0, 3.4, .52)


def crane_cab(cv):
    """The driver's cabin, 58 x 60: a big window, a door, nobody inside."""
    cv.part(P((-27, -29), (20, -29), (28, -8), (28, 29), (-27, 29)), CRANE, 6, tex=1, ow=1.9, rust=C['rust'])
    cv.part(P((-1, -17), (16, -17), (22.5, -5), (22.5, 21), (-1, 21)), '#55656c', 3, tex=.5, ow=1.5, bump=.6)
    cv.flat(P((5, -15), (9, -15), (19, 18), (14, 18)), '#a9bcbe', .65)
    cv.flat(LN(1.8, (9, -17), (12, 21)), INK)
    cv.part(P((-22, -24), (-6, -24), (-6, 21), (-22, 21)), '#c98a24', 2.4, tex=1, ow=1.3)
    cv.part(P((-19, 0), (-9, 0), (-9, 17), (-19, 17)), '#46535c', 1.6, tex=.4, ow=1.1)
    cv.flat(LN(2, (-9.6, -7), (-9.6, -12)), INK)
    cv.part(P((-30, 27), (30, 27), (28, 32), (-28, 32)), C['steel'], 1.6, tex=.9, ow=1.4, rust=C['rust'])


def net(cv, k):
    """Netting on a scaffold, 114 x 124: green, dusty, torn, tied to the tubes at its corners."""
    r = random.Random(40 + k)
    w, h = 56, 61
    n = 7
    L = [(-w + 3.4 * math.sin(i * 1.7 + k), h - 2 * h * i / n) for i in range(n + 1)]
    R = [(w + 3.4 * math.sin(i * 1.9 + 2 * k), h - 2 * h * i / n) for i in range(n + 1)]
    B = [(-w + 2 * w * i / 8, -h + 7 * abs(math.sin(math.pi * i / 4)) + r.uniform(-1.5, 2)) for i in range(1, 8)]
    T = [(w - 2 * w * i / 8, h - 5 * abs(math.sin(math.pi * i / 4))) for i in range(1, 8)]
    cv.part(('p', np.array(L + B + R[::-1] + T)), '#6f8a4e' if k == 0 else '#c9702e', 9, tex=1.0, ow=1.9, bump=.62)
    for i in range(1, 12):              # the mesh
        x = -w + 2 * w * i / 12
        cv.flat(LN(.8, *[(x + 3.4 * math.sin(j * 1.8 + k), h - 2 * h * j / n) for j in range(n + 1)]), INK, .42, clip=True)
    for j in range(1, 13):
        y = h - 2 * h * j / 13
        cv.flat(LN(.8, *[(-w + 2 * w * i / 8, y + 2.6 * math.sin(i * 1.3 + j)) for i in range(9)]), INK, .42, clip=True)
    if k == 0:
        for x, y, q in ((-20, -14, 11), (27, 22, 8)):
            cv.flat(P(*[(x + q * r.uniform(.6, 1.35) * math.cos(a * .7), y + q * r.uniform(.6, 1.35) * math.sin(a * .7)) for a in range(9)]), INK, .93, clip=True)
    else:
        with cv.push(move(0, 0) @ rot(-7)):
            cv.part(P((-33, -13), (33, -13), (33, 14), (-33, 14)), C['bone'], 2, tex=.7, ow=1.6)
            for q in range(5):
                a = -33 + q * 15
                cv.flat(P((a, -13), (a + 7, -13), (a + 13, -8), (a + 6, -8)), INK, clip=True)
            skull(cv, -20, 3.4, .5, INK)
            cv.flat(LN(3.4, (-6, 7.5), (27, 7.5)), INK); cv.flat(LN(3.4, (-6, 1), (18, 1)), INK)
    for x in (-w + 2, w - 2):
        for y in (h - 3, -h + 5):
            cv.part(EL(x, y, 2.6, 2.6), C['cloth'], .8, ow=1.1)


def cable(cv, k):
    """A piece of steel rope, 8 x 66: whole, frayed (1), hanging by a few strands (2)."""
    r = random.Random(70 + k)
    h, w = 34, (6.6, 5.2, 3.0)[k]
    n = 12
    m = lambda t: 1 if k == 0 else 1 - (.35 if k == 1 else .5) * math.exp(-((t - .5) / .16) ** 2)
    pts = [(-w / 2 * m(i / n), -h + 2 * h * i / n) for i in range(n + 1)] + [(w / 2 * m(i / n), -h + 2 * h * i / n) for i in range(n, -1, -1)]
    if k:                               # broken strands curl away
        for i in range(5 if k == 1 else 9):
            y, s = r.uniform(-15, 15), r.choice((-1, 1))
            q = r.uniform(5, 10)
            z = 1 if r.random() < .5 else -1
            c = [(s * (w * .3 + q * t), y + z * q * (1.7 * t - 1.5 * t ** 3)) for t in np.linspace(0, 1.1, 8)]
            cv.flat(LN(2.4, *c), INK); cv.flat(LN(1.1, *c), '#c9c2b4')
    cv.part(('p', np.array(pts)), '#aaa396', 2.4, tex=.7, ow=1.5, bump=1.2, rust=C['rust'] if k else None)
    for i in range(17):
        y = -h + 2 * h * i / 16
        cv.flat(LN(1.1, (-w * .5, y - 1.6), (w * .5, y + 2.2)), INK, .85, clip=True)


def chain(cv):
    """Two links of a chain, 24 px of it: one seen from the front, one from the side."""
    cv.part(LN(3.6, (0, -13), (0, .5)), '#8d8577', 1.4, tex=.6, ow=1.4, rust=C['rust'])
    ring = [(4.1 * math.cos(t), 6 + 7.6 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 22)]
    cv.flat(LN(6.2, *ring), INK); cv.flat(LN(3.2, *ring), '#a49b8b')
    cv.flat(LN(1.1, *[(3.4 * math.cos(t), 6.4 + 6.9 * math.sin(t)) for t in np.linspace(1.75, 3.6, 9)]), '#e4dccb')


def wisp(cv, k):
    """A small cloud that drifts past, about 230 x 70."""
    r = random.Random(90 + k)
    n = 7
    b = [EL(-88 + 176 * i / (n - 1), 4 + 6 * r.random(), 24 + 8 * r.random(), (13, 21, 27, 31, 26, 20, 13)[(i + k) % 7 if k else i] * r.uniform(.85, 1.1)) for i in range(n)]
    cv.part(b + [EL(0, -6, 112, 12)], '#f3e8d8', 11, tex=.5, ow=2.4, bias=.03, bump=1.1)
    for i in range(1, n - 1):
        if r.random() < .75:
            x, y, u, v = -88 + 176 * i / (n - 1), 7, 20, 17
            t0 = r.uniform(-.1, .5)
            cv.flat(LN(1.8, *[(x + u * math.cos(t0 + .14 * j), y + v * math.sin(t0 + .14 * j)) for j in range(7)]), INK, .85, clip=True)


def bucket(cv):
    """A bucket of mortar with a trowel in it."""
    cv.part(LN(3, (4, 20), (13, 36)), '#a8835c', 1, ow=1.2)
    cv.part(P((-11, 0), (11, 0), (14, 24), (-14, 24)), C['steel'], 5, tex=1, ow=1.6, rust=C['rust'])
    cv.part(EL(0, 24, 14, 4), '#bdb4a2', 1.4, tex=1, ow=1.4)
    cv.part(SM((-13, 24), (-9, 14), (-6, 22), (-3, 17), (0, 24)), '#bdb4a2', 1.2, tex=.9, ow=1)
    cv.flat(LN(1.6, *[(-14 * math.cos(t), 24 + 15 * math.sin(t)) for t in np.linspace(.35, 2.2, 9)]), INK)


def tools(cv):
    """A box of tools: a hammer and a spanner look out."""
    cv.part(LN(3, (-9, 12), (-15, 33)), '#a8835c', 1, ow=1.2)
    cv.part(P((-23, 30), (-8, 34), (-9, 40), (-24, 36)), C['steel'], 1.6, ow=1.4, rust=C['rust'])
    cv.part(LN(4, (8, 12), (15, 32)), C['steel'], 1.2, ow=1.2)
    cv.part(SM((11, 32), (10, 40), (14, 37), (17, 37), (21, 40), (20, 31)), C['steel'], 1.4, ow=1.3)
    cv.part(P((-26, 0), (26, 0), (26, 19), (-26, 19)), C['red'], 4, tex=1, ow=1.7, rust=C['rust'])
    cv.part(P((-28, 16), (28, 16), (28, 21), (-28, 21)), C['red'], 1.6, tex=.8, ow=1.4)
    cv.part(P((-5, 9), (5, 9), (5, 17), (-5, 17)), C['steel'], 1.2, ow=1.1)


def cone(cv):
    """A road cone."""
    cv.part(P((-13, 0), (13, 0), (12, 4), (-12, 4)), '#d9662a', 1.6, tex=.8, ow=1.5)
    cv.part(P((-9.5, 4), (9.5, 4), (2.4, 34), (-2.4, 34)), '#d9662a', 4, tex=.8, ow=1.6)
    for a, b in ((11, 17), (22, 27)):
        q = lambda y: 9.5 - 7.1 * (y - 4) / 30
        cv.part(P((-q(a), a), (q(a), a), (q(b), b), (-q(b), b)), C['bone'], 1.4, tex=.5, ow=.8)


def helmet(cv):
    """A helmet somebody forgot."""
    cv.part(SM((-13, 3), (-12, 11), (-6, 17), (2, 18), (9, 13), (12, 4)), '#e8b13a', 4, tex=.7, ow=1.6)
    cv.part(SM((-15, 1), (-13, 4), (4, 4.6), (18, 2.4), (17, .4), (0, 1)), '#e8b13a', 1.4, tex=.6, ow=1.4)
    cv.flat(LN(1.5, (-3, 5), (-2, 17)), INK, .8, clip=True)


def crack(cv, k):
    """Cracks over a picture that has been hit, radius 50: a few, then many."""
    r = random.Random(61 + k)
    for i in range(3 if k == 0 else 6):
        a = i * 6.2832 / (3 if k == 0 else 6) + r.uniform(-.4, .4)
        x, y = r.uniform(-8, 8), r.uniform(-8, 8)
        p = [(x, y)]
        for j in range(4 if k == 0 else 5):
            a += r.uniform(-.75, .75)
            x += 10.5 * math.cos(a); y += 10.5 * math.sin(a)
            p.append((x, y))
            if j == 2:
                b = a + r.choice((-1, 1)) * r.uniform(.7, 1.1)
                cv.flat(LN(1.7, (x, y), (x + 9 * math.cos(b), y + 9 * math.sin(b)), (x + 15 * math.cos(b + .4), y + 15 * math.sin(b + .4))), INK)
        for j in range(len(p) - 1):
            cv.flat(LN(3.6 - .55 * j + .5 * k, p[j], p[j + 1]), INK)


PLACES = dict(crack0=(lambda c: crack(c, 0), 56), crack1=(lambda c: crack(c, 1), 60), wheel=(wheel, 54), boulder=(boulder, 54), cabin0=(lambda c: cabin(c, C['red']), 28), cabin1=(lambda c: cabin(c, '#e0a83c'), 28), sail0=(lambda c: sail(c, 0), 82), sail1=(lambda c: sail(c, 1), 82),
              box0=(lambda c: box(c, 0), 22), box1=(lambda c: box(c, 1), 22), bale=(bale, 34), lava=(lambda c: lava(c, 0), 58), meteor=(lambda c: lava(c, 1), 58), earth=(earth, 54), chute=(chute, 112), ironbox=(ironbox, 28),
              mast=(mast, 84), arm=(arm, 88), slew=(slew, 42), crane_cab=(crane_cab, 38), net0=(lambda c: net(c, 0), 68), net1=(lambda c: net(c, 1), 68), cable0=(lambda c: cable(c, 0), 38), cable1=(lambda c: cable(c, 1), 38), cable2=(lambda c: cable(c, 2), 38), chain=(chain, 16),
              wisp0=(lambda c: wisp(c, 0), 124), wisp1=(lambda c: wisp(c, 1), 124))


ALL = dict(bags1=lambda c: sandbags(c, 3, 2), bags2=lambda c: sandbags(c, 4, 3), wire=wire, coil=coil, hedgehog=hedgehog,
           tree1=lambda c: deadtree(c, 2), tree2=lambda c: deadtree(c, 7), tree3=lambda c: deadtree(c, 12), crate=crate, ammo=ammo, barrel=barrel,
           barrel_red=lambda c: barrel(c, True), sign=sign, bomb=bomb, table=table, stool=stool, bunk=bunk, stove=stove, shelf=shelf,
           radioset=radio, lamp=lamp, poster0=lambda c: poster(c, 0), poster1=lambda c: poster(c, 1), pole=pole, bucket=bucket, tools=tools, cone=cone, helmet=helmet)
