"""Explosions, smoke, fire, debris and sound-effect lettering. No soft gradients: shapes stay hard-edged."""
import os
import random
from PIL import Image, ImageDraw, ImageFont
from eng import *

RED, ORANGE, YELLOW, WHITE = '#d2342a', '#f0972e', '#fbe08a', '#fffbe8'
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Resources', 'Fonts')


def star(r0, r1, n, sd, sq=.94):
    q = random.Random(sd)
    p = []
    for i in range(n * 2):
        a = math.pi * i / n + q.uniform(-.07, .07)
        R = (r1 if i % 2 else r0) * q.uniform(.78, 1.15)
        p.append((R * math.cos(a), R * math.sin(a) * sq))
    return P(*p)


def boom(cv, f):
    """Blast frames for a star of radius ~100: flash, full star, second full star, burning out."""
    if f == 0:
        cv.flat(star(72, 34, 11, 21), INK)
        cv.flat(star(62, 30, 11, 21), YELLOW)
        cv.flat(star(48, 22, 10, 22), WHITE)
    elif f in (1, 2):
        s = f * 10
        cv.flat(star(110, 66, 15, s + 1), INK)
        cv.flat(star(99, 59, 15, s + 1), RED)
        cv.flat(star(78, 45, 14, s + 2), ORANGE)
        cv.flat(star(56, 31, 12, s + 3), YELLOW)
        if f == 1:
            cv.flat(star(33, 18, 10, s + 4), WHITE)
    else:
        cv.flat(star(106, 74, 16, 41), INK)
        r = random.Random(8)
        for i in range(17):
            a = r.uniform(0, 6.283)
            R = r.uniform(26, 78)
            w = r.uniform(4, 10)
            x, y = R * math.cos(a), R * math.sin(a)
            cv.flat(P((x - w * math.sin(a), y + w * math.cos(a)), (x + w * 2.4 * math.cos(a), y + w * 2.4 * math.sin(a)), (x + w * math.sin(a), y - w * math.cos(a)), (x - w * 1.2 * math.cos(a), y - w * 1.2 * math.sin(a))), RED if i % 3 else ORANGE)


def rays(cv, sd=11):
    """Ink rays bursting outwards."""
    r = random.Random(sd)
    for i in range(30):
        a = i * 6.283 / 30 + r.uniform(-.1, .1)
        R = r.uniform(105, 190)
        w = r.uniform(.025, .06)
        cv.flat(P((62 * math.cos(a - w), 62 * math.sin(a - w)), (R * math.cos(a), R * math.sin(a)), (62 * math.cos(a + w), 62 * math.sin(a + w))), INK)


def puff(cv, sd, ink):
    """A billow: solid black smoke, or an outlined dust cloud to be tinted."""
    r = random.Random(sd)
    b = [EL(0, 0, 27, 25)]
    for i in range(8):
        a = i * .785 + r.uniform(-.2, .2)
        R = r.uniform(18, 25)
        q = r.uniform(12, 18)
        b.append(EL(R * math.cos(a), R * math.sin(a) * .9, q, q))
    if ink:
        cv.flat(b, INK)
        for i in range(3):     # two or three thin contour strokes give the black some volume
            a = r.uniform(1.6, 3.2)
            R = r.uniform(12, 25)
            q = [(R * math.cos(a + t * .16) - 4, R * math.sin(a + t * .16) + 2) for t in range(-4, 5)]
            cv.flat(LN(1.6, *q), '#5b2a24')
    else:
        cv.part(b, '#ffffff', 9, tex=.5, ow=2.4, bias=.08)
        for i in range(3):
            a = r.uniform(0, 6.28)
            q = [(13 * math.cos(a + t * .2) + 3, 13 * math.sin(a + t * .2)) for t in range(-3, 4)]
            cv.flat(LN(1.6, *q), INK, .9)


