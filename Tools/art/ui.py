"""Interface art: cut-corner plates, icons, title lettering. Units are 1080p interface pixels."""
from PIL import Image
from scipy import ndimage
import fx
import gear
from eng import *

PPU = 1.5       # texture pixels per interface pixel
CREAM = '#f4e6c4'


def octagon(w, h, cut, k=PPU):
    """Signed distance (interface px, > 0 inside) to a w x h plate with cut corners."""
    W, Hh = int(round(w * k)), int(round(h * k))
    yy, xx = np.mgrid[0:Hh, 0:W].astype(np.float32)
    x = np.abs((xx + .5) / k - w / 2)
    y = np.abs((yy + .5) / k - h / 2)
    return -np.maximum(np.maximum(x - w / 2, y - h / 2), (x + y - (w + h) / 2 + cut) / 1.41421)


def plate(fill, alpha, edge, size=72, cut=15, line=3.2, ink=2.4, dots=None):
    """9-slice plate: thin ink rim, coloured line, flat fill."""
    d = octagon(size, size, cut)
    cov = lambda t: np.clip((d - t) * PPU + .5, 0, 1)
    a0, a1, a2 = cov(0), cov(ink), cov(ink + line)
    rgb = np.zeros(d.shape + (3,), np.float32) + H(INK)
    al = a0.copy()
    if line:
        rgb = rgb * (1 - a1[..., None]) + H(edge) * a1[..., None]
    rgb = rgb * (1 - a2[..., None]) + H(fill) * a2[..., None]
    al = al * (1 - a2) + a2 * alpha
    return (np.clip(np.dstack([rgb, al]), 0, 1) * 255 + .5).astype(np.uint8)


def frame(edge, size=84, cut=17, line=3.6, ink=5):
    """9-slice border of a comic panel: ink with a coloured line in it, open in the middle; ink fills the cut corners."""
    d = octagon(size, size, cut)
    cov = lambda t: np.clip((d - t) * PPU + .5, 0, 1)
    a1, a2, a3 = cov(ink), cov(ink + line), cov(ink + line + 2.2)
    rgb = np.zeros(d.shape + (3,), np.float32) + H(INK)
    rgb = rgb * (1 - a1[..., None]) + H(edge) * a1[..., None]
    rgb = rgb * (1 - a2[..., None]) + H(INK) * a2[..., None]
    return (np.clip(np.dstack([rgb, 1 - a3]), 0, 1) * 255 + .5).astype(np.uint8)


def bars():
    """Health bar fill: flat with a dotted lower edge; tiles along x every 12 px."""
    k = PPU
    w, h = 48, 26
    yy, xx = np.mgrid[0:int(h * k), 0:int(w * k)].astype(np.float32) / k
    a = 6 / 1.41421
    u, v = (xx + yy) * .70711 / a, (xx - yy) * .70711 / a
    dot = np.hypot(u - np.floor(u) - .5, v - np.floor(v) - .5) / .7071
    t = np.clip((yy / h - .45) / .75, 0, 1)
    c = np.clip((dot - t) * 3 + .5, 0, 1)
    g = 1 - (1 - c) * .55
    return (np.dstack([g, g, g, np.ones_like(g)]) * 255 + .5).astype(np.uint8)


# ---------------- icons: 100 x 100, centre at the origin ----------------

def tri(cv, d=1, col=CREAM):
    cv.part(P((-22 * d, 32), (30 * d, 0), (-22 * d, -32)), col, 6, tex=.9, ow=3, bias=.15)


def up(cv):
    cv.part(P((0, 38), (31, 6), (13, 6), (13, -34), (-13, -34), (-13, 6), (-31, 6)), CREAM, 6, tex=.9, ow=3, bias=.15)


def pause(cv):
    for x in (-15, 15):
        cv.part(P((x - 9, -30), (x + 9, -30), (x + 9, 30), (x - 9, 30)), CREAM, 5, tex=.8, ow=3, bias=.15)


