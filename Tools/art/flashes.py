"""flashes.py <film.rgb> [film.rgb ...] : is a film of the game safe for people who cannot stand flicker?

Reads what the scenes nuke:f<day> of PictureTest write (200 x 90 pixels, 60 frames a second) and counts for every
pixel how often it turns from dark to bright or back within one second. A turn is a change of the relative luminance
by a tenth or more with the darker end below .8; two turns are a flash. Three flashes a second on more than a quarter
of the picture are the limit of WCAG 2.3.1; the same is done for saturated red.
"""
import sys
import numpy as np

W, H, FPS = 200, 90, 60


def turns(v, step, top):
    """For every frame and pixel: has the value just turned by step or more against its last extreme?"""
    lo, hi, way = v[0].copy(), v[0].copy(), np.zeros(v[0].shape, np.int8)
    out = np.zeros(v.shape, bool)
    for i in range(1, len(v)):
        x = v[i]
        up = (x - lo >= step) & (lo < top) & (way <= 0)
        down = (hi - x >= step) & (x < top) & (way >= 0) & ~up
        out[i] = up | down
        way[up], way[down] = 1, -1
        lo = np.where(up | down, x, np.minimum(lo, x)); hi = np.where(up | down, x, np.maximum(hi, x))
        lo = np.where(way > 0, np.where(up, x, lo), lo)
    return out


def worst(t):
    """The largest part of the picture with more than so many turns within one second, and when."""
    c = np.cumsum(np.concatenate([np.zeros((1,) + t.shape[1:], np.int16), t.astype(np.int16)]), 0)
    n = max(1, len(t) - FPS)
    per = np.stack([c[min(i + FPS, len(t))] - c[i] for i in range(n)])
    return {k: ((per >= k).reshape(n, -1).mean(1).max(), (per >= k).reshape(n, -1).mean(1).argmax() / FPS) for k in (3, 5, 7)}


def main():
    for path in sys.argv[1:]:
        a = np.fromfile(path, np.uint8).reshape(-1, H, W, 3).astype(np.float32) / 255
        lin = np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
        lum = lin @ np.array([.2126, .7152, .0722], np.float32)
        red = np.where(lin[..., 0] / np.maximum(lin.sum(-1), 1e-4) >= .8, np.maximum(0, lin[..., 0] - lin[..., 1] - lin[..., 2]), 0)
        g, r = worst(turns(lum, .1, .8)), worst(turns(red, 20 / 320, 9))
        bad = g[7][0] > .25 or r[7][0] > .25
        print(f"{path}: {len(a) / FPS:.1f} s, brightness {lum.reshape(len(a), -1).mean(1).min():.2f}..{lum.reshape(len(a), -1).mean(1).max():.2f};",
              "part of the picture with n turns a second: " + ", ".join(f"{k}+ {g[k][0]:.0%} at {g[k][1]:.1f} s" for k in g), "| red: " + ", ".join(f"{k}+ {r[k][0]:.0%} at {r[k][1]:.1f} s" for k in r), "TOO MUCH" if bad else "fine")


main()
