"""Ink-and-halftone drawing engine for the dark comic style.

Everything is drawn in "sample units" (a soldier mole is 75 units tall), y up, on a transparent
canvas. A shape gets an uneven ink outline and is shaded flat colour -> halftone dots -> solid black,
lit from the upper left.
"""
import math
import cv2
import numpy as np

INK = '#0d0b0c'
BONE = '#ecd9ae'
OUTLINE = 1.9   # average ink outline, sample units


def H(h):
    if not isinstance(h, str):
        return np.asarray(h, np.float32)
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def fbm(h, w, cell, seed, oct=4, ax=1.0, wrap=False):
    """Fractal value noise, normalised to about 0..1 around 0.5. wrap=True makes it tileable."""
    r = np.random.default_rng(seed)
    o = np.zeros((h, w), np.float32)
    a = 1.0
    t = 0
    for k in range(oct):
        c = max(2, cell / 2 ** k)
        gh, gw = max(2, int(round(h / c))), max(2, int(round(w / (c * ax))))
        if wrap:
            g = r.random((gh, gw), np.float32)
            g = np.pad(g, 3, mode='wrap')
            b = cv2.resize(g, (int(round(w * (gw + 6) / gw)), int(round(h * (gh + 6) / gh))), interpolation=cv2.INTER_CUBIC)
            y0, x0 = int(round(3 * h / gh)), int(round(3 * w / gw))
            o += a * b[y0:y0 + h, x0:x0 + w]
        else:
            g = r.random((int(h / c) + 3, int(w / (c * ax)) + 3), np.float32)
            o += a * cv2.resize(g, (w, h), interpolation=cv2.INTER_CUBIC)
        t += a
        a *= .55
    o /= t
    return np.clip(.5 + (o - o.mean()) / (o.std() * 4.5), 0, 1)


def smooth(p, n=8):
    """Closed Catmull-Rom curve through the points."""
    p = np.array(p, float)
    N = len(p)
    out = []
    for i in range(N):
        a, b, c, d = p[(i - 1) % N], p[i], p[(i + 1) % N], p[(i + 2) % N]
        for k in range(n):
            t = k / n
            out.append(.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3))
    return np.array(out)


def P(*p): return ('p', np.array(p, float))
def SM(*p): return ('p', smooth(p))
def LN(w, *p): return ('l', np.array(p, float), w)


def EL(cx, cy, rx, ry, rot=0):
    t = np.linspace(0, 2 * np.pi, 40, endpoint=False)
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    x, y = rx * np.cos(t), ry * np.sin(t)
    return ('p', np.stack([cx + x * c - y * s, cy + x * s + y * c], 1))


def rot(deg, cx=0, cy=0):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, -s, cx - c * cx + s * cy], [s, c, cy - s * cx - c * cy], [0, 0, 1]], float)


def move(x, y): return np.array([[1, 0, x], [0, 1, y], [0, 0, 1]], float)
def scale(sx, sy=None): return np.array([[sx, 0, 0], [0, sx if sy is None else sy, 0], [0, 0, 1]], float)