def flame(cv, f):
    """A tongue of fire, four frames; foot at the origin, ~60 tall."""
    r = random.Random(30 + f)
    s = [-1, .4, 1, -.5][f]
    def tongue(k, dx):
        return SM((-15 * k, 3), (-19 * k + dx * .2, 15 * k), (-13 * k + dx * .5 + r.uniform(-2, 2), 27 * k), (-15 * k + dx, 40 * k), (-6 * k + dx * .8, 33 * k), (1 * k + dx * 1.6, 60 * k), (7 * k + dx, 38 * k), (15 * k + dx * 1.2, 45 * k), (13 * k + dx * .5, 27 * k), (18 * k, 14 * k), (13 * k, 3), (0, 0))
    a = tongue(1, s * 5)
    cv.part(a, RED, 1, ow=2.6, emit=True)
    cv.flat(tongue(.74, s * 3.6), ORANGE)
    cv.flat(tongue(.44, s * 2), YELLOW)


def rock(cv, sd):
    r = random.Random(sd)
    p = [(r.uniform(8, 12) * math.cos(a), r.uniform(7.4, 11) * math.sin(a)) for a in [i * 6.283 / 7 + r.uniform(-.2, .2) for i in range(7)]]
    cv.part(P(*p), '#ffffff', 5, tex=.9, ow=2.2)


def splinter(cv, sd):
    r = random.Random(sd)
    p = [(-19, r.uniform(-2, 1)), (-15, -4), (6, -3.4), (18, -5 + r.uniform(0, 3)), (13, 0), (20, 3), (5, 3.6), (-12, 4)]
    cv.part(P(*p), '#ffffff', 2.4, tex=.9, ow=2)
    cv.flat(LN(.9, (-12, .6), (8, -.4)), INK, .8)


def shard(cv, sd):
    r = random.Random(sd)
    cv.part(P((-9, -6 + r.uniform(-2, 2)), (10, -3), (3 + r.uniform(-3, 3), 11)), '#ffffff', 2, tex=.3, ow=1.8, bias=.2)


def spark(cv):
    """A streak pointing right."""
    cv.flat(P((-22, 0), (4, 4.4), (16, 0), (4, -4.4)), INK)
    cv.flat(P((-17, 0), (4, 2.7), (12, 0), (4, -2.7)), YELLOW)


def ember(cv):
    cv.flat(P((-5, -1), (0, 5), (5, 1), (0, -5)), '#ffffff')


def drop(cv):
    cv.part(SM((0, 13), (-5, 2), (-6, -4), (0, -9), (6, -4), (5, 2)), '#ffffff', 3, tex=.2, ow=2, bias=.1)


def crown(cv, f):
    """Water thrown up by something heavy: two frames, foot at the origin."""
    r = random.Random(60 + f)
    p, q = [], []
    n = 9
    for i in range(n * 2 + 1):
        t = i / (n * 2)
        x = -62 + 124 * t
        h = (30 + 84 * math.sin(math.pi * t)) * (1 if i % 2 else .4) * r.uniform(.75, 1.1) * (1 if f == 0 else .72)
        spread = 1 + .28 * h / 100 * (1 + f * .6)
        p.append((x * spread, h))
        q.append((x * spread * .82, h * .72))
    cv.part(P(*p, (52, -8), (-52, -8)), '#33232a', 3, ow=1.5, emit=True)
    cv.flat(P(*q, (42, -8), (-42, -8)), '#ecd9ae')
    cv.flat(P(*[(a * .72, b * .72) for a, b in q], (30, -8), (-30, -8)), '#33232a')


def lines(cv):
    """Thin radial strokes: the shock of a blast."""
    r = random.Random(3)
    for i in range(56):
        a = i * 6.283 / 56 + r.uniform(-.04, .04)
        R0, R1 = r.uniform(62, 78), r.uniform(84, 98)
        w = r.uniform(.4, 1.3)
        d = np.array([math.cos(a), math.sin(a)])
        n = np.array([-d[1], d[0]]) * w
        cv.flat(P(d * R0, d * R1 + n, d * R1 - n), '#ffffff')