def skip(cv):
    for x in (-32, -4):
        cv.part(P((x, 27), (x + 26, 0), (x, -27)), CREAM, 5, tex=.8, ow=3, bias=.15)
    cv.part(P((25, -27), (34, -27), (34, 27), (25, 27)), CREAM, 4, tex=.8, ow=3, bias=.15)


def cog(cv):
    p = []
    for i in range(8):
        for a, q in ((-.24, 25), (-.17, 36), (.17, 36), (.24, 25)):
            t = i * math.pi / 4 + a
            p.append((q * math.cos(t), q * math.sin(t)))
    cv.part(P(*p), CREAM, 6, tex=.9, ow=3, bias=.12)
    cv.flat(EL(0, 0, 11, 11), INK)


def wind(cv):
    cv.part(P((-40, 5), (12, 5), (12, 19), (40, 0), (12, -19), (12, -5), (-40, -5)), CREAM, 4, tex=.7, ow=3, bias=.15)


def cloud(cv, col='#a89a86', y=0):
    cv.part([EL(-16, y, 17, 14), EL(4, y + 9, 20, 18), EL(22, y - 1, 15, 13), P((-24, y - 14), (28, y - 14), (28, y), (-24, y))], col, 8, tex=.9, ow=2.6)


def w_clear(cv):
    for i in range(12):
        a = i * math.pi / 6
        cv.flat(P((26 * math.cos(a - .1), 26 * math.sin(a - .1)), (42 * math.cos(a), 42 * math.sin(a)), (26 * math.cos(a + .1), 26 * math.sin(a + .1))), CREAM)
    cv.part(EL(0, 0, 21, 21), '#ffd16e', 8, tex=.7, ow=2.6, bias=.1)


def w_dead(cv):
    """The sun has burnt out: a black disc with a red rim, and a crack in it."""
    for i in range(12):
        a = i * math.pi / 6
        cv.flat(P((27 * math.cos(a - .1), 27 * math.sin(a - .1)), (42 * math.cos(a), 42 * math.sin(a)), (27 * math.cos(a + .1), 27 * math.sin(a + .1))), '#d2342a')
    cv.flat(EL(0, 0, 25, 25), '#fbe08a')
    cv.flat(EL(0, 0, 22.4, 22.4), INK)
    cv.flat(LN(3.0, (-17, 9), (-7, 4), (-3, 10), (4, -1), (1, -8), (12, -12)), '#d2342a')


def w_night(cv):
    """The crescent of a clear night, open to the right above, with a star in its arms."""
    a = [(30 * math.cos(math.radians(t)) - 3, 30 * math.sin(math.radians(t)) - 1) for t in range(78, 353, 11)]
    b = [(25.5 * math.cos(math.radians(t)) + 10.5, 25.5 * math.sin(math.radians(t)) + 9) for t in range(322, 105, -11)]
    cv.part(P(*a, *b), '#ffe9b0', 7, tex=.7, ow=2.6, bias=.1)
    for x, y, q in ((17, 13, 10), (36, 32, 5.5)):
        cv.flat(P(*[(x + q * r * math.cos(math.pi * i / 4 + math.pi / 2), y + q * r * math.sin(math.pi * i / 4 + math.pi / 2)) for i, r in enumerate((1, .34) * 4)]), CREAM)


def w_windy(cv):
    for y, x, L in ((18, -34, 52), (2, -40, 74), (-14, -26, 46)):
        cv.part(LN(5, (x, y), (x + L * .8, y), (x + L * .95, y + 5), (x + L * .92, y + 13), (x + L * .8, y + 13)), CREAM, 2, tex=.3, ow=2.2, bias=.2)


def w_rain(cv, bolt=False):
    cloud(cv, '#8f8576', 12)
    if bolt:
        cv.part(P((4, 0), (-10, -20), (0, -19), (-6, -40), (16, -13), (5, -14), (12, 0)), '#ffd16e', 3, tex=.3, ow=2.4, bias=.2)
    for x in (-22, 22) if bolt else (-20, -4, 12, 26):
        cv.flat(LN(6.4, (x, -8), (x - 7, -30)), INK)
        cv.flat(LN(3.2, (x, -8), (x - 7, -30)), CREAM)