class Cv:
    """A transparent canvas W x Hh sample units, S pixels per unit."""
    def __init__(s, W, Hh, S, seed=1, ow=OUTLINE):
        s.W, s.H, s.S = W, Hh, S
        s.w, s.h = int(round(W * S)), int(round(Hh * S))
        s.im = np.zeros((s.h, s.w, 3), np.float32)   # premultiplied colour
        s.al = np.zeros((s.h, s.w), np.float32)
        s.M = np.eye(3)
        s.stack = []
        s.ow = ow
        s.ink = H(INK)
        s.n = fbm(s.h, s.w, 26 * S, seed, 6)
        s.f = fbm(s.h, s.w, 3.2 * S, seed + 1, 3)
        yy, xx = np.mgrid[0:s.h, 0:s.w].astype(np.float32)
        a = 3.3 * S
        u = (xx + yy) * .7071 / a
        v = (xx - yy) * .7071 / a
        s.dot = np.hypot(u - np.floor(u) - .5, v - np.floor(v) - .5) / .7071

    # --- transforms: local -> canvas units ---
    def push(s, m):
        s.stack.append(s.M)
        s.M = s.M @ m
        return s

    def pop(s): s.M = s.stack.pop()
    def __enter__(s): return s
    def __exit__(s, *a): s.pop()

    @property
    def k(s): return math.sqrt(abs(s.M[0, 0] * s.M[1, 1] - s.M[0, 1] * s.M[1, 0]))

    def tr(s, p):
        q = p @ s.M[:2, :2].T + s.M[:2, 2]
        return np.stack([q[:, 0] * s.S, (s.H - q[:, 1]) * s.S], 1)

    def mask(s, shapes, m):
        if not isinstance(shapes, list):
            shapes = [shapes]
        k = s.k
        q = [(x[0], s.tr(x[1]), x[2] if len(x) > 2 else 0) for x in shapes]
        a = np.concatenate([z[1] for z in q])
        g = m + max([z[2] for z in q]) * k * s.S + 3
        x0, y0 = np.floor(a.min(0) - g).astype(int)
        x1, y1 = np.ceil(a.max(0) + g).astype(int)
        x0, y0 = max(0, x0), max(0, y0)
        x1, y1 = min(s.w, x1), min(s.h, y1)
        if x1 - x0 < 2 or y1 - y0 < 2:
            return None
        M = np.zeros((y1 - y0, x1 - x0), np.uint8)
        for t, pt, w in q:
            i = np.round((pt - [x0, y0]) * 16).astype(np.int32)
            if t == 'p':
                cv2.fillPoly(M, [i], 255, cv2.LINE_AA, 4)
            else:
                cv2.polylines(M, [i], False, 255, max(1, int(round(w * k * s.S))), cv2.LINE_AA, 4)
        return x0, y0, x1, y1, M.astype(np.float32) / 255

    def over(s, sl, a, col):
        """Composites colour (constant or per pixel) with coverage a over the canvas."""
        A = a[..., None]
        s.im[sl] = s.im[sl] * (1 - A) + col * A
        s.al[sl] = s.al[sl] * (1 - a) + a

    def part(s, shapes, col, infl=5, tex=.5, ink=True, rust=None, bump=1.0, ow=None, emit=False, clip=False, bias=0.0):
        """A solid piece: ink outline, flat colour, halftone, black shade."""
        col = H(col)
        S = s.S
        o = (ow if ow is not None else s.ow) * S
        ig = max(1.2, infl * s.k * S * .55)
        r = s.mask(shapes, ig * 1.5 + o + 2)
        if r is None:
            return
        x0, y0, x1, y1, M = r
        sl = (slice(y0, y1), slice(x0, x1))
        n = s.n[sl]
        f = s.f[sl]
        if ink:
            d = cv2.distanceTransform((M < .5).astype(np.uint8), cv2.DIST_L2, 5)
            a = np.clip(o * (.45 + 1.2 * n) - d + .5, 0, 1)
            if clip:
                a = a * s.al[sl]
            s.over(sl, a, s.ink)
        if clip:
            M = M * s.al[sl]
        if emit:
            s.over(sl, M, col)
            return
        hb = cv2.GaussianBlur(M, (0, 0), ig)
        gx = cv2.Sobel(hb, cv2.CV_32F, 1, 0, ksize=3) / 8 * ig * 2.5
        gy = cv2.Sobel(hb, cv2.CV_32F, 0, 1, ksize=3) / 8 * ig * 2.5
        lit = .5 * gx + .85 * gy
        c = np.broadcast_to(col, M.shape + (3,)).copy()
        if rust is not None:
            t = np.clip((n - .5) * 5 + .25, 0, 1)[..., None] * .85
            c = c * (1 - t) + H(rust) * t
        v = .62 + bias + lit * 1.5 * bump + (n - .5) * .35 * tex + (f - .5) * .30 * tex
        c = c * np.where(v > .95, 1.13, 1.0)[..., None]
        mid = np.clip((v - .36) / .24, 0, 1)
        dots = np.clip((s.dot[sl] - (1 - mid)) * S * 1.2 + .5, 0, 1)
        dots = np.where(v > .60, 1, np.where(v < .36, 0, dots))[..., None]
        c = c * dots + s.ink * (1 - dots)
        s.over(sl, M, np.clip(c, 0, 1))

    def flat(s, shapes, col, a=1.0, blur=0, clip=False):
        r = s.mask(shapes, blur * s.S * 3 + 2)
        if r is None:
            return
        x0, y0, x1, y1, M = r
        sl = (slice(y0, y1), slice(x0, x1))
        if blur:
            M = cv2.GaussianBlur(M, (0, 0), blur * s.S)
        if clip:
            M = M * s.al[sl]
        s.over(sl, M * a, H(col))

    def out(s, px_per_unit):
        """RGBA bytes at the wanted density; hidden pixels carry ink so filtering never shows a light rim."""
        w, h = int(round(s.W * px_per_unit)), int(round(s.H * px_per_unit))
        im = cv2.resize(s.im, (w, h), interpolation=cv2.INTER_AREA)
        al = cv2.resize(s.al, (w, h), interpolation=cv2.INTER_AREA)
        rgb = np.where(al[..., None] > 1 / 512, im / np.maximum(al, 1e-4)[..., None], s.ink)
        return (np.clip(np.dstack([rgb, al]), 0, 1) * 255 + .5).astype(np.uint8)
