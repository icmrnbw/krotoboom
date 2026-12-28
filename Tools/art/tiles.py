"""Tileable material sheets the game cuts blocks and ground from. World units.

RGB is the plain colour, A tells the game's shader how the spot leans: 128 = neutral, lower = darker
(0 = always ink), higher = lighter. Edge light, halftone dots and the ink outline are added in the game,
so they follow every crater and crack.
"""
import random
from PIL import Image
from eng import *

PPU = 2


class Tile(Cv):
    """A canvas that wraps on both axes. Units are world units."""
    def __init__(s, W, Hh, seed, cell=30, fine=3.8):
        s.W, s.H, s.S = W, Hh, PPU * 2
        s.w, s.h = W * s.S, Hh * s.S
        s.im = np.zeros((s.h, s.w, 3), np.float32)
        s.al = np.ones((s.h, s.w), np.float32)
        s.M = np.eye(3)
        s.stack = []
        s.ow = 1.5
        s.ink = H(INK)
        s.n = fbm(s.h, s.w, cell * s.S, seed, 6, wrap=True)
        s.f = fbm(s.h, s.w, fine * s.S, seed + 1, 3, wrap=True)
        yy, xx = np.mgrid[0:s.h, 0:s.w].astype(np.float32)
        a = dot_period(W) * s.S
        u, v = (xx + yy) * .70711 / a, (xx - yy) * .70711 / a
        s.dot = np.hypot(u - np.floor(u) - .5, v - np.floor(v) - .5) / .7071
        s.lean = np.full((s.h, s.w), .5, np.float32)

    def base(s, col, col2=None, k=1.0):
        t = np.clip((s.n - .5) * 5 + .25, 0, 1)[..., None] * .85 * k if col2 else 0
        s.im[:] = H(col) * (1 - t) + (H(col2) if col2 else 0) * t

    def wrapped(s, fn, x, y, r):
        """Calls fn at every copy of (x, y) that touches the tile."""
        for dx in (-s.W, 0, s.W):
            for dy in (-s.H, 0, s.H):
                if -r < x + dx < s.W + r and -r < y + dy < s.H + r:
                    with s.push(move(x + dx, y + dy)):
                        fn()

    def ink_line(s, w, *p):
        """A line that stays black whatever the light does."""
        r = s.mask(LN(w, *p), 2)
        if r is None:
            return
        x0, y0, x1, y1, M = r
        sl = (slice(y0, y1), slice(x0, x1))
        s.over(sl, M, s.ink)
        s.lean[sl] *= 1 - M

    def shift(s, shapes, d):
        r = s.mask(shapes, 2)
        if r is None:
            return
        x0, y0, x1, y1, M = r
        sl = (slice(y0, y1), slice(x0, x1))
        s.lean[sl] = np.clip(s.lean[sl] + M * d, 0, 1)

    def sheet(s, noise=.35, fine=.30):
        lean = s.lean + np.where(s.lean > 0.02, ((s.n - .5) * noise + (s.f - .5) * fine) * .5, 0)
        size = (s.W * PPU, s.H * PPU)
        im = cv2.resize(s.im, size, interpolation=cv2.INTER_AREA)
        le = cv2.resize(np.clip(lean, 0, 1), size, interpolation=cv2.INTER_AREA)
        return (np.clip(np.dstack([im, le]), 0, 1) * 255 + .5).astype(np.uint8)


def dot_period(W):
    """Halftone pitch (about 2.8 units) that divides the tile width evenly along the 45 degree grid."""
    return W / (math.sqrt(2) * round(W / (math.sqrt(2) * 2.8)))