def w_snow(cv):
    cloud(cv, '#c9bda6', 12)
    for x, y in ((-20, -14), (-2, -28), (16, -12), (28, -30), (-30, -34)):
        cv.part(EL(x, y, 4.4, 4.4), '#fffbe8', 1, tex=.1, ow=2, bias=.3)


def w_fog(cv):
    for y, a, b in ((24, -26, 30), (10, -38, 22), (-4, -28, 38), (-18, -38, 26)):
        cv.part(LN(6, (a, y), (b, y)), '#c9bda6', 2, tex=.6, ow=2.2, bias=.1)


def star(cv, on=True):
    """A torn paper star for the results; empty = a dark socket."""
    p = []
    for i in range(10):
        a = math.pi / 2 + i * math.pi / 5 + (.05 if i % 2 else -.02)
        q = 41 if i % 2 == 0 else 19
        p.append((q * math.cos(a), q * math.sin(a) - 3))
    if on:
        cv.part(P(*p), '#ffd16e', 13, tex=.9, ow=4.2, bias=.12)
        cv.flat(P((-7, 18), (-2, 26), (1, 12), (-8, 8)), '#fff3cf')
    else:
        cv.flat(P(*[(x * 1.06, y * 1.06) for x, y in p]), INK)
        cv.flat(P(*[(x * .90, y * .90) for x, y in p]), '#3a302b')


def lock(cv):
    cv.flat(LN(17, (-17, 2), (-17, 16), (-10, 29), (0, 33), (10, 29), (17, 16), (17, 2)), INK)
    cv.flat(LN(9, (-17, 2), (-17, 16), (-10, 29), (0, 33), (10, 29), (17, 16), (17, 2)), '#a89a86')
    cv.part(P((-29, 6), (29, 6), (29, -34), (-29, -34)), '#c9a24a', 9, tex=.9, ow=3.4, bias=.1)
    cv.flat(EL(0, -10, 6.5, 6.5), INK)
    cv.flat(P((-3.4, -12), (3.4, -12), (5, -25), (-5, -25)), INK)


def again(cv):
    p = [(27 * math.cos(math.radians(t)), 27 * math.sin(math.radians(t))) for t in range(38, 322, 18)]
    cv.flat(LN(19, *p), INK)
    cv.flat(LN(11, *p), CREAM)
    x, y = 27 * math.cos(math.radians(24)), 27 * math.sin(math.radians(24))
    cv.part(P((x - 24, y + 1), (x + 16, y - 2), (x + 3, y + 30)), CREAM, 4, tex=.4, ow=3, bias=.15)


def home(cv):
    cv.part(P((-24, 6), (-24, -32), (24, -32), (24, 6)), CREAM, 5, tex=.8, ow=3, bias=.15)
    cv.part(P((-40, 2), (0, 38), (40, 2), (32, -5), (0, 22), (-32, -5)), CREAM, 5, tex=.6, ow=3, bias=.15)
    cv.flat(P((-8, -32), (8, -32), (8, -10), (-8, -10)), INK)


def grid(cv):
    for x in (-26, 0, 26):
        for y in (-26, 0, 26):
            cv.part(P((x - 9, y - 9), (x + 9, y - 9), (x + 9, y + 9), (x - 9, y + 9)), CREAM, 3, tex=.5, ow=2.4, bias=.15)


def tick(cv):
    cv.part(P((-36, 2), (-24, 14), (-9, -3), (25, 34), (37, 22), (-9, -27)), '#ffd16e', 5, tex=.7, ow=3.4, bias=.15)


def cross(cv):
    cv.part(P((-32, 22), (-22, 32), (0, 10), (22, 32), (32, 22), (10, 0), (32, -22), (22, -32), (0, -10), (-22, -32), (-32, -22), (-10, 0)), '#d2342a', 5, tex=.7, ow=3.4, bias=.15)


