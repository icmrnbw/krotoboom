"""The grappling hook: the hook itself with its claws folded back and dug in, the gun that shoots it,
and the winch that is left standing with its strut, its peg and the taut cable. Mole units, pointing right."""
import random
from eng import *

STEEL, DARK, RUST, WOOD, BRASS, YELLOW, CLOTH, LEATHER = '#8f8c86', '#55524e', '#6b4227', '#8c6240', '#c79a4a', '#e0a92c', '#b9ae9a', '#6d4c32'


def shank(cv):
    """The forged bar with the eye for the cable at -40 and a striped collar."""
    cv.part(EL(-39, 0, 7.6, 7.6), STEEL, 2.4, tex=.8, rust=RUST, ow=1.9)
    cv.flat(EL(-39.4, 0, 3.6, 3.6), INK)
    cv.part(P((-34, -4.4), (6, -5.8), (6, 5.8), (-34, 4.4)), STEEL, 3.4, tex=1, rust=RUST)
    cv.part(P((-23, -6.8), (-11, -7.2), (-11, 7.2), (-23, 6.8)), YELLOW, 3, tex=.9, ow=1.3)
    for x in (-21.5, -16.5):
        cv.flat(P((x, -7), (x + 2.6, -7.1), (x + 5, 7.1), (x + 2.4, 7)), INK, .95, clip=True)


def crown(cv):
    cv.part(SM((2, -8), (10, -10.5), (17, -7), (19, 0), (17, 7), (10, 10.5), (2, 8), (0, 0)), DARK, 4.4, tex=.9, rust=RUST)
    cv.part(EL(9.4, 0, 3.5, 3.5), STEEL, 1.2, ow=1.2)


def spike(cv):
    cv.part(P((14, -5.6), (24, -4.4), (22, -8.6), (43, 0), (22, 8.6), (24, 4.4), (14, 5.6)), '#aeaaa2', 2.6, tex=.6, ow=1.8)


def grapnel(cv):
    """On its way: the spike in front, three great claws folded back. 86 long."""
    for s in (1, -1):
        with cv.push(scale(1, s)):
            cv.part(SM((3, 5), (13, 9), (17, 17), (12, 25.5), (2, 30), (-14, 33.5), (-25, 28.5), (-13, 29), (-1, 23.6), (5, 17), (3.4, 11)), STEEL, 3.4, tex=.9, rust=RUST, bias=.04 if s > 0 else -.10)
            cv.part(P((-12, 33.6), (-31, 30), (-19, 23.6), (-14, 28.6)), '#aeaaa2', 1.6, tex=.5, ow=1.5)
    spike(cv)
    shank(cv)
    crown(cv)
    # the claw that is nearest to us
    cv.part(SM((13, -4.4), (17.4, 1), (12, 7), (-2, 8.6), (-19, 6.4), (-4, 3.4), (5, 0)), STEEL, 2.6, tex=.8, rust=RUST, bias=.10)


def cracks(cv):
    """What the claws do to a wall, on top of it and under the hook: cracks round every point."""
    r = np.random.default_rng(4)
    for x, y, L, turns in ((41, 19, 13, (-25, 25, 70)), (41, -19, 13, (25, -25, -70)), (34, 0, 17, (-34, 3, 38))):
        for a in turns:
            t, p = math.radians(a), [(x, y)]
            for q in range(3):
                p.append((p[-1][0] + L * .45 * math.cos(t), p[-1][1] + L * .45 * math.sin(t)))
                t += r.uniform(-.75, .75)
            cv.flat(LN(2.7, *p[:3]), INK, .95)
            cv.flat(LN(1.5, *p[2:]), INK, .95)


def bitten(cv):
    """Dug in: the claws have sprung forward like talons. The surface of the wall is at about +27."""
    for s in (1, -1):
        with cv.push(scale(1, s)):
            cv.part(SM((13, 5), (5, 12), (2, 21), (8, 31), (20, 36), (33, 31), (41, 21), (30, 25), (21, 27), (14, 24), (11.4, 17), (16, 9)), STEEL, 3.4, tex=.9, rust=RUST, bias=.04 if s > 0 else -.10)
            cv.part(P((28, 33.4), (45, 16.4), (30, 23.4), (28.4, 28)), '#aeaaa2', 1.6, tex=.5, ow=1.5)
    cv.part(P((14, -5.6), (33, -5), (33, 5), (14, 5.6)), '#aeaaa2', 2.6, tex=.6, ow=1.8)
    shank(cv)
    crown(cv)
    cv.part(SM((4, -4.4), (12, -8.6), (26, -7.4), (36, -1.4), (26, -1.6), (13, -.6), (6, .8)), STEEL, 2.6, tex=.8, rust=RUST, bias=.10)


LOOP, SPARE = 64, 14         # world pixels: the length after which the cable repeats, and what is drawn beyond both ends to be blended in


def strand(cv, k):
    """The cable, upright, to be laid end to end (see seamless): whole, frayed (1), hanging by a few strands (2)."""
    r = random.Random(90 + k)
    w = (7.4, 6, 3.6)[k]
    m = lambda y: 1 - (0, .3, .5)[k] * math.exp(-((y / LOOP - .5) / .17) ** 2)
    ys = np.linspace(-SPARE - 8, LOOP + SPARE + 8, 33)
    n = (0, 4, 8)[k]
    for i in range(n):                  # broken strands: their ends curl away from the thin place
        y, s, q = LOOP * .5 + 38 * ((i + .5) / n - .5) + r.uniform(-2, 2), 1 if i % 2 else -1, r.uniform(5, 9.5)
        z = 1 if y < LOOP * .5 else -1
        c = [(s * (w * .25 + q * (t ** .8)), y + z * q * (1.9 * t - 1.5 * t ** 3)) for t in np.linspace(0, 1.06, 9)]
        cv.flat(LN(2.3, *c), INK); cv.flat(LN(1.05, *c), '#c9c2b4')
    cv.part(P(*[(-w / 2 * m(y), y) for y in ys], *[(w / 2 * m(y), y) for y in ys[::-1]]), '#aaa396', 2.6, tex=.6, ow=1.6, bump=.8, rust=RUST if k else None)
    step = LOOP / 15
    for i in range(-6, 24):
        y = i * step
        cv.flat(LN(1.15, (-w * .5, y - 1.8), (w * .5, y + 2.4)), INK, .88, clip=True)