def ground():
    """Trench mud: speckled earth full of stones, bones, shell cases and the odd helmet."""
    t = Tile(1024, 512, 3, cell=34)
    t.base('#6b5a49', '#5d4c3d', .7)
    r = random.Random(5)
    spots = []
    def free(x, y, q):
        for a, b, c in spots:
            dx = min(abs(a - x), t.W - abs(a - x))
            dy = min(abs(b - y), t.H - abs(b - y))
            if dx * dx + dy * dy < (q + c) ** 2:
                return False
        spots.append((x, y, q))
        return True
    def bone():
        d = np.array([12., 0])
        t.part([LN(3.6, -d, d)] + [EL(*(k * d + o), 3, 3) for k in (1, -1) for o in ((0, 2.2), (0, -2.2))], '#dccfa9', 1.7, ow=1)
    def shellcase():
        t.part(P((-9, -3.4), (6, -3.4), (6, 3.4), (-9, 3.4)), '#c79a4a', 2, ow=1.1, tex=.9)
        t.part(P((6, -4), (8.6, -4), (8.6, 4), (6, 4)), '#c79a4a', 1, ow=1.1)
    def skull():
        t.part(SM((-9, 0), (-8.4, 8), (0, 12), (8.4, 8), (9, 0), (5, -4), (4.4, -9), (-4.4, -9), (-5, -4)), '#dccfa9', 3, ow=1.2)
        for s in (1, -1):
            t.flat(EL(3.8 * s, 2, 2.6, 3), INK)
        t.flat(P((-1.4, -3), (1.4, -3), (0, 0)), INK)
        for q in (-2, 0, 2):
            t.flat(LN(.8, (q, -5.6), (q, -9)), INK)
    def pot():
        t.part(SM((-13, 0), (-11, 8), (-3, 13), (6, 12), (12, 5), (13, 0), (0, 1)), '#a9a58e', 5, rust='#6b4227', ow=1.2)
        t.part(SM((-19, -2), (-8, 2.4), (8, 2), (19, -3), (0, -1)), '#a9a58e', 1.6, rust='#6b4227', ow=1.2)
    for fn, q, n in ((bone, 17, 13), (shellcase, 12, 7), (skull, 16, 4), (pot, 22, 3)):
        while n:
            x, y = r.uniform(0, t.W), r.uniform(0, t.H)
            if free(x, y, q):
                a = r.uniform(0, 180) if fn is not skull else r.uniform(-35, 35)
                def draw(fn=fn, a=a):
                    with t.push(rot(a)):
                        fn()
                t.wrapped(draw, x, y, 24)
                n -= 1
    n = 330
    while n:
        x, y, q = r.uniform(0, t.W), r.uniform(0, t.H), 1.8 + 7 * r.random() ** 2.6
        n -= 1
        if not free(x, y, q * 1.6):
            continue
        a = r.uniform(-30, 30)
        c = r.choice(['#d8cbb0', '#d8cbb0', '#a39d92', '#a39d92', '#6b5a49', '#3a2f28'])
        p = [(q * 1.4 * r.uniform(.86, 1.1) * math.cos(i * .785), q * r.uniform(.84, 1.1) * math.sin(i * .785)) for i in range(8)]
        def stone(p=p, a=a, c=c, q=q):
            with t.push(rot(a)):
                t.part(SM(*p), c, q * .8, tex=.9, ow=1.2)
        t.wrapped(stone, x, y, 14)
    # dashes of the pen in the open earth
    for i in range(420):
        x, y = r.uniform(0, t.W), r.uniform(0, t.H)
        if free(x, y, 2.5):
            L = r.uniform(3, 9)
            t.wrapped(lambda: t.ink_line(.9, (0, 0), (L, L * .25)), x, y, 10)
    return t.sheet(.52, .46)