def coin(cv):
    """What the gang is paid in: a mole's paw on it."""
    cv.part(EL(0, 0, 40, 41), '#f2b632', 12, tex=.8, ow=4.4, bias=.1)
    cv.flat([LN(3, *[(30 * math.cos(t), 31 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 40)])], '#a8691a', .9)
    cv.flat(EL(0, -8, 13, 11), '#7d4a12')
    for x, y, q in ((-15, 6, 20), (-5.4, 13, 7), (5.4, 13, -7), (15, 6, -20)):
        cv.flat(EL(x, y, 3.6, 7, q), '#7d4a12')
    cv.flat(LN(3.4, (-27, 12), (-20, 24), (-10, 30)), '#fff0b8', .95)


def dice(cv):
    c, q = math.cos(.26), math.sin(.26)
    R_ = lambda x, y: (x * c - y * q, x * q + y * c)
    cv.part(P(*[R_(x, y) for x, y in ((-30, -24), (-24, -30), (24, -30), (30, -24), (30, 24), (24, 30), (-24, 30), (-30, 24))]), CREAM, 9, tex=.8, ow=3.4, bias=.12)
    for x, y in ((-15, 15), (15, 15), (0, 0), (-15, -15), (15, -15)):
        cv.flat(EL(*R_(x, y), 6, 6), INK)


def info(cv):
    cv.part(EL(0, 0, 33, 33), CREAM, 9, tex=.8, ow=3.4, bias=.12)
    cv.flat(EL(0, 15, 6, 6), INK)
    cv.flat(P((-5.4, 5), (5.4, 5), (5.4, -21), (-5.4, -21)), INK)


def hand(cv):
    """A glove that points up like the hand of a mouse pointer; its fingertip is at (-9, 44)."""
    cv.part(P((-17, -43), (23, -43), (27, -27), (-21, -27)), '#e2392c', 3, tex=.4, ow=3, bias=.4)
    cv.part([LN(14, (-14, -16), (-29, -3), (-31, 3)), LN(16, (-9, -6), (-9, 36)), EL(5, -12, 24, 18), LN(13.5, (5, -6), (5, 10)), LN(13, (16.5, -6), (16.5, 7)), LN(12, (27, -10), (27, 2))], '#fff3d6', 5, tex=.5, ow=3.4, bias=.34)
    for x, b in ((-1.6, 12), (10.9, 10), (22, 6)):
        cv.flat(LN(2.8, (x, -5), (x, b)), INK)


ICONS = dict(star1=star, star0=lambda c: star(c, False), lock=lock, again=again, home=home, grid=grid, tick=tick, cross=cross, left=lambda c: tri(c, -1), right=tri, up=up, pause=pause, skip=skip, cog=cog, wind=wind,
             clear=w_clear, night=w_night, dead=w_dead, windy=w_windy, rain=w_rain, storm=lambda c: w_rain(c, True), snow=w_snow, fog=w_fog, dice=dice, coin=coin, info=info, hand=hand)


def logo():
    """«КРОТОБУМ» across a burst."""
    w = fx.word('КРОТОБУМ', 4, 210, sx=1.0)
    full = ndimage.binary_erosion(ndimage.binary_fill_holes(w[..., 3] > 127), iterations=5)     # solid ink behind the letters: no burst inside «Р» and «Б»
    a = np.where(full, w[..., 3:].squeeze(-1) / 255., 1.)[..., None]
    w[..., :3] = w[..., :3] * a + np.array([13, 11, 12]) * (1 - a)
    w[..., 3] = np.where(full, 255, w[..., 3])
    cv = Cv(420, 170, 3.6, 5)
    with cv.push(move(210, 85) @ scale(1.78, .74)):
        fx.boom(cv, 1)
    b = Image.fromarray(cv.out(3.6))
    t = Image.fromarray(w)
    t = t.crop(t.getbbox())
    k = b.width * .97 / t.width
    t = t.resize((int(t.width * k), int(t.height * k)), Image.LANCZOS)
    b.alpha_composite(t, ((b.width - t.width) // 2, (b.height - t.height) // 2))
    a = np.array(b)
    a[a[..., 3] == 0, :3] = (13, 11, 12)
    return a
