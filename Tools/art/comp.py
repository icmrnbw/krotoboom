"""A little compositor for previews outside Unity: sprites with affine transforms and bent strips."""
import math
import numpy as np
import cv2


class Comp:
    """Canvas in units, y up; z pixels per unit."""
    def __init__(s, x0, y0, x1, y1, z, bg=(201, 86, 58)):
        s.x0, s.y1, s.z = x0, y1, z
        s.w, s.h = int(round((x1 - x0) * z)), int(round((y1 - y0) * z))
        s.im = np.zeros((s.h, s.w, 3), np.float32)
        s.im[:] = bg

    def px(s, m):
        """Unit matrix (2x3, y up) -> pixel matrix."""
        z = s.z
        return np.array([[m[0][0] * z, m[0][1] * z, (m[0][2] - s.x0) * z], [-m[1][0] * z, -m[1][1] * z, (s.y1 - m[1][2]) * z]], np.float64)

    def blit(s, rgba, M, tint=(1, 1, 1, 1)):
        h, w = rgba.shape[:2]
        c = np.array([[0, 0, 1], [w, 0, 1], [w, h, 1], [0, h, 1]], float) @ M.T
        x0, y0 = np.floor(c.min(0)).astype(int) - 1
        x1, y1 = np.ceil(c.max(0)).astype(int) + 1
        x0, y0, x1, y1 = max(0, x0), max(0, y0), min(s.w, x1), min(s.h, y1)
        if x1 <= x0 or y1 <= y0:
            return
        N = M.copy(); N[0, 2] -= x0; N[1, 2] -= y0
        a = rgba.astype(np.float32)
        a = np.dstack([a[..., :3] * (a[..., 3:] / 255), a[..., 3]])
        k = math.sqrt(abs(np.linalg.det(M[:, :2])))
        if k < .6:
            q = max(1, int(round(.8 / k)))
            a = cv2.blur(a, (q, q))
        r = cv2.warpAffine(a, N, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
        t = tint[3] if len(tint) > 3 else 1
        al = r[..., 3:] / 255 * t
        s.im[y0:y1, x0:x1] = s.im[y0:y1, x0:x1] * (1 - al) + r[..., :3] * np.array(tint[:3], np.float32) * t

    def sprite(s, sp, x, y, ang=0, sx=1, sy=1, tint=(1, 1, 1, 1), mir=None):
        """sp = (rgba, pivot px from the bottom left, px per unit)."""
        im, (px, py), ppu = sp
        h = im.shape[0]
        c, q = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        # image px (u right, v down) -> units
        A = np.array([[1 / ppu, 0, -px / ppu], [0, -1 / ppu, (h - py) / ppu], [0, 0, 1]])
        T = np.array([[c * sx, -q * sy, x], [q * sx, c * sy, y], [0, 0, 1]])
        if mir is not None:
            T = np.vstack([mir, [0, 0, 1]]) @ T
        s.blit(im, s.px((T @ A)[:2]), tint)

    def strip(s, sp, pts, k=1, tint=(1, 1, 1, 1), mir=None):
        """Bends a horizontal sprite along the points; the sprite's x = 0 sits at pts[0]."""
        im, (px, py), ppu = sp
        h, w = im.shape[:2]
        p = np.array(pts, float)
        d = np.hypot(*np.diff(p, axis=0).T)
        L = np.concatenate([[0], np.cumsum(d)])
        u0, u1 = -px / ppu * k, (w - px) / ppu * k
        us = np.concatenate([[u0], np.linspace(0, L[-1], 22), [max(u1, L[-1] + .01)]])

        def at(u):
            if u <= 0:
                t = (p[1] - p[0]) / d[0]
                return p[0] + t * u, t
            if u >= L[-1]:
                t = (p[-1] - p[-2]) / d[-1]
                return p[-1] + t * (u - L[-1]), t
            i = min(np.searchsorted(L, u, 'right') - 1, len(d) - 1)
            t = (p[i + 1] - p[i]) / d[i]
            return p[i] + t * (u - L[i]), t
        top, bot = (h - py) / ppu * k, -py / ppu * k
        V = []
        for u in us:
            c, t = at(u)
            # soften the normals over a short window so the elbow is round
            t = (at(u - 1.5)[1] + at(u + 1.5)[1] + t)
            t = t / (np.hypot(*t) + 1e-9)
            n = np.array([-t[1], t[0]])
            V.append((c + n * top, c + n * bot))
        z = s.z
        a = im.astype(np.float32)
        a = np.dstack([a[..., :3] * (a[..., 3:] / 255), a[..., 3]])

        def tp(q):
            if mir is not None:
                q = np.array([mir[0][0] * q[0] + mir[0][1] * q[1] + mir[0][2], mir[1][0] * q[0] + mir[1][1] * q[1] + mir[1][2]])
            return [(q[0] - s.x0) * z, (s.y1 - q[1]) * z]
        T = np.array([[tp(q[0]), tp(q[1])] for q in V])
        x0, y0 = np.maximum(0, np.floor(T.reshape(-1, 2).min(0)).astype(int) - 1)
        x1, y1 = np.ceil(T.reshape(-1, 2).max(0)).astype(int) + 2
        x1, y1 = min(s.w, x1), min(s.h, y1)
        if x1 <= x0 or y1 <= y0:
            return
        mu = np.full((y1 - y0, x1 - x0), -1, np.float32); mv = mu.copy()
        yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32) + .5
        for i in range(len(us) - 1):
            ua, ub = us[i] / k * ppu + px, us[i + 1] / k * ppu + px
            uv = [(ua, 0), (ub, 0), (ub, h), (ua, h)]
            d4 = [T[i][0], T[i + 1][0], T[i + 1][1], T[i][1]]
            for tri in ((0, 1, 2), (0, 2, 3)):
                A, B, C_ = (d4[j] for j in tri)
                det = (B[0] - A[0]) * (C_[1] - A[1]) - (C_[0] - A[0]) * (B[1] - A[1])
                if abs(det) < 1e-6:
                    continue
                qx0, qy0 = max(0, int(min(A[0], B[0], C_[0])) - 1 - x0), max(0, int(min(A[1], B[1], C_[1])) - 1 - y0)
                qx1, qy1 = int(max(A[0], B[0], C_[0])) + 2 - x0, int(max(A[1], B[1], C_[1])) + 2 - y0
                X, Y = xx[qy0:qy1, qx0:qx1], yy[qy0:qy1, qx0:qx1]
                l1 = ((X - A[0]) * (C_[1] - A[1]) - (C_[0] - A[0]) * (Y - A[1])) / det
                l2 = ((B[0] - A[0]) * (Y - A[1]) - (X - A[0]) * (B[1] - A[1])) / det
                m = (l1 >= -.004) & (l2 >= -.004) & (l1 + l2 <= 1.004)
                U = uv[tri[0]]; Vb = uv[tri[1]]; W = uv[tri[2]]
                mu[qy0:qy1, qx0:qx1][m] = (U[0] + l1 * (Vb[0] - U[0]) + l2 * (W[0] - U[0]))[m] - .5
                mv[qy0:qy1, qx0:qx1][m] = (U[1] + l1 * (Vb[1] - U[1]) + l2 * (W[1] - U[1]))[m] - .5
        r = cv2.remap(a, mu, mv, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
        r[mu < -.6] = 0
        al = r[..., 3:] / 255
        s.im[y0:y1, x0:x1] = s.im[y0:y1, x0:x1] * (1 - al) + r[..., :3] * np.array(tint[:3], np.float32)

    def save(s, path):
        cv2.imwrite(path, np.clip(s.im, 0, 255).astype(np.uint8)[..., ::-1])


def ik(a, b, l1, l2, bend=1):
    """Two-bone chain from a to b: the middle joint and the reachable end."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    D = max(1e-3, np.hypot(*d))
    m = (l1 + l2) * .999
    if D > m:
        b = a + d / D * m
        d = b - a
        D = m
    D = max(D, abs(l1 - l2) + .01)
    x = (l1 * l1 - l2 * l2 + D * D) / (2 * D)
    h = math.sqrt(max(0, l1 * l1 - x * x))
    t = d / D
    return a + t * x + np.array([-t[1], t[0]]) * h * bend, b


def bent(a, m, b, r=9, n=7):
    """a -> m -> b with the corner rounded."""
    a, m, b = (np.array(q, float) for q in (a, m, b))
    r1 = min(r, np.hypot(*(m - a)) * .6)
    r2 = min(r, np.hypot(*(b - m)) * .6)
    p = m + (a - m) / (np.hypot(*(a - m)) + 1e-9) * r1
    q = m + (b - m) / (np.hypot(*(b - m)) + 1e-9) * r2
    out = [a]
    for i in range(n + 1):
        t = i / n
        out.append((1 - t) ** 2 * p + 2 * t * (1 - t) * m + t * t * q)
    out.append(b)
    return out