def facade():
    """The wall of a skyscraper: rows of windows, some lit, some knocked in, some boarded up. 1024 x 512, a storey is 64 high."""
    t = Tile(1024, 512, 13, cell=40)
    t.base('#a08d7c', '#84705f', .75)
    r = random.Random(17)
    CW, CH = 64, 64
    for j in range(8):          # ledges between the storeys
        y = j * CH
        t.shift(P((0, y + 1), (1024, y + 1), (1024, y + 5), (0, y + 5)), .17)
        t.shift(P((0, y - 5 + (512 if j == 0 else 0)), (1024, y - 5 + (512 if j == 0 else 0)), (1024, y - .5 + (512 if j == 0 else 0)), (0, y - .5 + (512 if j == 0 else 0))), -.26)
        t.ink_line(1.5, (0, y), (1024, y))
    for i in range(16):         # pillars
        x = i * CW
        t.shift(P((x - 4.5, 0), (x - 1, 0), (x - 1, 512), (x - 4.5, 512)), .12)
        t.shift(P((x + 1.5, 0), (x + 6, 0), (x + 6, 512), (x + 1.5, 512)), -.2)
        for a in (x, 1024) if i == 0 else (x,):
            t.ink_line(1.1, (a, 0), (a, 512))
    for j in range(8):
        for i in range(16):
            x, y = i * CW + 13, j * CH + 13
            w, h = 39, 38
            k = r.random()
            lit = k < .13
            t.part(P((x - 2.6, y - 2.6), (x + w + 2.6, y - 2.6), (x + w + 2.6, y + h + 2.6), (x - 2.6, y + h + 2.6)), '#c3b199', 1.6, ow=1.2, tex=.7)
            t.part(P((x, y), (x + w, y), (x + w, y + h), (x, y + h)), '#ffc85e' if lit else r.choice(('#46535c', '#3b464f', '#55626a')), 3, ow=1.1, tex=.45, bump=.5, bias=.22 if lit else 0)
            if not lit:
                a = r.uniform(3, 15)
                for q, z in ((0, 5.5), (9.5, 2.2)):
                    t.flat(P((x + a + q, y + 2), (x + a + q + z, y + 2), (x + a + q + z + 14, y + h - 2), (x + a + q + 14, y + h - 2)), '#8fa2a6', .5)
            for q in (1, 2):
                t.ink_line(1.7, (x + w * q / 3, y), (x + w * q / 3, y + h))
            t.ink_line(1.5, (x, y + h * .62), (x + w, y + h * .62))
            if lit and r.random() < .6:     # somebody is still in the office
                m = x + r.uniform(12, 27)
                t.flat(SM((m - 7, y + .5), (m - 6.4, y + 10), (m - 4, y + 13), (m - 4, y + 19), (m, y + 22), (m + 4, y + 19), (m + 4, y + 13), (m + 6.4, y + 10), (m + 7, y + .5)), INK)
            elif .13 <= k < .27:            # knocked in
                m, n = x + r.uniform(12, 26), y + r.uniform(12, 25)
                t.flat(P(*[(max(x + 1, min(x + w - 1, m + q * math.cos(a * .5236))), max(y + 1, min(y + h - 1, n + q * math.sin(a * .5236)))) for a, q in ((a, r.uniform(5, 9) if a % 2 else r.uniform(11, 17)) for a in range(12))]), INK)
            elif .27 <= k < .35:            # boarded up
                for a, b in (((x - 3, y + 6), (x + w + 3, y + 14)), ((x - 3, y + 30), (x + w + 3, y + 22))):
                    t.part(LN(7, a, b), '#a8835c', 1.8, ow=1.2, tex=1)
                    for c in (.06, .94):
                        t.flat(EL(a[0] + (b[0] - a[0]) * c, a[1] + (b[1] - a[1]) * c, 1.1, 1.1), INK)
            t.part(P((x - 5, y - 5.6), (x + w + 5, y - 5.6), (x + w + 5, y - 2.2), (x - 5, y - 2.2)), '#d8c6ac', 1.2, ow=1.1, tex=.6)
            if r.random() < .3:             # rain and soot run down from the sill
                for q in range(r.randint(1, 3)):
                    a = x + r.uniform(2, w - 2)
                    t.shift(P((a - 1.6, y - 6), (a + 1.6, y - 6), (a + .5, max(j * CH + 1, y - r.uniform(9, 13))), (a - .5, max(j * CH + 1, y - 12))), -.3)
    for i in range(70):         # chips and hairlines
        x, y = r.uniform(0, 1024), r.uniform(0, 512)
        p = [(0, 0)]
        for k in range(r.randint(2, 3)):
            p.append((p[-1][0] + r.uniform(-4, 4), p[-1][1] - r.uniform(2, 5)))
        t.wrapped(lambda: t.ink_line(.8, *p), x, y, 24)
    return t.sheet(.4, .36)


def masonry():
    """Rough stone blocks: the hill's rocks and the towers' foundations."""
    t = Tile(256, 256, 11)
    t.base('#a89d88', '#8b8070', .8)
    r = random.Random(3)
    rows = [0, 30, 64, 96, 124, 160, 192, 226, 256]
    for j in range(len(rows) - 1):
        y0, y1 = rows[j], rows[j + 1]
        xs = [r.uniform(0, 20)]
        while xs[-1] < 256 - 24:
            xs.append(xs[-1] + r.uniform(34, 62))
        xs[-1] = xs[0] + 256
        for a, b in zip(xs[:-1], xs[1:]):
            d = r.uniform(-.06, .08)
            q = lambda: r.uniform(-1.4, 1.4)
            p = [(a + 1 + q(), y0 + 1 + q()), ((a + b) / 2, y0 + 1 + q()), (b - 1 + q(), y0 + 1 + q()), (b - 1 + q(), (y0 + y1) / 2), (b - 1 + q(), y1 - 1 + q()), ((a + b) / 2, y1 - 1 + q()), (a + 1 + q(), y1 - 1 + q()), (a + 1 + q(), (y0 + y1) / 2)]
            for ox in (0, -256):
                with t.push(move(ox, 0)):
                    t.shift(P(*p), d)
                    t.ink_line(2.2, *p, p[0])
                    # shade under each stone, light on top
                    t.shift(P((a + 2, y0 + 2), (b - 2, y0 + 2), (b - 2, y0 + 7), (a + 2, y0 + 6)), -.17)
                    t.shift(P((a + 3, y1 - 5), (b - 6, y1 - 4), (b - 6, y1 - 2), (a + 3, y1 - 2)), .16)
    return t.sheet(.5, .4)