def muzzle(cv, sd=0):
    """Flash at a gun's muzzle, pointing right; the muzzle is the origin, ~46 long."""
    r = random.Random(70 + sd)
    def s(k):
        return P((-3, -3 * k), (4, -7 * k), (15 * k + 2, -19 * k + r.uniform(-2, 2)), (16 * k, -7 * k), (46 * k, r.uniform(-3, 3)), (17 * k, 7 * k), (14 * k + 2, 18 * k + r.uniform(-2, 2)), (4, 7 * k), (-3, 3 * k))
    cv.part(s(1), ORANGE, 1, ow=2.6, emit=True)
    cv.flat(s(.72), YELLOW)
    cv.flat(s(.42), WHITE)


def slash(cv):
    """Arc of a swung club, opening to the right; radius ~50."""
    a = [(56 * math.cos(t), 56 * math.sin(t)) for t in np.linspace(-1.05, 1.5, 24)]
    b = [((56 - 20 * math.sin((t + 1.05) / 2.55 * math.pi) ** .8) * math.cos(t), (56 - 20 * math.sin((t + 1.05) / 2.55 * math.pi) ** .8) * math.sin(t)) for t in np.linspace(1.5, -1.05, 24)]
    cv.part(P(*(a + b)), '#fffbe8', 1, ow=2.4, emit=True)


def halo(cv, n=13):
    """A round glow made of dots that shrink towards the rim (white, radius 100, to be tinted)."""
    p = 100 / n
    for i in range(-n - 2, n + 3):
        for j in range(-n - 2, n + 3):
            x, y = (i + .5 * (j % 2)) * p, j * p * .866
            d = math.hypot(x, y) / 100
            q = p * .66 * (1 - d) ** .75 if d < 1 else 0
            if q > .5:
                cv.flat(EL(x, y, q, q), '#ffffff')


WORDS = {   # name: text, angle, letters
    'babah': ('БА-БАХ!', 9), 'boom': ('БУМ!', -7), 'trah': ('ТРАХ!', 8), 'bdysh': ('БДЫЩ!', -9), 'babababah': ('БА-БА-БАХ!!!', 7),
    'plyuh': ('ПЛЮХ!', -6), 'hryas': ('ХРЯСЬ!', 8), 'dzyn': ('ДЗЫНЬ!', -8), 'vzhuh': ('ВЖУХ!', 6), 'pshsh': ('ПШ-Ш-Ш', -5), 'grob': ('ГОТОВ!', 6),
    'ratata': ('ТРА-ТА-ТА!', 6), 'bzzz': ('БЗЗЗТ!', -8), 'bac': ('БАЦ!', 9), 'bulk': ('БУЛЬК!', -7), 'vuh': ('ВУХ!', 8), 'tren': ('ТРЕНЬ!', -8), 'cap': ('ЦАП!', 7), 'kapec': ('КАПЕЦ!', 8),
}


def word(text, angle, size=150, fill=(251, 224, 138), sx=1.0):
    """Lettering with a heavy ink edge, jumping letters and a red drop."""
    f = ImageFont.truetype(os.path.join(FONT, 'Rubik-Black.ttf'), size)
    w = int(f.getlength(text)) + size * 2
    T = Image.new('RGBA', (w, int(size * 2.4)), (13, 11, 12, 0))
    d = ImageDraw.Draw(T)
    r = random.Random(len(text) * 7 + ord(text[0]))
    for st, col, off in ((int(size * .15), (13, 11, 12, 255), (0, 0)), (int(size * .15), (13, 11, 12, 255), (size * .05, size * .07)), (0, (210, 52, 42, 255), (size * .035, size * .045)), (0, fill + (255,), (0, 0))):
        x = float(size)
        r.seed(5)
        for i, ch in enumerate(text):
            dy = r.uniform(-.05, .05) * size
            d.text((x + off[0], T.height / 2 + dy + off[1]), ch, font=f, fill=col, stroke_width=st, stroke_fill=col, anchor='lm')
            x += f.getlength(ch) * .97
    T = T.rotate(angle, resample=Image.BICUBIC, expand=True)
    a = np.array(T)
    a[a[..., 3] == 0, :3] = (13, 11, 12)
    return a