def seamless(a, density, keep=8):
    """Makes a picture of strand() repeat without a joint: what lies beyond the one end is blended in at the other. keep: rows that are repeated outside."""
    n, s = int(LOOP * density), int(SPARE * density)
    q = a[::-1].astype(np.float32)          # from the lower end up
    q[..., :3] *= q[..., 3:] / 255
    o = q[s:s + n].copy()
    t = np.linspace(0, 1, s)[:, None, None]
    o[n - s:] = o[n - s:] * (1 - t) + q[:s] * t
    o[..., :3] /= np.maximum(o[..., 3:] / 255, 1e-3)
    o[n - s:, :, 3] = np.clip((o[n - s:, :, 3] / 255 - .5) * 3 + .5, 0, 1) * 255          # the outlines of both do not match: hard edges again
    o = np.concatenate([o[-keep:], o, o[:keep]])
    return np.clip(o[::-1] + .5, 0, 255).astype(a.dtype)


def drum(cv, x, y, r, turns=6):
    """A drum full of cable, seen from the side, with a crank."""
    cv.part(EL(x, y, r, r), CLOTH, r * .35, tex=1)
    for i in range(turns):
        q = r * (.93 - .11 * i)
        cv.flat(LN(1.0, *[(x + q * math.cos(t), y + q * math.sin(t)) for t in np.linspace(.5 + i, 5.6 + i, 16)]), INK, .85, clip=True)
    cv.part(EL(x, y, r * .34, r * .34), BRASS, 1.4, ow=1.2)


def gun(cv, load=True):
    """What throws it: a wide pipe on a stock, with the drum below."""
    if load:
        with cv.push(move(62, 3)):
            grapnel(cv)
    cv.part(P((-46, -13), (-20, -6), (-18, 7), (-46, -1)), WOOD, 3.4)
    cv.part(P((-47, -15), (-42, -14), (-42, 1), (-47, 1)), LEATHER, 1.6, ow=1.4)
    drum(cv, 1, -13, 14.5)
    cv.part(P((-25, -7), (24, -8), (24, 14), (-25, 12)), STEEL, 6, tex=1, rust=RUST)
    for x in (-19, 3):
        cv.part(P((x, -8.6), (x + 5.4, -8.8), (x + 5.4, 14), (x, 13.6)), BRASS, 1.8, tex=.8, ow=1.1)
    cv.part(P((21, -11), (33, -14.6), (33, 20.6), (21, 17)), DARK, 3.4, tex=.9, rust=RUST)
    cv.part(LN(3.4, (-13, 13), (-10, 21), (12, 21), (14, 14)), DARK, 1, ow=1.4)
    cv.part(LN(3, (1, -13), (-9, -24)), DARK, 1, ow=1.4)
    cv.part(EL(-10.5, -25.6, 4, 4), WOOD, 1.4, ow=1.4)


def winch(cv):
    """The head of the planted winch: the cable leaves over the wheel at the origin."""
    cv.part(P((-30, -19), (-5, -13), (4, -3), (4, 5), (-4, 6), (-30, -5)), DARK, 3.6, tex=1, rust=RUST)
    drum(cv, -19, -9, 14)
    cv.part(LN(3.4, (-19, -9), (-32, -20)), STEEL, 1, ow=1.4)
    cv.part(EL(-34, -21.6, 4.4, 4.4), WOOD, 1.5, ow=1.4)
    cv.part(EL(0, 0, 9, 9), BRASS, 3, tex=.8, ow=1.8)
    cv.part(EL(0, 0, 3.2, 3.2), DARK, 1, ow=1.2)


def peg(cv):
    """An iron stake with a ring, driven in at a slant; the ground is at 0."""
    cv.part(P((-3.4, -6), (3.4, -6), (4.2, 15), (-4.2, 15)), DARK, 2, tex=.9, rust=RUST)
    cv.part(P((-7.4, 14), (7.4, 14), (6.4, 20), (-6.4, 20)), STEEL, 1.8, tex=.8, rust=RUST)
    cv.part(EL(5, 9, 4.6, 4.6), STEEL, 1, ow=1.4)
    cv.flat(EL(5, 9, 2.1, 2.1), INK)


def icon(cv):
    """For the menu: the hook with a curl of its cable."""
    for w, c in ((9.6, INK), (5.4, CLOTH)):
        cv.flat(LN(w, *smooth([(-19, -21), (-31, -35), (-48, -33), (-55, -15), (-47, 1), (-33, 3), (-33, 3), (-19, -21)])[1:44]), c)
    for x, y in ((-25.5, -28.6), (-35, -36), (-45, -34.4), (-52, -26), (-54.6, -15), (-52, -5)):
        cv.flat(LN(1.3, (x - 2.2, y - 2), (x + 2.2, y + 2)), INK, .9)
    with cv.push(move(16, 8) @ rot(38) @ scale(1.12)):
        grapnel(cv)