def brick():
    t = Tile(256, 256, 21)
    t.base('#b2503a', '#8d3b2b', .8)
    r = random.Random(4)
    ch = 256 / 26
    bw = 256 / 10
    for j in range(26):
        y = j * ch
        t.ink_line(1.3, (0, y), (256, y))
        off = bw / 2 if j % 2 else 0
        for i in range(-1, 11):
            x = off + i * bw
            t.ink_line(1.2, (x, y), (x + r.uniform(-.4, .4), y + ch))
            d = r.uniform(-.08, .12)
            for o in (0, 256 if x < 0 else 0):
                t.shift(P((x + o, y), (x + bw + o, y), (x + bw + o, y + ch), (x + o, y + ch)), d)
    return t.sheet(.3, .42)


def wood():
    """Boards along x."""
    t = Tile(256, 64, 31, cell=20)
    t.base('#a8835c', '#8c6a48', .8)
    r = random.Random(6)
    for j in range(6):
        y = j * 64 / 6
        t.ink_line(1.4, (0, y), (64, y + .4), (128, y - .4), (192, y + .3), (256, y))
        x = r.uniform(20, 236)
        t.ink_line(1.3, (x, y), (x, y + 64 / 6))
        for s in (-3, 3):
            t.wrapped(lambda: t.ink_line(1.6, (0, 0), (.1, .1)), x + s, y + 5.4, 3)
        for k in range(5):
            a, L, q = r.uniform(0, 256), r.uniform(16, 60), y + r.uniform(2, 9)
            for ox in (0, -256):
                t.ink_line(.7, (a + ox, q), (a + L * .5 + ox, q + r.uniform(-.8, .8)), (a + L + ox, q))
        t.shift(P((0, y), (256, y), (256, y + 2.6), (0, y + 2.6)), -.1)
    return t.sheet(.3, .4)


def concrete(reinforced):
    t = Tile(256, 256, 41 + reinforced, cell=36)
    t.base('#a39a8a' if reinforced else '#d8cbb0', '#756a5c' if reinforced else '#a3947a', .75)
    r = random.Random(7 + reinforced)
    for i in range(44):     # hairlines
        x, y = r.uniform(0, 256), r.uniform(0, 256)
        p = [(0, 0)]
        for k in range(r.randint(2, 4)):
            p.append((p[-1][0] + r.uniform(-5, 5), p[-1][1] - r.uniform(2, 7)))
        t.wrapped(lambda: t.ink_line(.8, *p), x, y, 30)
    for i in range(26 if reinforced else 12):   # rust weeping from the bars
        x, y, L = r.uniform(0, 256), r.uniform(0, 256), r.uniform(10, 26)
        def weep():
            t.flat(P((-1.4, 0), (1.4, 0), (.5, -L), (-.5, -L)), '#7d4a2c', .75)
            t.ink_line(2, (-1.6, .6), (1.6, .6))
        t.wrapped(weep, x, y, 30)
    if reinforced:          # board marks of the casting
        for j in range(8):
            t.shift(P((0, j * 32), (256, j * 32), (256, j * 32 + 1.4), (0, j * 32 + 1.4)), -.24)
    return t.sheet(.42, .38)


def steel():
    """Rolled plate; rivets are placed by the game along each beam."""
    t = Tile(256, 64, 51, cell=26)
    t.base('#a39d92', '#6b4227', 1)
    r = random.Random(8)
    for i in range(60):
        x, y, L = r.uniform(0, 256), r.uniform(0, 64), r.uniform(4, 16)
        t.wrapped(lambda: t.flat(LN(.7, (0, 0), (L, r.uniform(-1, 1))), '#d9d2c4' if i % 2 else INK, .7), x, y, 18)
    return t.sheet(.3, .3)


def straw():
    """Thatch, strands along x."""
    t = Tile(256, 128, 61, cell=22)
    t.base('#b39355', '#8a6d38', .8)
    r = random.Random(9)
    for i in range(900):
        x, y, L = r.uniform(0, 256), r.uniform(0, 128), r.uniform(12, 40)
        k = r.random()
        t.wrapped(lambda: (t.ink_line(.8, (0, 0), (L, r.uniform(-2, 2))) if k < .42 else t.flat(LN(.9, (0, 0), (L, r.uniform(-2, 2))), '#dcc182' if k < .8 else '#6d5326', .9)), x, y, 42)
    return t.sheet(.45, .3)


def glass():
    t = Tile(128, 128, 71)
    t.base('#8fb0b0', '#6f9193', .6)
    for i in range(4):
        x = i * 32
        t.flat(LN(5, (x - 40, -10), (x + 98, 138)), '#d9ebe4', .8)
        t.flat(LN(1.6, (x - 32, -10), (x + 106, 138)), '#d9ebe4', .8)
    t.lean[:] = .62
    return t.sheet(.1, .1)


def ice():
    """Lake ice: pale blue, full of fine cracks and trapped air."""
    t = Tile(256, 128, 81, cell=30)
    t.base('#a9cbd3', '#7fa9b8', .8)
    r = random.Random(14)
    for i in range(16):
        x, y = r.uniform(0, 256), r.uniform(0, 128)
        p = [(0, 0)]
        for k in range(r.randint(2, 4)):
            p.append((p[-1][0] + r.uniform(8, 24), p[-1][1] + r.uniform(-13, 13)))
        def crack(p=p):
            t.flat(LN(2.2, *[(a, b - 1.4) for a, b in p]), '#eef8f4', .85)
            t.ink_line(.9, *p)
        t.wrapped(crack, x, y, 100)
    for i in range(60):
        x, y, q = r.uniform(0, 256), r.uniform(0, 128), r.uniform(.8, 2.6)
        t.wrapped(lambda: t.flat(EL(0, 0, q, q), '#eef8f4', .8), x, y, 5)
    for i in range(9):
        x, y, L = r.uniform(0, 256), r.uniform(0, 128), r.uniform(18, 50)
        t.wrapped(lambda: t.flat(P((0, 0), (L, L * .6), (L + 7, L * .6), (8, 0)), '#dcefee', .5), x, y, 70)
    t.lean[:] = np.clip(t.lean + .05, 0, 1)
    return t.sheet(.22, .2)


def marks(path):
    """Wear that every block shares, 256 x 256 units, tileable, four grey maps:
    R cracks (a pixel turns black once damage > 1 - R), G slow noise for wobbly outlines, B quick noise for soot, acid and foam, A chips."""
    N = 512
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / PPU
    # cracks: borders of irregular cells, big cells first; bent by noise
    wx = (fbm(N, N, 40, 5, 2, wrap=True) - .5) * 17
    wy = (fbm(N, N, 40, 6, 2, wrap=True) - .5) * 17
    crack = np.zeros((N, N), np.float32)
    for cell, lo, hi, seed in ((64, .12, .5, 1), (32, .42, .8, 2), (64 / 3, .72, 1.02, 3)):
        r = np.random.default_rng(seed)
        n = int(round(256 / cell))
        px = (np.arange(n)[None, :] + r.uniform(.1, .9, (n, n))) * 256 / n
        py = (np.arange(n)[:, None] + r.uniform(.1, .9, (n, n))) * 256 / n
        d1 = np.full((N, N), 1e9, np.float32); d2 = d1.copy()
        i1 = np.zeros((N, N), np.int32); i2 = i1.copy()
        k = 0
        for j in range(n):
            for i in range(n):
                dx = np.abs(xx + wx - px[j, i]); dx = np.minimum(dx % 256, 256 - dx % 256)
                dy = np.abs(yy + wy - py[j, i]); dy = np.minimum(dy % 256, 256 - dy % 256)
                d = np.hypot(dx, dy)
                a = d < d1
                b = (~a) & (d < d2)
                d2 = np.where(a, d1, np.where(b, d, d2)); i2 = np.where(a, i1, np.where(b, k, i2))
                d1 = np.where(a, d, d1); i1 = np.where(a, k, i1)
                k += 1
        T = r.uniform(lo, hi, (k, k)); T = np.triu(T) + np.triu(T, 1).T
        thr = T[i1, i2]
        e = (d2 - d1) * .5
        crack = np.maximum(crack, 1 - thr - e / 3.4)
    g = fbm(N, N, 26, 8, 4, wrap=True)
    b = fbm(N, N, 17, 9, 5, wrap=True)
    a = fbm(N, N, 24, 10, 3, wrap=True)
    Image.fromarray((np.clip(np.dstack([crack, g, b, a]), 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(path, optimize=True)


ALL = dict(ground=ground, facade=facade, masonry=masonry, brick=brick, wood=wood, concrete=lambda: concrete(0), rconcrete=lambda: concrete(1), steel=steel, straw=straw, glass=glass, ice=ice)
