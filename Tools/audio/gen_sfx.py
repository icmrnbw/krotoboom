"""Every sound effect of the game, made from scratch with numpy and scipy (no samples): gritty, dry, a little ugly, like ink on cheap paper.
Run: python3 Tools/audio/gen_sfx.py [name ...] -> Assets/Resources/Audio/Sfx/*.wav (loops: *.ogg).
name_2, name_3 are other takes of the same sound, the game picks one of them at random."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from scipy.signal import butter, sosfilt, sosfiltfilt, lfilter, fftconvolve
from synth import SR, write_wav, write_ogg

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/Audio/Sfx')
os.makedirs(OUT, exist_ok=True)
TAU = 2 * np.pi

# ------------------------------------------------------------------ tools

class R:
    """Random numbers of one sound."""
    def __init__(self, seed): self.g = np.random.default_rng(seed)
    def n(self, sec): return self.g.standard_normal(int(sec * SR))
    def u(self, a, b, size=None): return self.g.uniform(a, b, size)

def T(sec): return np.arange(int(sec * SR)) / SR
def dec(sec, tau, a=.0008):
    t = T(sec); return np.exp(-t / tau) * np.minimum(1, t / a)
def bell(sec, at=.5, w=.22):
    t = np.linspace(0, 1, int(sec * SR)); return np.exp(-((t - at) / w) ** 2)
def swell(sec, a, r):
    n = int(sec * SR); e = np.ones(n); na, nr = max(1, int(a * SR)), max(1, int(r * SR)); e[:na] *= np.linspace(0, 1, na) ** 1.5; e[-nr:] *= np.linspace(1, 0, nr) ** 1.5; return e
def bp(x, lo, hi, o=2): return sosfilt(butter(o, [lo, min(hi, 21000)], 'bandpass', fs=SR, output='sos'), x)
def lp(x, f, o=2): return sosfilt(butter(o, f, 'lowpass', fs=SR, output='sos'), x)
def hp(x, f, o=2): return sosfilt(butter(o, f, 'highpass', fs=SR, output='sos'), x)
def sine(f0, f1, sec, curve=1.0):
    """A glide from f0 to f1; curve < 1 falls fast at first."""
    u = np.linspace(0, 1, int(sec * SR)) ** curve; return np.sin(TAU * np.cumsum(f0 * (f1 / f0) ** u) / SR)
def sat(x, d=2.0): return np.tanh(x * d) / np.tanh(d)
def norm(x, p=.9): return x / (np.abs(x).max() + 1e-9) * p
def put(y, x, at, g=1.0):
    """Mixes x into y from the second `at` on; y grows when needed."""
    i = int(at * SR); n = i + len(x)
    if n > len(y): y = np.concatenate([y, np.zeros(n - len(y))])
    y = y.copy(); y[i:n] += x * g; return y
def mix(*parts):
    y = np.zeros(1)
    for p in parts: y = put(y, *p) if isinstance(p, tuple) else put(y, p, 0)
    return y

def tv(x, fc, q=.8, kind='low', step=64):
    """A filter whose corner moves: fc = array or (from, to[, curve])."""
    n = len(x)
    if isinstance(fc, tuple):
        u = np.linspace(0, 1, n) ** (fc[2] if len(fc) > 2 else 1.0); fc = fc[0] * (fc[1] / fc[0]) ** u
    y = np.empty(n); z = np.zeros(2)
    for i in range(0, n, step):
        w = TAU * min(fc[i], SR * .45) / SR; al = np.sin(w) / (2 * q); c = np.cos(w)
        if kind == 'low': b = [(1 - c) / 2, 1 - c, (1 - c) / 2]
        elif kind == 'high': b = [(1 + c) / 2, -(1 + c), (1 + c) / 2]
        else: b = [al, 0, -al]
        a = [1 + al, -2 * c, 1 - al]
        y[i:i + step], z = lfilter(np.array(b) / a[0], np.array(a) / a[0], x[i:i + step], zi=z)
    return y

def modes(sec, parts, a=.0005):
    """Struck body: (frequency, decay, loudness)."""
    t = T(sec); y = np.zeros(len(t))
    for i, (f, d, g) in enumerate(parts): y += g * np.sin(TAU * f * t + i * 1.7) * np.exp(-t / d)
    return y * np.minimum(1, t / a)

def grains(r, sec, count, lo, hi, tau=.012, at=None, g=1.0, size=.05):
    """Debris: many tiny knocks, each with its own pitch. at(u) maps 0..1 to seconds."""
    y = np.zeros(int((sec + size) * SR) + 8)
    for i in range(int(count)):
        u = r.u(0, 1); s = at(u) if at else u * sec; k = r.u(.2, 1) ** 2 * g
        f = lo * (hi / lo) ** r.u(0, 1); n = int(size * SR); t = np.arange(n) / SR
        x = (np.sin(TAU * f * t + r.u(0, 6)) * .7 + r.g.standard_normal(n) * .5) * np.exp(-t / (tau * r.u(.5, 1.6)))
        j = int(s * SR)
        if j + n < len(y): y[j:j + n] += x * k
    return y

def crackle(r, sec, rate, lo=1500, hi=9000):
    n = int(sec * SR); y = (r.g.random(n) < rate / SR) * r.g.standard_normal(n) * 6
    return bp(np.convolve(y, np.exp(-np.arange(60) / 14.0), 'full')[:n], lo, hi)

def hills(x, gains=((.21, .34, 1500), (.43, .2, 900), (.78, .1, 600)), tail=.5, seed=9):
    """Out of doors: the bang comes back from the hills, darker each time."""
    r = R(seed); y = np.concatenate([x, np.zeros(int((gains[-1][0] + tail) * SR))])
    for at, g, f in gains:
        n = int(.07 * SR); ir = r.g.standard_normal(n) * np.exp(-np.arange(n) / SR / .025); ir /= np.sqrt((ir ** 2).sum())
        y = put(y, lp(fftconvolve(x, ir), f), at, g)
    return y

def room(x, sec=.5, wet=.2, dark=3500, seed=4):
    r = R(seed); n = int(sec * SR); ir = lp(r.g.standard_normal(n), dark) * np.exp(-np.arange(n) / SR / (sec / 5)); ir /= np.sqrt((ir ** 2).sum())
    w = fftconvolve(x, ir); return np.concatenate([x, np.zeros(n - 1)]) * (1 - wet * .4) + w * wet

def cut(x, floor=.0025, fade=.03):
    """Drops the silence at the end."""
    m = np.abs(x).max(); i = np.nonzero(np.abs(x) > m * floor)[0]; x = x[:min(len(x), i[-1] + int(.02 * SR))]
    n = min(int(fade * SR), len(x) // 3); x = x.copy(); x[-n:] *= np.linspace(1, 0, n); return x

def air(x, f=420, db=6):
    """Phone speakers have no bass: everything above f comes forward."""
    return x + hp(x, f, 1) * (10 ** (db / 20) - 1)
def seamless(x, sec, over=.6):
    """Makes a loop: the head is cross-faded with what follows the end."""
    n, m = int(sec * SR), int(over * SR); y = x[:n].copy(); u = np.linspace(0, 1, m)
    y[:m] = x[:m] * np.sqrt(u) + x[n:n + m] * np.sqrt(1 - u); return y

VOWEL = {'a': (760, 1250, 2550, 3500), 'o': (560, 880, 2450, 3300), 'u': (330, 780, 2300, 3200), 'e': (520, 1850, 2550, 3500), 'i': (300, 2250, 2950, 3600), 'y': (420, 1350, 2350, 3300), 'm': (260, 1100, 2100, 3000)}
def voice(r, sec, f0, path, breath=.25, growl=.35, size=1.12, a=.012, rel=.08, rough=.03):
    """A gruff little throat. f0 = [(u, Hz)], path = [(u, vowel)] with u from 0 to 1."""
    n = int(sec * SR); u = np.linspace(0, 1, n)
    f = np.exp(np.interp(u, [p[0] for p in f0], np.log([p[1] for p in f0])))
    slow = lp(r.g.standard_normal(n), 25, 1); f = f * (1 + rough * slow / (slow.std() + 1e-9))
    ph = np.cumsum(f) / SR; p = ph % 1
    g = np.where(p < .42, .5 * (1 - np.cos(np.pi * p / .42)), np.where(p < .58, np.cos(np.pi / 2 * (p - .42) / .16), 0))
    g = g * (1 - growl * (np.floor(ph) % 2)) ; src = np.diff(g, prepend=0) * 12 + r.g.standard_normal(n) * breath * (.25 + g)
    y = np.zeros(n)
    for k, (gain, bw) in enumerate(((1, 110), (.75, 130), (.42, 190), (.25, 260))):
        fc = np.interp(u, [q[0] for q in path], [VOWEL[q[1]][k] * size for q in path])
        y += tv(src, fc, float(fc.mean() / bw), 'band') * gain
    return sat(norm(y), 1.6) * swell(sec, a, rel)

BANK = {}
def sound(*names):
    def reg(f): 
        for i, nm in enumerate(names):
            assert nm not in BANK, nm
            BANK[nm] = (f, i)
        return f
    return reg

# ------------------------------------------------------------------ explosions

def blast(seed, sec, sub, top, body, debris, crack=1.0, drive=3.2, far=1.0):
    r = R(seed)
    snap = hp(r.n(.05), 1800) * dec(.05, .006, .0002) * 2.2 * crack
    main = tv(r.n(sec), (top, 340, .42), .7) * dec(sec, body) * 2.1
    grit = bp(r.n(sec), 450, 3200) * dec(sec, body * 1.15) * (.45 + .55 * np.abs(lp(r.n(sec), 60)) / .08)
    low = sat(sine(sub * 3.4, sub * .8, sec, .3) * dec(sec, body * 1.35), 3.4) * .85
    rum = (lp(r.n(sec), 210) * 1.9 + bp(r.n(sec), 250, 900) * .55) * dec(sec, sec * .3, .03) * (1 + .8 * lp(r.n(sec), 9) / .02)
    y = mix(snap, main, grit * .8, low, rum)
    y = sat(air(sat(norm(y, 1), drive), 500, 5) * .8, 1.6)
    y = put(y, grains(r, sec * .95, debris, 260, 3600, .01, at=lambda u: .09 + sec * .85 * u ** 1.6) * np.linspace(1, .25, int((sec * .95 + .05) * SR) + 8), 0, .34)
    return cut(hills(y, ((.19 * far, .3, 1500), (.41 * far, .17, 850), (.8 * far, .08, 500)), .6, seed))

@sound('explosion_small', 'explosion_small_2')
def _(i): return blast(11 + i, .75, 74 - i * 6, 7000, .11, 26, 1.1, 3.0, .7)
@sound('explosion', 'explosion_2', 'explosion_3')
def _(i): return blast(21 + i, 1.35 + i * .1, 56 - i * 4, 6200, .2 + i * .02, 60, 1.0, 3.4)
@sound('explosion_big', 'explosion_big_2')
def _(i):
    a = blast(31 + i, 2.3, 42 - i * 3, 5200, .38, 120, 1.0, 3.8, 1.25); b = blast(41 + i, 1.4, 62, 7000, .2, 40, .8, 3.0)
    return cut(sat(mix((b, 0, .75), (a, .085, 1)), 1.5))
@sound('thunder')
def _(i):
    r = R(51); y = np.zeros(1)
    for at, g in ((0, 1), (.045, .8), (.11, .9), (.2, .5), (.26, .65), (.4, .3)): y = put(y, bp(r.n(.16), 900, 9000) * dec(.16, .02, .0002), at, g * 1.6)
    s = 3.6; roll = lp(r.n(s), 260) * np.interp(T(s), [0, .06, .3, .7, 1.1, 1.6, 2.2, 3.6], [0, 1, .55, .9, .4, .6, .25, 0]) * 9
    mid = tv(r.n(s), (4200, 240, .3)) * np.interp(T(s), [0, .03, .5, 1.5, 3.6], [0, .9, .35, .12, 0]) * 1.3
    return cut(sat(norm(mix(y, roll, mid), 1), 2.6))
@sound('orbital')
def _(i):
    r = R(61); up = 1.05
    ch = sum(sine(f * .5, f * 2.4, up, 1.8) * g for f, g in ((180, 1), (271, .6), (363, .5), (727, .3))) * swell(up, .7, .02) ** 1.4
    ch = sat(ch * (1 + .5 * np.sin(TAU * np.cumsum(np.linspace(8, 46, len(ch))) / SR)), 2) * .5
    s = 1.5; beam = sat(tv(r.n(s), (9000, 500, .5), 1.2) * .9 + sat(sine(96, 62, s) + sine(144.7, 90, s) * .7, 4) * .8, 2) * swell(s, .004, .9)
    return cut(sat(mix((ch, 0, 1), (beam, up, 1), (blast(62, 2.3, 40, 6000, .4, 110, 1.2, 3.8, 1.2), up, 1.1)), 1.4))

# ------------------------------------------------------------------ guns and launchers

def shot(seed, top, body, sub, sec=.5, crack=1.4, drive=3.4, echo=1.0):
    """Powder: a crack like a torn sheet, a short thick body, the hills answer."""
    r = R(seed)
    y = mix((hp(r.n(.03), 2500) * dec(.03, .0035, .0001), 0, 2.4 * crack), (tv(r.n(sec), (top, 260, .35), .8) * dec(sec, body), 0, 1.6), (sat(sine(sub * 3, sub, sec, .25) * dec(sec, body * 1.1), 2.4), 0, .9),
            (bp(r.n(sec), 700, 2600) * dec(sec, body * 1.8, .002), .004, .35))
    return hills(sat(air(sat(norm(y, 1), drive), 600, 4) * .8, 1.5), ((.13, .26 * echo, 2600), (.29, .17 * echo, 1500), (.52, .1 * echo, 900), (.9, .05 * echo, 600)), .4, seed)

@sound('rifle', 'rifle_2')
def _(i): return cut(shot(71 + i, 9500, .035, 120, .4, 1.7))
@sound('mg', 'mg_2', 'mg_3')
def _(i):
    r = R(81 + i); y = shot(82 + i, 8000, .024, 135 + i * 9, .2, 1.3, 3.6, .45)
    return cut(mix(y, (modes(.05, [(2300 + i * 130, .008, .5), (3900, .005, .4)]), .034, .35)), .004)
@sound('shotgun', 'shotgun_2')
def _(i): return cut(mix((shot(91 + i, 6500, .075, 82, .6, 1.2, 3.8, 1.2), 0, 1), (shot(95 + i, 5200, .06, 95, .5, .9, 3, 0), .012, .7)))
@sound('antitank')
def _(i):
    y = shot(101, 7600, .1, 58, .9, 2, 4.2, 1.7); return cut(sat(mix(y, (modes(1.2, [(410, .28, .5), (977, .2, .4), (1530, .13, .3), (2790, .08, .25)]), .01, .16)), 1.4))
@sound('cannon')
def _(i): return cut(sat(mix((blast(111, 1.0, 66, 4600, .16, 14, .9, 3.6, .9), 0, 1), (modes(.8, [(178, .16, 1), (356, .12, .8), (541, .08, .6)]), .005, .3)), 1.3))
@sound('mortar')
def _(i):
    r = R(121); y = mix((sat(sine(420, 96, .35, .35) * dec(.35, .065), 3), 0, 1), (modes(.5, [(296, .1, 1), (593, .08, .9), (891, .05, .7)]), .002, .8), (bp(r.n(.25), 450, 3400) * dec(.25, .04), 0, 1.7))
    w = sine(900, 1500, .7, .8) * bell(.7, .45, .25) * .05 + bp(r.n(.7), 900, 2600) * bell(.7, .4, .25) * .05
    return cut(hills(mix(sat(norm(y, 1), 2.6), (w, .12, 1)), ((.16, .2, 1100), (.36, .1, 700)), .3))
def rocket(seed, sec, lo, hi, thump, drive=2.2):
    r = R(seed); e = np.interp(T(sec), [0, .02, .12, .35 * sec, sec], [0, 1, .85, .6, 0]) ** 1.2
    jet = tv(r.n(sec), np.interp(T(sec), [0, .1, sec * .5, sec], [lo, hi, hi * .6, lo * .8]), .9) * (1 + .5 * lp(r.n(sec), 70) / .06)
    hiss = hp(r.n(sec), 3200) * .22 * e; pop = sat(sine(thump * 3, thump, .3, .3) * dec(.3, .06), 3)
    return sat(norm(mix((jet * e, 0, 1), hiss, (pop, 0, 1.1), (crackle(r, sec, 130, 900, 6000) * e, 0, .3), (hp(r.n(.03), 2000) * dec(.03, .005, .0002), 0, 1.4)), 1), drive)
@sound('launch', 'launch_2')
def _(i): return cut(hills(rocket(131 + i, .85, 500, 3600, 78), ((.17, .16, 1300), (.38, .09, 800)), .3))
@sound('launch_big')
def _(i): return cut(hills(mix((rocket(141, 1.5, 320, 2300, 48, 3), 0, 1), (rocket(142, .9, 600, 3000, 70), .05, .45)), ((.22, .22, 1000), (.5, .12, 600)), .5))
@sound('katyusha', 'katyusha_2', 'katyusha_3')
def _(i):
    r = R(151 + i); s = .8; f = np.interp(T(s), [0, .16, .5, s], [330, 760 + 60 * i, 560, 300 - 20 * i]) * (1 + .02 * np.sin(TAU * 11 * T(s)))
    saw = (np.cumsum(f) / SR) % 1 * 2 - 1; howl = tv(saw + .5 * r.n(s), f * 2.2, 2.2, 'band') * bell(s, .3, .32) * 1.6
    return cut(sat(mix((rocket(152 + i, .6, 500, 3200, 90), 0, .7), (howl, .02, 1)), 1.8))
@sound('harpoon')
def _(i):
    r = R(161); t = T(.55); tw = sum(np.sin(TAU * 92 * k * t * (1 + .012 * np.exp(-t / .05))) * np.exp(-t / (.2 / k ** .6)) / k for k in range(1, 14)) * (1 + .4 * np.sin(TAU * 27 * t) * np.exp(-t / .12))
    rope = bp(r.n(.6), 1200, 5200) * bell(.6, .35, .28) * (.5 + .5 * np.sign(np.sin(TAU * np.cumsum(np.interp(T(.6), [0, .15, .6], [40, 95, 50])) / SR))) * .3
    return cut(mix((sat(tw * .5, 1.8), 0, .8), (modes(.2, [(610, .03, 1), (1480, .02, .6)]), 0, .5), (tv(r.n(.35), (900, 3600, .6), 1.4, 'band') * bell(.35, .35, .3), .01, 1.1), (rope, .05, 1)))
@sound('blaster')
def _(i):
    r = R(171); s = .5; f = np.interp(T(s), [0, .05, s], [2600, 900, 130]); ph = np.cumsum(f) / SR
    y = sat(np.sin(TAU * ph + 2.4 * np.sin(TAU * ph * 1.51) * np.exp(-T(s) / .12)) * dec(s, .13), 2.8)
    return cut(room(mix((y, 0, 1), (hp(r.n(.12), 1800) * dec(.12, .02), 0, .8), (sat(sine(210, 48, .4, .4) * dec(.4, .09), 2.5), 0, .9)), .5, .22))
@sound('tesla', 'tesla_2')
def _(i):
    r = R(181 + i); s = .75; y = np.zeros(int(s * SR)); t = 0.0
    while t < s - .05:
        n = int(.018 * SR); z = r.g.standard_normal(n) * np.exp(-np.arange(n) / SR / r.u(.0015, .005)) * r.u(.35, 1); j = int(t * SR); y[j:j + n] += z[:len(y[j:j + n])]
        t += r.u(.004, .013) if r.u(0, 1) < .85 else r.u(.03, .07)
    hum = sat(np.sin(TAU * 100 * T(s)) + .6 * np.sin(TAU * 200 * T(s) + 1) + .4 * np.sin(TAU * 300 * T(s)), 5) * .22
    return cut(room(sat(mix((bp(y, 700, 9000), 0, 2.4), (hum, 0, 1), (hp(r.n(.05), 2500) * dec(.05, .008, .0002), 0, 1.6)) * np.interp(np.arange(int(s * SR)) / SR, [0, .5, s], [1, .8, 0]), 2.6), .3, .15))
@sound('flame')
def _(i):
    r = R(191); s = .55; x = tv(r.n(s), np.interp(T(s), [0, .12, .4, s], [700, 2100, 1500, 600]), .8) * (1 + .9 * np.clip(lp(r.n(s), 38) / .05, -1, 1.6))
    return norm(sat(mix((x, 0, 1.4), (lp(r.n(s), 260), 0, 2.6), (crackle(r, s, 160, 1200, 7000), 0, .35)), 1.6) * swell(s, .05, .26), .85)
@sound('foam')
def _(i):
    r = R(201); s = .4; b = np.zeros(int(s * SR))
    for k in range(26): t0 = r.u(0, .3); d = r.u(.015, .045); f = r.u(240, 900); b = put(b, sine(f, f * r.u(1.4, 2.4), d) * np.hanning(int(d * SR)), t0, r.u(.3, 1))
    return norm(mix((b, 0, .8), (bp(r.n(s), 900, 5200) * (1 + .7 * np.clip(lp(r.n(s), 50) / .06, -1, 1.5)) * swell(s, .03, .2), 0, .55), (lp(r.n(s), 300) * swell(s, .02, .2), 0, 1.6)), .8)
@sound('soda')
def _(i):
    r = R(211); s = .45; b = grains(r, s, 90, 1800, 7000, .004, size=.02)
    return norm(mix((hp(r.n(s), 2600) * swell(s, .03, .22), 0, .7), (b, 0, .5), (bp(r.n(s), 500, 1600) * swell(s, .02, .25), 0, .5)), .8)
@sound('whoosh', 'whoosh_2')
def _(i):
    r = R(221 + i); s = .34; return norm(tv(r.n(s), np.interp(T(s), [0, .16, s], [350, 1900 + 300 * i, 420]), 1.6, 'band') * bell(s, .48, .2) + lp(r.n(s), 260) * bell(s, .5, .2) * 1.2, .8)
@sound('throw', 'throw_2')
def _(i):
    r = R(231 + i); s = .28; w = tv(r.n(s), np.interp(T(s), [0, .12, s], [500, 2400, 700]), 1.8, 'band') * bell(s, .42, .2)
    return norm(mix((w, 0, 1), (voice(r, .13, [(0, 165 + 20 * i), (1, 120)], [(0, 'y'), (1, 'u')], .5, .4, rel=.06), 0, .3)), .75)

# ------------------------------------------------------------------ from the sky

@sound('plane')
def _(i):
    r = R(241); s = 4.6; t = T(s); k = 1 + .055 * np.tanh(-(t - 2.1) * 2.2); ph = np.cumsum(82 * k) / SR
    prop = sum(np.sin(TAU * ph * h + h * h) / h ** .75 for h in range(1, 26)); prop = tv(prop, np.interp(t, [0, 2.1, s], [500, 3200, 420]), .8) * (1 + .3 * np.sin(TAU * np.cumsum(27.3 * k) / SR))
    eng = bp(r.n(s), 160, 1500) * (1 + .7 * np.sin(TAU * ph)) * .8
    return cut(norm(sat((prop * .5 + eng) * np.interp(t, [0, .5, 1.6, 2.1, 2.7, 3.7, s], [0, .1, .55, 1, .6, .16, 0]), 1.8), .85), .001, .2)
@sound('howitzer')
def _(i):
    y = np.zeros(1); r = R(251)
    for at, g in ((0, 1), (.23, .75), (.41, .9), (.66, .6)): b = blast(252 + int(at * 100), .8, 56, 2600, .16, 0, .15, 2.6, 1.1); y = put(y, lp(b, 1500), at, g * .8)
    s = 1.5; f = np.interp(T(s), [0, s], [2300, 620]); wh = np.sin(TAU * np.cumsum(f * (1 + .006 * np.sin(TAU * 17 * T(s)))) / SR) * .5 + tv(r.n(s), f, 7, 'band') * 1.5
    return cut(norm(mix((y, 0, 1), (wh * np.interp(T(s), [0, .5, 1.4, s], [0, .35, 1, 0]), .85, .55)), .85))
@sound('crane')
def _(i):
    r = R(261); s = 1.7; t = T(s); f = np.interp(t, [0, .2, 1.4, s], [38, 62, 64, 30]); mot = sat(np.sin(TAU * np.cumsum(f) / SR) + .8 * np.sin(TAU * np.cumsum(f * 2.02) / SR), 5) * swell(s, .1, .25) * .35
    y = mix((lp(mot, 1800) * .8 + bp(mot, 400, 2600) * 1.6 + bp(r.n(s), 300, 1800) * swell(s, .1, .25) * .2, 0, 1))
    for k in range(13): f0 = r.u(1700, 2600); y = put(y, modes(.16, [(f0, .025, 1), (f0 * 1.52, .018, .6), (f0 * 2.31, .012, .5)]), .08 + k * .115 + r.u(-.012, .012), r.u(.2, .45))
    c = .55; cr = tv(sat(np.sin(TAU * np.cumsum(np.interp(T(c), [0, .25, c], [210, 330, 180]) * (1 + .1 * lp(r.n(c), 30) / .05)) / SR), 6), np.interp(T(c), [0, c], [900, 1700]), 4, 'band') * bell(c, .45, .25)
    return cut(norm(mix((y, 0, 1), (cr, .35, .8), (cr[::-1], 1.0, .6)), .8))
@sound('teleport')
def _(i):
    r = R(271); s = .62; y = np.zeros(int(s * SR))
    for k in range(9): f = 300 * 1.37 ** k; y += sine(f, f * 2.6, s, 1.6) * np.sin(TAU * np.interp(T(s), [0, s], [7, 38]) * T(s) + k) * .3
    y = y * swell(s, .5, .02) + tv(r.n(s), (400, 9000, 1.4), 2, 'band') * swell(s, .55, .01)
    e = .7; out = sum(sine(f * 2.4, f, e, .4) * dec(e, .16) for f in (420, 640, 1010)) * .3
    return cut(room(mix((norm(y, .7), 0, 1), (hp(r.n(.05), 1500) * dec(.05, .01, .0003), s, .8), (sat(sine(300, 60, .3, .4) * dec(.3, .07), 2), s, .8), (out, s, .8)), .8, .28))

# ------------------------------------------------------------------ things breaking

@sound('break_glass', 'break_glass_2')
def _(i):
    r = R(281 + i); y = hp(r.n(.12), 2600) * dec(.12, .018, .0003) * 1.1; y = put(y, modes(.05, [(1250, .01, 1)]), 0, .8)
    for k in range(46): f = r.u(2300, 9500); t0 = .75 * r.u(0, 1) ** 2.2; d = r.u(.02, .09); y = put(y, modes(.3, [(f, d, 1), (f * 1.47, d * .6, .5)]), t0, r.u(.05, .4) * (1 - t0 * .8))
    return cut(norm(y, .85))
@sound('break_wood', 'break_wood_2')
def _(i):
    r = R(291 + i); y = np.zeros(1)
    for at, g in ((0, 1), (.03 + .01 * i, .7), (.075, .8), (.13, .45), (.2 + .03 * i, .35)): f = r.u(260, 520); y = put(y, mix((modes(.12, [(f, .02, 1), (f * 2.3, .012, .8), (f * 4.1, .007, .7)]), 0, .9), (bp(r.n(.06), 700, 5200) * dec(.06, .009, .0002), 0, 1)), at, g)
    return cut(norm(sat(mix(y, (grains(r, .5, 30, 700, 3800, .006, at=lambda u: .05 + .45 * u ** 1.5), 0, .4)), 1.8), .85))
@sound('break_stone', 'break_stone_2')
def _(i):
    r = R(301 + i); y = mix((sat(sine(170, 60, .25, .4) * dec(.25, .05), 2.4), 0, 1), (tv(r.n(.35), (4200, 350, .5)) * dec(.35, .05), 0, 1.5), (bp(r.n(.04), 1500, 6500) * dec(.04, .006, .0002), 0, 1))
    return cut(norm(sat(mix(y, (grains(r, .75, 54, 260, 2400, .009, at=lambda u: .04 + .7 * u ** 1.5), 0, .55)), 1.9), .85))
def iron(sec, base, d, seed, bright=1.0):
    r = R(seed); rat = (1, 1.58, 2.24, 2.91, 3.76, 4.93, 6.2, 7.7, 9.4); return modes(sec, [(base * q * r.u(.97, 1.03), d / (1 + k * .45), bright ** k * r.u(.5, 1)) for k, q in enumerate(rat)])
@sound('clang', 'clang_2')
def _(i):
    r = R(311 + i); return cut(norm(mix((iron(1.1, 330 + 85 * i, .26, 312 + i, .95), 0, .5), (hp(r.n(.02), 2500) * dec(.02, .003, .0001), 0, 1), (sat(sine(240, 90, .15, .4) * dec(.15, .03), 2), 0, .8)), .8))
@sound('break_metal', 'break_metal_2')
def _(i):
    r = R(321 + i); s = .5; gr = tv(sat(np.sin(TAU * np.cumsum(np.interp(T(s), [0, .2, s], [140, 260, 95]) * (1 + .16 * lp(r.n(s), 45) / .05)) / SR), 8), np.interp(T(s), [0, .2, s], [900, 2600, 700]), 2.4, 'band') * swell(s, .02, .3)
    return cut(norm(mix((iron(1.0, 210 + 40 * i, .2, 322 + i), 0, .5), (iron(.7, 470, .14, 325 + i), .09, .35), (gr, .03, .6), (hp(r.n(.03), 2000) * dec(.03, .005, .0001), 0, 1)), .85))
@sound('thud', 'thud_2')
def _(i):
    r = R(331 + i); return cut(norm(sat(mix((sat(sine(190 - 20 * i, 58, .4, .35) * dec(.4, .07), 3.2), 0, .9), (tv(r.n(.4), (3400, 420, .4)) * dec(.4, .06), 0, 2), (grains(r, .5, 30, 320, 2100, .01, at=lambda u: .03 + .45 * u ** 1.4), 0, .55)), 1.8), .85))
@sound('bounce', 'bounce_2')
def _(i):
    r = R(341 + i); return cut(norm(mix((modes(.2, [(290 + 40 * i, .03, 1), (690, .016, .6), (1710, .008, .5)]), 0, 1), (lp(r.n(.05), 2500) * dec(.05, .007), 0, .6), (sine(180, 90, .12) * dec(.12, .03), 0, .7)), .7))
@sound('ricochet', 'ricochet_2', 'ricochet_3')
def _(i):
    r = R(351 + i); s = .55; f = np.interp(T(s), [0, .06, s], [3900 - 500 * i, 3300 - 300 * i, 900 + 150 * i]) * (1 + .03 * np.sin(TAU * np.interp(T(s), [0, s], [55, 18]) * T(s)))
    return cut(norm(mix((np.sin(TAU * np.cumsum(f) / SR) * dec(s, .15), 0, .6), (tv(r.n(s), f, 9, 'band') * dec(s, .16), 0, 1.4), (hp(r.n(.02), 3000) * dec(.02, .003, .0001), 0, 1)), .75))
@sound('splash', 'splash_2')
def _(i):
    r = R(361 + i); s = 1.0; y = tv(r.n(s), np.interp(T(s), [0, .08, .35, s], [600, 3600, 1800, 700]), .8) * np.interp(T(s), [0, .015, .12, .4, s], [0, 1, .5, .2, 0]) * 1.6
    for k in range(34): t0 = .12 + .8 * r.u(0, 1) ** 1.3; f = r.u(380, 1500); d = r.u(.02, .06); y = put(y, sine(f, f * r.u(1.5, 2.6), d) * np.hanning(int(d * SR)), t0, r.u(.05, .3) * (1.1 - t0))
    return cut(norm(mix(y, (sat(sine(210, 55, .3, .4) * dec(.3, .06), 2), 0, .9)), .85))
@sound('dig', 'dig_2')
def _(i):
    r = R(371 + i); s = .3; sc = bp(r.n(s), 700, 4200) * bell(s, .35, .2) * (.4 + .6 * np.abs(lp(r.n(s), 90)) / .06); return cut(norm(mix((sc, 0, .8), (sine(170, 80, .12) * dec(.12, .03), .02, .7), (grains(r, .35, 26, 300, 1900, .007, at=lambda u: .1 + .25 * u), 0, .5)), .75))
@sound('hiss')
def _(i):
    r = R(381); s = .6; return norm(mix((hp(r.n(s), 3000) * (1 + .8 * np.clip(lp(r.n(s), 24) / .04, -1, 1.5)), 0, .7), (crackle(r, s, 220, 1800, 9000), 0, .7), (grains(r, s, 30, 300, 900, .01), 0, .3))[:int(s * SR)] * swell(s, .06, .35), .7)
@sound('foam_pop', 'foam_pop_2')
def _(i):
    r = R(391 + i); return cut(norm(mix((sine(230 + 60 * i, 620 + 90 * i, .07) * np.hanning(int(.07 * SR)), 0, 1), (bp(r.n(.12), 500, 2600) * dec(.12, .02), .05, .4), (sine(160, 95, .09) * dec(.09, .03), .05, .6)), .7))

# ------------------------------------------------------------------ moles

@sound('hurt', 'hurt_2', 'hurt_3')
def _(i):
    r = R(401 + i); f, p, s = (([(0, 190), (.25, 245), (1, 120)], [(0, 'a'), (.6, 'a'), (1, 'y')], .34), ([(0, 150), (.3, 190), (1, 95)], [(0, 'o'), (1, 'u')], .36), ([(0, 230), (.2, 300), (1, 150)], [(0, 'a'), (.5, 'e'), (1, 'i')], .3))[i]
    return cut(norm(mix((voice(r, s, f, p, .3, .5), 0, 1), (sine(170, 70, .1) * dec(.1, .025), 0, .5)), .8))
@sound('ouch', 'ouch_2')
def _(i):
    r = R(411 + i); return cut(norm(voice(r, .42, [(0, 170), (.2, 260), (.6, 210), (1, 130)] if i == 0 else [(0, 200), (.15, 150), (.5, 175), (1, 105)], [(0, 'a'), (.45, 'a'), (1, 'i')] if i == 0 else [(0, 'u'), (.5, 'o'), (1, 'm')], .35, .4), .7))
@sound('death', 'death_2')
def _(i):
    r = R(421 + i); s = .95; v = voice(r, s, [(0, 210), (.12, 330 - 40 * i), (.5, 220), (1, 70)], [(0, 'a'), (.45, 'a' if i == 0 else 'o'), (1, 'u')], .35, .55, rel=.35, rough=.05)
    return cut(room(norm(mix((v, 0, 1), (sat(sine(190, 62, .4, .4) * dec(.4, .07), 3), .86, .6), (bp(r.n(.3), 220, 1800) * dec(.3, .05), .86, 1.5)), .85), .5, .15))
@sound('jump', 'jump_2')
def _(i):
    r = R(431 + i); return cut(norm(mix((voice(r, .16, [(0, 150 + 25 * i), (1, 235 + 25 * i)], [(0, 'u'), (1, 'a')], .4, .35, rel=.07), 0, .9), (tv(r.n(.22), (500, 1700), 1.5, 'band') * bell(.22, .4, .22), .02, .6), (lp(r.n(.06), 700) * dec(.06, .012), 0, 1)), .7))
@sound('hop')
def _(i):
    r = R(441); return cut(norm(mix((voice(r, .1, [(0, 140), (1, 190)], [(0, 'm'), (1, 'u')], .5, .3, rel=.05), 0, .7), (lp(r.n(.05), 900) * dec(.05, .01), 0, 1)), .6))
@sound('step', 'step_2', 'step_3')
def _(i):
    r = R(451 + i); return cut(norm(mix((bp(r.n(.07), 320, 1700 + 250 * i) * dec(.07, .012, .002), 0, 1.4), (sine(190 + 14 * i, 105, .06) * dec(.06, .014), 0, .45), (bp(r.n(.09), 1500, 5000) * dec(.09, .014, .006), .012, .4)), .65))
@sound('land', 'land_2')
def _(i):
    r = R(461 + i); return cut(norm(mix((sat(sine(230, 84, .2, .4) * dec(.2, .04), 2.6), 0, .7), (bp(r.n(.16), 260, 2400) * dec(.16, .026, .001), 0, 1.6), (grains(r, .2, 10, 400, 1800, .006, at=lambda u: .03 + .16 * u), 0, .3)), .75))
@sound('snort', 'snort_2')
def _(i):
    r = R(471 + i); s = .3; fl = .55 + .45 * np.sin(TAU * np.cumsum(np.interp(T(s), [0, s], [48 + 8 * i, 26])) / SR); return cut(norm(mix((bp(r.n(s), 380, 2600) * fl * bell(s, .3, .24), 0, 1), (lp(r.n(s), 260) * fl * bell(s, .3, .2), 0, 1.8)), .65))
@sound('cough', 'cough_2')
def _(i):
    r = R(481 + i); c = lambda s, f: mix((voice(r, s, [(0, f), (1, f * .7)], [(0, 'a'), (1, 'y')], 1.3, .5, a=.003, rel=s * .6), 0, 1), (bp(r.n(s), 700, 3200) * dec(s, s * .22, .001), 0, .8))
    return cut(norm(mix((c(.15, 150), 0, 1), (c(.13, 135), .21, .8), (c(.2, 120), .37, .7) if i else (np.zeros(1), 0, 1)), .7))
@sound('crack')
def _(i):
    r = R(491); y = np.zeros(1)
    for at in (0, .055, .09, .16, .21): y = put(y, mix((modes(.03, [(r.u(1300, 2100), .003, 1), (r.u(2900, 4200), .002, .8)]), 0, 1), (sine(300, 160, .02) * dec(.02, .005), 0, .5)), at, r.u(.5, 1))
    return cut(norm(y, .7))
@sound('rat')
def _(i):
    r = R(501); y = np.zeros(1)
    for at, f0, f1, d in ((0, 2300, 3500, .09), (.12, 2700, 3900, .07), (.21, 3300, 2300, .13), (.46, 2500, 3700, .07), (.55, 3500, 2500, .11)):
        f = np.linspace(f0, f1, int(d * SR)) * (1 + .03 * np.sin(TAU * 62 * T(d)[:int(d * SR)])); ph = np.cumsum(f) / SR; y = put(y, (np.sin(TAU * ph) + .4 * np.sin(2 * TAU * ph)) * np.hanning(len(ph)), at, .8)
    return cut(norm(mix(y, (grains(r, .7, 26, 900, 3000, .003, size=.015), 0, .3)), .65))

# ------------------------------------------------------------------ hands, pockets, tools

@sound('match')
def _(i):
    r = R(511); s = .16; return cut(norm(mix((bp(r.n(s), 2200, 8000) * swell(s, .01, .04) * (.4 + .6 * np.abs(lp(r.n(s), 160)) / .08), 0, .8), (tv(r.n(.45), np.interp(T(.45), [0, .08, .45], [1200, 5200, 900]), .8) * np.interp(T(.45), [0, .03, .12, .45], [0, 1, .4, 0]), .13, 1), (crackle(r, .4, 150, 2000, 9000) * np.linspace(1, 0, int(.4 * SR)), .16, .5)), .65))
@sound('flick')
def _(i): t = T(.4); return cut(norm(mix((modes(.4, [(4180, .12, 1), (6890, .07, .5), (9700, .04, .3)]) * (.55 + .45 * np.cos(TAU * 34 * t)), 0, 1), (hp(R(521).n(.01), 3000) * dec(.01, .002, .0001), 0, .8)), .55))
@sound('catch')
def _(i): r = R(531); return cut(norm(mix((lp(r.n(.06), 1500) * dec(.06, .009), 0, 1), (sine(210, 120, .05) * dec(.05, .012), 0, .6), (modes(.1, [(3900, .016, 1), (6100, .01, .6)]), .006, .25)), .6))
@sound('hone', 'hone_2')
def _(i):
    r = R(541 + i); s = .42; f = np.interp(T(s), [0, s], [3000 + 500 * i, 5600] if i == 0 else [5600, 3300]); return cut(norm(mix((tv(r.n(s), f, 5, 'band') * bell(s, .5, .24) * (.6 + .4 * np.abs(lp(r.n(s), 200)) / .1), 0, 1.4), (modes(.6, [(3320, .16, 1), (5240, .11, .7), (7900, .07, .4)]), s * .62, .18)), .6))
@sound('glint')
def _(i): return cut(norm(room(modes(.6, [(3136, .16, 1), (4699, .12, .7), (6272, .09, .5), (9397, .05, .25)], .003), .5, .25, 8000), .5))
def click(r, f, g=1.0): return mix((modes(.05, [(f, .006, 1), (f * 1.83, .004, .8), (f * 3.1, .003, .5)]), 0, 1), (bp(r.n(.02), 1500, 7000) * dec(.02, .003, .0001), 0, .7)) * g
@sound('bolt')
def _(i):
    r = R(551); return cut(norm(mix((click(r, 1150), 0, .8), (bp(r.n(.1), 1500, 6000) * bell(.1, .5, .25), .02, .35), (click(r, 820), .12, 1), (click(r, 1450), .235, .7), (bp(r.n(.08), 1500, 6000) * bell(.08, .5, .25), .245, .3), (click(r, 690), .33, 1), (modes(.12, [(2210, .03, 1), (3470, .02, .6)]), .33, .25)), .75))
@sound('shell', 'shell_2')
def _(i):
    r = R(561 + i); y = np.zeros(1)
    for at, g in ((0, .8), (.13, .55), (.21, .35), (.27, .22), (.31, .12)): f = (2650 + 260 * i) * r.u(.97, 1.03); y = put(y, modes(.2, [(f, .035, 1), (f * 1.72, .025, .7), (f * 2.6, .015, .5)]), at, g)
    return cut(norm(y, .55))
@sound('draw', 'draw_2')
def _(i):
    r = R(571 + i); s = .2; return cut(norm(mix((bp(r.n(s), 700, 4200) * bell(s, .4, .25) * (.5 + .5 * np.abs(lp(r.n(s), 70)) / .05), 0, .6), (click(r, 980 + 140 * i), .13, 1), (modes(.1, [(1890, .02, 1), (3010, .013, .6)]), .13, .3)), .65))
@sound('place')
def _(i): r = R(581); return cut(norm(mix((sat(sine(260, 105, .16, .5) * dec(.16, .03), 2.6), 0, .7), (bp(r.n(.07), 300, 2600) * dec(.07, .013), 0, 1.5), (click(r, 870), .16, .8), (modes(.2, [(1630, .035, 1), (2570, .02, .6)]), .16, .3)), .75))
@sound('beep')
def _(i): t = T(.11); return cut(norm(sat(np.sin(TAU * 1830 * t) + .5 * np.sin(TAU * 3660 * t + 1), 3) * swell(.11, .002, .02), .6))

# ------------------------------------------------------------------ buttons

@sound('click')
def _(i): r = R(591); return cut(norm(mix((click(r, 760), 0, 1), (sine(210, 130, .04) * dec(.04, .009), 0, .7), (click(r, 1300), .038, .35)), .6))
@sound('pop')
def _(i): r = R(601); return cut(norm(mix((bp(r.n(.09), 600, 4200) * bell(.09, .4, .24), 0, .7), (sat(sine(320, 130, .12, .5) * dec(.12, .028), 2), .035, 1), (click(r, 620), .04, .5)), .65))
@sound('select')
def _(i): r = R(611); return cut(norm(mix((click(r, 940), 0, .9), (bp(r.n(.07), 1200, 5200) * bell(.07, .5, .25), .015, .4), (click(r, 640), .085, 1), (sine(170, 85, .09) * dec(.09, .022), .085, .8), (modes(.25, [(1470, .05, 1), (2330, .035, .6)]), .085, .22)), .7))
@sound('tick')
def _(i): r = R(621); return cut(norm(mix((modes(.06, [(1080, .009, 1), (2470, .005, .8)]), 0, 1), (bp(r.n(.01), 2000, 8000) * dec(.01, .002, .0001), 0, .6), (sine(150, 100, .05) * dec(.05, .012), 0, .5)), .7))

# ------------------------------------------------------------------ places

@sound('eruption')
def _(i):
    r = R(671); s = 2.6; up = .95; t = T(s)
    rum = lp(r.n(s), 170) * 10 * np.interp(t, [0, .3, up, up + .1, 1.7, s], [0, .3, .85, 1, .45, 0]) * (1 + .5 * np.sin(TAU * np.cumsum(np.interp(t, [0, up, s], [9, 21, 7])) / SR)) + bp(r.n(s), 220, 900) * .7 * np.interp(t, [0, up, 1.4, s], [0, .8, .4, 0])
    jet = tv(r.n(1.7), (2600, 260, .5), .9) * np.interp(T(1.7), [0, .03, .4, 1.7], [0, 1, .5, 0]) * 1.5
    y = mix((sat(rum, 1.8), 0, .9), (jet, up, .8), (blast(672, 1.7, 40, 4200, .34, 90, .8, 3.6, 1.2), up, 1), (blast(673, .8, 60, 3600, .12, 20, .5, 3), up + .34, .5), (blast(674, .8, 66, 3400, .11, 20, .5, 3), up + .62, .4))
    return cut(sat(norm(y, 1), 1.7), .002, .25)
@sound('meteor', 'meteor_2')
def _(i):
    r = R(681 + i); s = 1.5; t = T(s); f = np.interp(t, [0, s], [1900 - 250 * i, 380])
    roar = tv(r.n(s), f * 1.3, 1.1, 'band') * (1 + .8 * np.clip(lp(r.n(s), 46) / .05, -1, 1.6)) + lp(r.n(s), 240) * 3
    y = mix((roar, 0, 1.2), (np.sin(TAU * np.cumsum(f * (1 + .01 * np.sin(TAU * 23 * t))) / SR), 0, .22), (crackle(r, s, 200, 1600, 9000), 0, .16))
    return cut(norm(sat(norm(y * np.interp(t, [0, .5, 1.2, s], [0, .22, 1, 0]), 1), 2.4), .85))
@sound('flood')
def _(i):
    r = R(691); s = 3.0; t = T(s); e = np.interp(t, [0, .7, 1.2, 1.9, s], [0, .6, 1, .55, 0]) ** 1.2
    y = (tv(r.n(s), np.interp(t, [0, 1.1, s], [380, 2600, 500]), .8) * (1 + .6 * np.clip(lp(r.n(s), 12) / .025, -1, 1.5)) + lp(r.n(s), 230) * 3.6 + hp(r.n(s), 3400) * .13) * e
    for k in range(80): t0 = .25 + 2.4 * r.u(0, 1); f = r.u(240, 1200); d = r.u(.02, .08); y = put(y, sine(f, f * r.u(1.4, 2.4), d) * np.hanning(int(d * SR)), t0, r.u(.05, .3) * np.interp(t0, [0, 1.2, s], [.3, 1, .2]))
    return cut(norm(sat(norm(y, 1), 1.5), .8), .002, .3)
def bubble(r, lo, hi, d): f = r.u(lo, hi); return (sine(f, f * r.u(1.5, 2.6), d, 1.6) * np.hanning(int(d * SR)) + sine(f * .5, f * .8, d) * np.hanning(int(d * SR)) * .5)
@sound('marsh')
def _(i):
    r = R(701); s = 1.9; y = np.zeros(int(s * SR))
    for k in range(22): d = r.u(.05, .13); y = put(y, bubble(r, 90, 330, d), 1.45 * r.u(0, 1) ** .8, r.u(.35, 1))
    gas = hp(r.n(s), 2300) * np.interp(T(s), [0, .4, 1.1, s], [0, .4, 1, 0]) * .22 * (1 + .6 * np.clip(lp(r.n(s), 16) / .03, -1, 1.5))
    return cut(norm(sat(mix((y, 0, 1), (gas, 0, 1), (lp(r.n(s), 200) * bell(s, .5, .3), 0, 1.6)), 1.5), .8))
@sound('firework', 'firework_2', 'firework_3')
def _(i):
    r = R(711 + i); y = lp(blast(712 + i, .7, 84 - 9 * i, 4200, .09, 6, .7, 2.6, 1.2), 2600); s = 1.3
    spark = crackle(r, s, 420, 2400, 11000) * np.interp(T(s), [0, .1, .35, s], [0, .3, 1, 0]) if i != 1 else tv(r.n(s), np.interp(T(s), [0, s], [5200, 2200]), 6, 'band') * np.interp(T(s), [0, .08, .3, s], [0, .8, .5, 0]) * .7
    return cut(norm(mix((norm(y, 1), 0, 1), (norm(spark, 1), .12, .42 if i != 1 else .3)), .85), .003, .1)
@sound('break_ice', 'break_ice_2')
def _(i):
    r = R(721 + i); y = mix((hp(r.n(.05), 2200) * dec(.05, .006, .0002), 0, 1.6), (modes(.4, [(940 + 120 * i, .05, 1), (1610, .04, .8), (2740, .03, .6), (4120, .02, .5)]), 0, .8), (sat(sine(260, 80, .2, .4) * dec(.2, .04), 2.4), 0, .8))
    f = np.interp(T(.5), [0, .05, .5], [3600, 1500, 420 + 90 * i]); y = put(y, np.sin(TAU * np.cumsum(f) / SR) * dec(.5, .07) * .5, .012) # the ice sings
    for k in range(30): g = r.u(1500, 6200); t0 = .05 + .6 * r.u(0, 1) ** 1.8; d = r.u(.012, .035); y = put(y, modes(.12, [(g, d, 1), (g * 1.53, d * .7, .5)]), t0, r.u(.08, .4) * (1 - t0))
    return cut(norm(sat(y, 1.4), .85))
@sound('creak', 'creak_2')
def _(i):
    r = R(731 + i); s = 1.15; t = T(s); f = np.interp(t, [0, .3, .7, s], [[52, 88, 71, 40], [74, 49, 96, 58]][i]) * (1 + .12 * lp(r.n(s), 14) / .02)
    ph = np.cumsum(f) / SR; pulse = np.diff(np.floor(ph), prepend=0) * r.u(.5, 1.2, len(ph)); w = np.convolve(pulse, np.exp(-np.arange(500) / 90.0), 'full')[:len(ph)]
    y = sum(tv(w, np.interp(t, [0, .5, s], [c, c * 1.35, c * .9]), 12, 'band') * g for c, g in ((620, 1), (1180, .8), (2050, .6), (3300, .35)))
    return cut(norm(room(y * bell(s, .5, .24), .5, .2), .75))

# ------------------------------------------------------------------ loops

@sound('fire_loop')
def _(i):
    r = R(631); s = 5.0; m = s + .7; x = lp(r.n(m), 320) * (1 + .7 * lp(r.n(m), 5) / .015) * 2.2 + bp(r.n(m), 500, 2400) * .22 * (1 + .8 * lp(r.n(m), 9) / .02)
    x = x[:int(m * SR)] + crackle(r, m, 16, 900, 7000)[:int(m * SR)] * 1.1 + crackle(r, m, 90, 2500, 9000)[:int(m * SR)] * .28 + grains(r, m, 26, 500, 1900, .006)[:int(m * SR)] * .6
    return norm(sat(seamless(x, s), 1.3), .8)
@sound('fuse')
def _(i):
    r = R(641); s = 2.4; m = s + .7; x = hp(r.n(m), 2600) * .5 * (1 + .7 * np.clip(lp(r.n(m), 20) / .04, -1, 1.5)) + crackle(r, m, 170, 2200, 10000) * .8 + bp(r.n(m), 600, 1600) * .12; return norm(seamless(x, s), .7)
@sound('rain_loop')
def _(i):
    r = R(651); s = 6.0; m = s + .7; n = int(m * SR); x = bp(r.n(m), 900, 8500) * .5 + lp(r.n(m), 500) * .5 + grains(r, m, 900, 1400, 6500, .0025, size=.012)[:n] * .35 + grains(r, m, 90, 400, 1300, .008, size=.04)[:n] * .3; return norm(seamless(x, s), .6)
@sound('wind_loop')
def _(i):
    r = R(661); s = 9.0; t = T(s + .7); w = lambda k, p: np.sin(TAU * k / s * t + p)
    f = 420 * 2 ** (.55 * w(1, 0) + .35 * w(2, 1.3) + .2 * w(5, 2)); a = .55 + .25 * w(1, .4) + .15 * w(3, 2.2) + .1 * w(7, 1)
    return norm(seamless(tv(r.n(s + .7), f, 3.2, 'band') * a * 1.5 + tv(r.n(s + .7), f * 2.3, 6, 'band') * a * .5 + lp(r.n(s + .7), 260) * a * .8, s), .7)

@sound('waves_loop')
def _(i):
    r = R(741); s = 10.0; m = s + .7; t = T(m); n = int(m * SR); w = lambda k, p: np.clip(np.sin(TAU * k / s * t + p), 0, 1) ** 1.6
    a = .25 + .7 * w(2, .3) + .5 * w(3, 2.1); x = tv(r.n(m), 500 + 1500 * a, .8) * a + lp(r.n(m), 260) * 1.6 * (.4 + .4 * a)
    lap = np.zeros(n)
    for k in range(70): t0 = r.u(0, m - .2); d = r.u(.03, .09); f = r.u(260, 900); b = sine(f, f * r.u(1.3, 2.2), d) * np.hanning(int(d * SR)); j = int(t0 * SR); lap[j:j + len(b)] += b[:n - j] * r.u(.1, .5) * a[min(j, n - 1)]
    return norm(seamless(x + lap * .8, s), .6)
@sound('lava_loop')
def _(i):
    r = R(751); s = 7.0; m = s + .7; n = int(m * SR); x = lp(r.n(m), 170) * 2.0 * (1 + .6 * lp(r.n(m), 3) / .012) + bp(r.n(m), 300, 1100) * .3 * (1 + .7 * lp(r.n(m), 5) / .015)
    for k in range(64): d = r.u(.07, .2); b = bubble(r, 90, 330, d); j = int(r.u(0, m - .25) * SR); x[j:j + len(b)] += b[:n - j] * r.u(.5, 1.5); q = int(.05 * SR); j += len(b) - 200; x[j:j + q] += (bp(r.n(.05), 500, 2600) * dec(.05, .009))[:max(0, min(q, n - j))] * r.u(.4, 1.6)
    return norm(sat(seamless(x + crackle(r, m, 12, 900, 6000)[:n] * .5, s), 1.3), .75)

# ------------------------------------------------------------------ acid and oil

@sound('splat', 'splat_2', 'splat_3')
def _(i):
    r = R(801 + i); s = .26; y = tv(r.n(s), (3000 - 500 * i, 420, .5), .9) * dec(s, .03, .0015) * 1.5
    for k in range(5): d = r.u(.03, .07); f = r.u(240, 620); y = put(y, sine(f, f * r.u(1.4, 2.4), d) * np.hanning(int(d * SR)), .015 + .1 * r.u(0, 1), r.u(.2, .6))
    return cut(norm(mix(y, (sat(sine(190 - 20 * i, 70, .1, .5) * dec(.1, .03), 2), 0, .7)), .8))
@sound('gush')
def _(i):
    r = R(811); s = 2.9; t = T(s); press = np.interp(t, [0, .10, .22, 1.7, 2.3, s], [0, .5, 1, .8, .35, 0])
    roar = tv(r.n(s), 500 + 1900 * press, .9) * press * 1.3; spray = bp(r.n(s), 2200, 9000) * press ** 2 * .35 * (1 + .6 * np.clip(lp(r.n(s), 14) / .03, -1, 2))
    deep = sat(lp(r.n(s), 120) * 12 * press, 1.4) * .8; y = mix(roar, spray, deep, (sat(sine(130, 42, .5, .4) * dec(.5, .14), 3), .05, 1.1))
    for k in range(60): at = .15 + 2.3 * r.u(0, 1); d = r.u(.03, .10); f = r.u(120, 520); y = put(y, sine(f, f * r.u(1.3, 2.2), d) * np.hanning(int(d * SR)), at, r.u(.1, .5))
    return cut(sat(air(norm(y, 1), 500, 4) * .8, 1.7))
@sound('ignite', 'ignite_2')
def _(i):
    r = R(821 + i); s = 1.0; t = T(s); e = np.interp(t, [0, .05 + .02 * i, .16, .45, s], [0, 1, .6, .22, 0])
    y = tv(r.n(s), np.interp(t, [0, .06, .3, s], [300, 2600, 900, 400]), .8) * e * 1.8 + crackle(r, s, 60, 900, 7000) * .5 * np.interp(t, [0, .1, .3, s], [0, .3, 1, .1])
    return cut(sat(norm(mix(y, (sat(sine(125 - 14 * i, 48, .5, .5) * dec(.5, .12, .02), 2.4), 0, .9)), 1), 1.8) * .92)

# ------------------------------------------------------------------ above the clouds

@sound('snap', 'snap_2')
def _(i):
    """A steel cable parts: a crack, a deep twang, and the end whips away."""
    r = R(901 + i); s = 1.25; t = T(s); f0 = (74, 61)[i]
    tw = sum(np.sin(TAU * f0 * k * t * (1 + .05 * np.exp(-t / .06)) + k) * np.exp(-t / (.42 / k ** .75)) / k ** .8 for k in range(1, 18)) * (1 + .5 * np.sin(TAU * (19 + 4 * i) * t) * np.exp(-t / .3))
    whip = tv(r.n(.5), np.interp(T(.5), [0, .16, .5], [900, 5200, 700]), 3, 'band') * bell(.5, .36, .2)
    return cut(hills(norm(sat(mix((hp(r.n(.05), 1500) * dec(.05, .006, .0001), 0, 1.7), (sat(sine(240, 70, .2, .4) * dec(.2, .045), 2.5), 0, .8), (tw, .004, .42), (whip, .05, 1.2), (iron(.9, 520 + 90 * i, .16, 902 + i, 1.0), .01, .3)), 1.7), .64), ((.2, .16, 1500), (.44, .08, 900)), .3))
@sound('twang', 'twang_2', 'twang_3')
def _(i):
    """A steel cable is hit: a bright knock, a chirp that falls because the high notes run along it faster, and the whole length of it sings."""
    r = R(931 + i); s = .95; t = T(s); f0 = (152, 136, 171)[i]
    string = sum(np.sin(TAU * f0 * k * np.sqrt(1 + .0022 * k * k) * (t + .010 * np.exp(-t / .05)) + 1.3 * k) * np.exp(-t / (.34 / k ** .4)) / k ** .12 for k in range(1, 24)) * (1 + .45 * np.sin(TAU * (13 + 3 * i) * t + i) * np.exp(-t / .35))
    ping = modes(.5, [(2350 + 260 * i, .11, 1), (3720 + 310 * i, .08, .8), (5480 + 200 * i, .05, .6), (7900, .03, .4)])
    chirp = sum(sine(6200 - 500 * i, 330 + 40 * i, .26, .32) * dec(.26, .07, .001) * g for _, g in ((0, 1),)); echo = sine(4300, 300 + 30 * i, .3, .36) * dec(.3, .08, .004)
    return cut(norm(sat(mix((hp(string, 230, 2) / np.abs(string).max(), .001, .62), (chirp, 0, .55), (echo, .11, .28), (ping, 0, .16), (hp(r.n(.03), 2600) * dec(.03, .004, .0001), 0, .5)), 1.3), .7))
@sound('rattle', 'rattle_2')
def _(i):
    """Something brushes past a chain: the links knock against each other all the way down."""
    r = R(941 + i); y = np.zeros(1); at = 0
    for k in range(11 + 2 * i):
        f = r.u(1500, 3900); y = put(y, modes(.13, [(f, .03, 1), (f * 1.53, .02, .7), (f * 2.41, .012, .5)]) + .5 * hp(r.n(.13), 3500) * dec(.13, .004, .0001), at, .9 ** k * r.u(.5, 1)); at += r.u(.018, .05) * (1 + .05 * k)
    return cut(norm(sat(mix(y, (iron(.3, 640 + 80 * i, .06, 943 + i, .9), 0, .25)), 1.6), .62))
@sound('fray', 'fray_2', 'fray_3')
def _(i):
    """One strand of it gives way: a ping and a groan."""
    r = R(911 + i); s = .5; f = np.interp(T(s), [0, .12, s], [310 + 40 * i, 420 + 50 * i, 250]) * (1 + .09 * np.clip(lp(r.n(s), 36) / .05, -1.5, 1.5))
    gr = tv(sat(np.sin(TAU * np.cumsum(f) / SR), 7), np.interp(T(s), [0, .2, s], [1100, 2500, 900]), 3.2, 'band') * swell(s, .03, .3)
    return cut(norm(mix((modes(.4, [(2100 + 370 * i, .07, 1), (3460 + 500 * i, .05, .7), (5900, .03, .5)]), 0, .7), (hp(r.n(.02), 3000) * dec(.02, .003, .0001), 0, .9), (gr, .02, .5)), .7))
@sound('falling')
def _(i):
    """Somebody goes down through the clouds: a whistle that gets smaller, and very far below a thud."""
    r = R(921); s = 1.7; t = T(s); f = np.interp(t, [0, .12, s], [1250, 1500, 300]) * (1 + .012 * np.sin(TAU * 7 * t))
    w = (np.sin(TAU * np.cumsum(f) / SR) + .25 * np.sin(TAU * np.cumsum(2 * f) / SR) + tv(r.n(s), f, 9, 'band') * .8) * np.interp(t, [0, .1, .5, s], [0, 1, .7, .05])
    th = lp(blast(922, .7, 60, 1500, .12, 10, .2, 2.4, .8), 900)
    return cut(norm(mix((lp(w, 4200), 0, .8), (th, 1.95, .5), (lp(grains(r, .5, 22, 300, 1500, .01), 1400), 2.05, .16)), .5), .002)

# ------------------------------------------------------------------ the great bomb

@sound('siren')
def _(i):
    """Somebody cranks up the old siren: two rotors, a minor third apart, louder and higher until the light comes."""
    r = R(941); s = 1.75; t = T(s); f = np.interp(t, [0, .25, 1.25, s], [92, 210, 560, 610]) * (1 + .004 * np.sin(TAU * 5.3 * t))
    y = np.zeros(len(t))
    for k, g in ((1, 1), (1.2, .85)):
        ph = np.cumsum(f * k) / SR % 1; y += g * np.clip((np.abs(ph * 2 - 1) - .5) * 5, -1, 1)
    y = tv(y + .12 * r.n(s), np.interp(t, [0, 1.2, s], [500, 2600, 2900]), .8) + .4 * tv(y, f * 2.4, 2.4, 'band')
    return cut(norm(hills(sat(y * np.interp(t, [0, .3, 1.2, 1.5, s], [0, .35, 1, .8, 0]) * .8, 1.6), ((.17, .3, 1800), (.41, .2, 1000)), .3), .62))

def ha(r, f0, g):
    """One bark of a giant's laugh."""
    s = .235; v = voice(r, s, [(0, f0 * .92), (.25, f0 * 1.14), (1, f0 * .78)], [(0, 'a'), (.55, 'a'), (1, 'o')], .30, .5, .74, .014, .10, .05)
    h = bp(r.n(.10), 700, 3200) * bell(.10, .5, .3) * .5
    return mix((h, 0, 1), (v, .045, 1)) * g

@sound('nuke')
def _(i):
    """A click, a breath of silence, and then all at once; the wave goes over, and out of the roar somebody huge laughs (its barks fall in with the jaw in NukeView)."""
    r = R(951); at = .11
    ring = np.sin(TAU * 3150 * T(3)) * np.interp(T(3), [0, .01, .12, 3], [0, .10, .05, 0])
    a = blast(952, 4.6, 31, 4200, .62, 190, 1.1, 4.4, 1.7); b = blast(953, 2.4, 47, 6500, .3, 60, 1, 3.6, 1.3); c = blast(954, 1.6, 58, 5200, .2, 30, .6, 3.2)
    s = 5.0; t = T(s); roll = lp(r.n(s), 150) * 12 * np.interp(t, [0, .05, .5, 1.6, 3.2, s], [0, 1, .75, .6, .3, 0]) * (1 + .45 * np.clip(lp(r.n(s), 7) / .02, -1, 1.6))
    w = 1.5; wind = tv(r.n(w), np.interp(T(w), [0, .5, w], [260, 2300, 240]), 1.0, 'band') * bell(w, .36, .2) * 1.8 + hp(r.n(w), 3800) * bell(w, .36, .12) * .10
    boom = sat(norm(mix((a, at, 1), (b, at + .015, .8), (c, at + .42, .5), (sat(roll, 1.5), at, .5), (wind, .42, .5)), 1), 2.1); u = np.arange(len(boom)) / SR
    talk = np.interp(u, [0, .86, 1.02, 3.2, 3.9], [0, 0, 1, 1, 0]); low = lp(boom, 260); boom = low + (boom - low) * (1 - .82 * talk) # the roar steps aside in the pitch of the voice
    laugh = np.zeros(1); beat = np.pi / 11.3
    for k in range(9): laugh = put(laugh, ha(R(960 + k), [104, 110, 104, 98, 92, 87, 81, 76, 70][k], [.8, 1, 1, .97, .92, .86, .78, .68, .56][k]), .385 + beat * (2.5 + k) - .13)
    laugh = room(sat(norm(hp(laugh, 150), 1), 2.0), 1.5, .26, 2600, 955)
    return cut(sat(mix((hp(r.n(.012), 2500) * dec(.012, .002, .0001), 0, .5), (ring, 0, 1), (boom * .95, 0, 1), (norm(laugh, 1), 0, .86)), 1.35), .002, .5)

@sound('sun_out')
def _(i):
    """An old bulb the size of a world: it buzzes, blinks, buzzes, bursts, and the current runs out."""
    r = R(971); s = .56; t = T(s); gate = np.interp(t, [0, .008, .062, .070, .235, .245, .312, .322, .55, .56], [0, 1, 1, .05, .05, 1, 1, .12, .5, 1])
    hum = sat(sum(np.sin(TAU * 100 * k * t + k) / k ** .7 for k in (1, 2, 3, 5, 7, 9)), 3) * .5; arc = bp((r.g.random(len(t)) < 900 / SR) * r.g.standard_normal(len(t)) * 6, 1200, 9000)
    buzz = (hum + arc * .8) * gate
    pop = mix((hp(r.n(.05), 1400) * dec(.05, .008, .0001), 0, 1.7), (sat(sine(300, 52, .45, .35) * dec(.45, .11), 3), 0, 1.3), (modes(.5, [(1870, .05, 1), (2930, .07, .8), (4410, .05, .6), (6120, .03, .4)]), 0, .5), (grains(r, .7, 34, 2200, 7800, .01, at=lambda u: .03 + .6 * u ** 1.6), 0, .5))
    q = 1.9; u = T(q); f = np.interp(u, [0, q], [np.log(620), np.log(24)]); f = np.exp(f); ph = TAU * np.cumsum(f) / SR
    down = (np.sin(ph) + .5 * np.sin(2.01 * ph) + .3 * np.sin(3.02 * ph)) * np.interp(u, [0, .03, 1.3, q], [0, .8, .6, 0]) * (1 + .3 * np.sin(TAU * 13 * u) * np.exp(-u / .7))
    return cut(norm(sat(mix((buzz, 0, .55), (pop, .56, 1), (sat(down, 1.6), .60, .42), (lp(r.n(2.2), 160) * np.interp(T(2.2), [0, .1, 2.2], [0, 1, 0]), .56, 3.2)), 1.5), .88), .002, .15)

@sound('sun_back')
def _(i):
    """A switch as big as a door; it blinks twice, and there is light."""
    r = R(981)
    clunk = mix((hp(r.n(.03), 900) * dec(.03, .005, .0001), 0, 1.4), (modes(.35, [(182, .06, 1), (431, .05, .8), (1240, .025, .6), (2310, .015, .4)]), 0, 1), (sat(sine(210, 60, .2, .4) * dec(.2, .05), 2.4), 0, 1))
    y = mix((clunk, 0, 1))
    for at, d, g in ((.0, .09, .6), (.34, .08, .8), (.72, .9, 1)):
        t = T(d); z = sat(sum(np.sin(TAU * 100 * k * t + k) / k ** .8 for k in (1, 2, 3, 4, 6)), 2.4) * np.interp(t, [0, .01, d * .4, d], [0, 1, .6, 0]); y = put(y, z, at + .02, .4 * g)
        y = put(y, modes(.16, [(3300, .012, 1), (5200, .008, .6)]), at + .02, .4 * g)
    glow = sum(np.sin(TAU * f * T(1.5) * (1 + .002 * np.sin(TAU * 4 * T(1.5)))) * np.exp(-T(1.5) / d) * g for f, d, g in ((523.3, .5, 1), (784, .45, .8), (1046.5, .4, .7), (1568, .3, .35)))
    return cut(norm(mix((y, 0, 1), (glow * np.minimum(1, T(1.5) / .02), .74, .55)), .72), .003, .1)

# ------------------------------------------------------------------ the cyborg

def buzzing(x, f=62, k=.75):
    """A throat with a machine in it: the voice is chopped by a low hum, and there are not enough steps in it."""
    t = np.arange(len(x)) / SR; y = x * (1 - k + k * np.sign(np.sin(TAU * f * t)) * .5 + k * .5); return .7 * y + .5 * np.round(y * 9) / 9
def motor(r, f, load=1.0):
    """An electric motor with worn cogs; f = its speed at every moment."""
    ph = np.cumsum(f) / SR; y = sat(np.sin(TAU * ph) + .7 * np.sin(TAU * ph * 2.01) + .5 * np.sin(TAU * ph * 3.03), 4) * .5
    return tv(y, f * 9 + 300, 1.4, 'band') * 1.4 + tv(np.sin(TAU * ph * 11) * (1 + .6 * np.sin(TAU * ph)), f * 14 + 400, 2, 'band') * .5 + bp(r.n(len(f) / SR + .01)[:len(f)], 1200, 5200) * .12 * load * (1 + np.sin(TAU * ph))
@sound('crate')
def _(i):
    """A steel box as heavy as a safe comes down, hops once, and something in it goes on rattling."""
    r = R(1001); a = mix((sat(sine(175, 44, .45, .35) * dec(.45, .1), 3.2), 0, 1.1), (iron(1.3, 172, .3, 1002, .9), 0, .55), (hp(r.n(.03), 1600) * dec(.03, .004, .0001), 0, 1.2), (tv(r.n(.35), (3200, 380, .4)) * dec(.35, .05), 0, 1.4))
    b = mix((sat(sine(150, 52, .25, .4) * dec(.25, .05), 2.6), 0, .8), (iron(.8, 236, .16, 1003, .95), 0, .5), (lp(r.n(.1), 2400) * dec(.1, .014), 0, 1))
    y = mix((a, 0, 1), (b, .24, .55), (b, .37, .24))
    for k in range(9): y = put(y, iron(.18, r.u(620, 1150), .03, 1010 + k), .42 + .5 * (k / 9) ** 1.2, .26 * (1 - k / 10))
    return cut(hills(sat(norm(y, 1), 1.8) * .9, ((.2, .15, 1300), (.42, .08, 800)), .3))
@sound('found')
def _(i):
    """Horns out of a scrap yard: three short notes and a long one, in minor."""
    r = R(1021); y = np.zeros(1)
    def horn(f, s, g):
        t = T(s); v = f * (1 + .006 * np.sin(TAU * 5.5 * t) * np.minimum(1, t / .25)); ph = TAU * np.cumsum(v) / SR
        x = sum(np.sin(k * ph + .3 * k) / k ** .75 for k in range(1, 16)); return sat(tv(x, np.interp(t, [0, .04, .2, s], [400, 3000, 2100, 700]), 1.1) * swell(s, .012, min(.2, s * .4)), 2.2) * g
    for at, s, fs, g in ((0, .11, (146.8, 220), .8), (.13, .11, (146.8, 220), .8), (.26, .13, (174.6, 261.6), .9), (.42, .95, (220, 293.7, 440, 349.2), 1)):
        for k, f in enumerate(fs): y = put(y, horn(f * (1 + .004 * (k - 1)), s, g / len(fs) ** .6), at)
        y = put(y, mix((modes(.3, [(196, .05, 1), (418, .035, .7), (890, .02, .5)]), 0, .9), (hp(r.n(.03), 1500) * dec(.03, .005, .0001), 0, .7)), at, .8 * g)
    return cut(norm(room(sat(y, 1.4), .6, .2), .8), .002, .12)
@sound('boot')
def _(i):
    """While his parts fall into place something in him loads up; at 1.75 s the lamp comes on, he hums, blinks and tries the drill (see MoleRig.LampAt)."""
    r = R(1031); on = 1.75; t = T(on); f = np.exp(np.interp(t, [0, on], [np.log(170), np.log(2100)]))
    load = (np.sin(TAU * np.cumsum(f) / SR) + .5 * np.sin(TAU * np.cumsum(f * 1.507) / SR)) * np.interp(t, [0, .5, on - .03, on], [0, .16, .5, 0]) + tv(r.n(on), f * 2, 5, 'band') * np.interp(t, [0, on], [0, .5])
    chunk = mix((hp(r.n(.04), 900) * dec(.04, .006, .0001), 0, 1.5), (modes(.4, [(148, .07, 1), (392, .05, .8), (1180, .025, .6), (2250, .015, .4)]), 0, 1.1), (sat(sine(240, 52, .3, .4) * dec(.3, .07), 2.8), 0, 1.2))
    h = 1.5; u = T(h); hum = sat(sum(np.sin(TAU * q * u * k + k) / k ** .8 for q in (55, 82.4) for k in (1, 2, 3, 5, 7)), 2.6) * np.interp(u, [0, .03, .5, 1.1, h], [0, 1, .55, .4, 0]) * .5
    d = .95; m = motor(r, np.interp(T(d), [0, .16, .55, d], [50, 210, 225, 60])) * swell(d, .05, .3)
    y = mix((load, 0, .55), (chunk, on, 1), (hum, on + .02, .8), (m, on + .33, .55))
    for at, a, b in ((.12, 740, 1110), (.24, 990, 990), (.31, 1480, 1480)): y = put(y, sat(np.sin(TAU * np.cumsum(np.linspace(a, b, int(.075 * SR))) / SR), 4) * swell(.075, .003, .02), on + at, .26)
    y = put(y, hp(r.n(.4), 2400) * np.interp(T(.4), [0, .02, .4], [0, 1, 0]) ** 1.6, on + 1.12, .3)
    return cut(norm(sat(y, 1.5), .84), .002, .1)
@sound('clank', 'clank_2', 'clank_3')
def _(i):
    r = R(1041 + i); return cut(norm(mix((iron(.45, 430 + 130 * i, .075, 1042 + i, .92), 0, .7), (hp(r.n(.015), 2200) * dec(.015, .002, .0001), 0, 1), (sat(sine(260 - 20 * i, 110, .09, .5) * dec(.09, .02), 2), 0, .7)), .75))
@sound('drill')
def _(i):
    r = R(1051); s = .85; return cut(norm(motor(r, np.interp(T(s), [0, .16, .5, s], [55, 235, 250, 70])) * swell(s, .05, .3), .62), .003, .1)
@sound('short')
def _(i):
    """Something in him touches something it should not."""
    r = R(1061); s = .62; t = T(s); gate = np.interp(t, [0, .004, .07, .08, .13, .135, .24, .25, .3, .305, .5, s], [0, 1, 1, .05, .05, .9, .8, .05, .05, .7, .3, 0])
    hum = sat(sum(np.sin(TAU * 100 * k * t * (1 + .01 * np.sin(TAU * 31 * t)) + k) / k ** .6 for k in (1, 2, 3, 5, 7, 9, 11)), 3.5) * .5; arc = bp((r.g.random(len(t)) < 1300 / SR) * r.g.standard_normal(len(t)) * 6, 1300, 9500)
    return cut(norm(sat(mix((hum + arc) * gate, (hp(r.n(.03), 1600) * dec(.03, .004, .0001), 0, 1.4), (hp(r.n(.03), 1600) * dec(.03, .004, .0001), .132, 1)), 1.7), .74))
@sound('blip', 'blip_2', 'blip_3')
def _(i):
    """What he has to say."""
    a = ((720, 1080, .07), (1080, 1080, .05)), ((1240, 830, .08), (620, 700, .07)), ((930, 930, .045), (930, 930, .045), (1390, 1240, .08)); y = np.zeros(1); at = 0
    for f0, f1, d in a[i]:
        t = T(d); x = sat(np.sin(TAU * np.cumsum(np.linspace(f0, f1, len(t))) / SR + 1.6 * np.sin(TAU * 62 * t)), 3) * swell(d, .003, .015); y = put(y, .6 * x + .4 * np.round(x * 3) / 3, at); at += d + .018
    return cut(norm(tv(y, (3600, 2600)), .5))
@sound('steam')
def _(i):
    r = R(1071); s = .55; e = np.interp(T(s), [0, .015, .1, s], [0, 1, .7, 0]) ** 1.5; f = np.interp(T(s), [0, .1, s], [2600, 3300, 2300])
    return cut(norm((hp(r.n(s), 1900) * .8 + tv(r.n(s), f, 7, 'band') * .9) * e, .6))
@sound('iron_hurt', 'iron_hurt_2')
def _(i):
    r = R(1081 + i); v = buzzing(voice(r, .36, [(0, 140 - 15 * i), (.25, 190), (1, 88)], [(0, 'o'), (.5, 'a'), (1, 'u')], .3, .6), 58 + 9 * i)
    return cut(norm(mix((iron(.8, 205 + 45 * i, .15, 1082 + i, .9), 0, .6), (hp(r.n(.02), 1900) * dec(.02, .003, .0001), 0, .8), (sat(sine(210, 70, .16, .4) * dec(.16, .035), 2.4), 0, .8), (v, .03, .55)), .82))
@sound('iron_death')
def _(i):
    """The current runs out of him in the middle of a word, and all of him comes down in a heap."""
    r = R(1091); s = 1.25; t = T(s); fall = np.exp(-t / .55); v = voice(r, s, [(0, 170), (.12, 240), (.45, 120), (1, 34)], [(0, 'a'), (.4, 'o'), (1, 'u')], .3, .6, rel=.4, rough=.04); v = buzzing(v, 60) * np.interp(t, [0, 1.0, s], [1, .7, 0])
    whine = np.sin(TAU * np.cumsum(1500 * fall ** 1.6 + 40) / SR) * np.interp(t, [0, .05, .9, s], [0, .35, .2, 0]); y = mix((v, 0, .8), (whine, 0, .5))
    for k in range(13): y = put(y, iron(.5, r.u(170, 760), r.u(.04, .13), 1100 + k, .92), .62 + .95 * (k / 13) ** 1.3, r.u(.25, .75) * (1 - k / 17))
    y = put(y, sat(sine(190, 50, .35, .4) * dec(.35, .07), 2.6), .66, .9); y = put(y, modes(.5, [(2650, .07, 1), (4560, .05, .7)]) * .5, 1.86, .4)
    return cut(norm(sat(y, 1.5), .86), .002, .1)

# ------------------------------------------------------------------ what they say to each other

THROAT = dict(low=(88, .94, .62, .22), mid=(128, 1.06, .46, .26), high=(232, 1.3, .24, .36))     # Hz, size, growl, breath
WORDS = (   # consonant, vowel, vowel, seconds, pitch
    (('g', 'u', 'a', .13, 1.1), ('r', 'a', 'o', .19, .88)), (('b', 'o', 'u', .11, .95), ('b', 'a', 'a', .1, 1.16), ('m', 'u', 'o', .15, .84)),
    (('d', 'y', 'a', .12, 1.2), ('g', 'o', 'u', .2, .86)), (('m', 'e', 'a', .13, .92), ('k', 'a', 'y', .16, 1.12)),
    (('b', 'a', 'e', .24, 1.3), ('g', 'a', 'u', .16, .95)), (('r', 'a', 'a', .3, 1.22), ('d', 'o', 'u', .1, .84)))
def mumble(r, word, who, loud):
    """Words of no language, half growl and half grumble."""
    f, size, growl, breath = THROAT[who]; y = np.zeros(1); at = .02; f *= 1.28 if loud else 1; breath += .1 * loud
    for c, a, b, d, p in word:
        d *= {'low': 1.12, 'mid': 1, 'high': .84}[who]; q = f * p * r.u(.95, 1.05); lips = 'm' if c in 'mb' else 'u' if c in 'gr' else 'i'
        v = voice(r, d, [(0, q * .88), (.28, q * 1.1), (1, q * .8)], [(0, lips), (.34 if c in 'mr' else .16, a), (1, b)], breath, min(.8, growl + .12 * loud), size, .02 if c in 'mr' else .006, d * .34, .04)
        if c == 'r': v = v * (1 - .6 * np.clip(1 - np.linspace(0, 2.2, len(v)), 0, 1) * (np.sin(TAU * 27 * T(len(v) / SR)[:len(v)]) > 0))
        if c == 'b': y = put(y, lp(r.n(.035), 800) * dec(.035, .009, .0005), at - .006, 2.0)
        if c in 'gk': y = put(y, bp(r.n(.04), 800 * size, 2300 * size) * dec(.04, .011, .0005), at - .012, 1.3)
        if c == 'd': y = put(y, bp(r.n(.03), 2300, 5200) * dec(.03, .007, .0003), at - .008, .7)
        y = put(y, v, at, 1); at += d * .9 + .008
    return cut(norm(sat(y, 1.7 if loud else 1.2), .74 if loud else .6))
for _k, _w in enumerate(THROAT):
    sound(*[f'talk_{_w}' + ('' if _i == 0 else f'_{_i + 1}') for _i in range(4)])(lambda i, k=_k, w=_w: mumble(R(1201 + 20 * k + i), WORDS[i], w, 0))
    sound(f'shout_{_w}', f'shout_{_w}_2')(lambda i, k=_k, w=_w: mumble(R(1211 + 20 * k + i), WORDS[4 + i], w, 1))
@sound('cloud', 'cloud_2')
def _(i):
    """A cloud jumps out of somebody's mouth."""
    r = R(1271 + i); return cut(norm(mix((sine(420 + 90 * i, 980 + 160 * i, .07, .5) * swell(.07, .004, .035), 0, 1), (bp(r.n(.05), 700, 3000) * dec(.05, .008, .001), 0, .5)), .5))

# ------------------------------------------------------------------ the grappling hook, the club and the keg

def teeth(r, rate, lo, hi, q=.15):
    """A drum that runs over its ratchet, `rate` teeth a second (an array)."""
    ph = np.cumsum(rate) / SR; n = len(ph); tick = np.exp(-(ph % 1) / q)
    return bp(r.g.standard_normal(n), 900, 5600) * tick * 1.2 + tv(sat(np.sin(TAU * ph * 5), 4), (lo, hi), 2.2, 'band') * tick * .5
@sound('hook_shot', 'hook_shot_2')
def _(i):
    """Compressed air throws a heavy iron, and the cable runs off the drum after it."""
    r = R(1281 + i); s = 1.1; run = teeth(r, np.interp(T(s), [0, .12, .5, s], [48, 88 + 6 * i, 70, 34]), 800, 1500) * np.interp(T(s), [0, .06, .4, s], [0, 1, .7, 0])
    y = mix((sat(sine(330, 62, .35, .35) * dec(.35, .07), 3), 0, 1), (tv(r.n(.4), (5600, 480, .4), .8) * dec(.4, .075), 0, 1.9), (hp(r.n(.03), 2200) * dec(.03, .005, .0001), 0, 1.3),
            (modes(.5, [(212, .1, 1), (431, .08, .8), (655 + 30 * i, .055, .7), (1190, .03, .4)]), .002, .55))
    whip = tv(r.n(s), np.interp(T(s), [0, .25, s], [700, 2700, 1200]), 2.4, 'band') * bell(s, .28, .26)
    return cut(hills(sat(mix((norm(air(sat(norm(y, 1), 2.6), 500, 4), .9), 0, 1), (norm(run, .34), .03, 1), (norm(whip, .3), .04, 1)), 1.3), ((.17, .12, 1300), (.36, .07, 800)), .25, 1281 + i))
@sound('hook_bite', 'hook_bite_2')
def _(i):
    """Forged claws go into masonry."""
    r = R(1291 + i)
    y = mix((sat(sine(260, 62, .3, .35) * dec(.3, .06), 3), 0, 1), (tv(r.n(.3), (6400, 420, .42)) * dec(.3, .045), 0, 1.9), (hp(r.n(.02), 2400) * dec(.02, .003, .0001), 0, 1.5), (iron(.9, 262 + 40 * i, .2, 1292 + i, .92), .004, .55),
            (iron(.5, 690 + 60 * i, .09, 1295 + i, .95), .035, .4), (grains(r, .6, 36, 320, 2600, .008, at=lambda u: .05 + .5 * u ** 1.5), 0, .5))
    return cut(norm(sat(norm(y, 1), 1.9), .9))
@sound('winch')
def _(i):
    """The ratchet pulls the cable taut, and it sings."""
    r = R(1301); y = np.zeros(1); at = 0
    for k in range(9): y = put(y, mix((modes(.07, [(820 + 26 * k, .012, 1), (2140, .007, .8), (3900, .004, .5)]), 0, 1), (bp(r.n(.03), 900, 5200) * dec(.03, .005, .0002), 0, .8)), at, .5 + .06 * k); at += .042 + .006 * k
    s = 1.1; ph = np.cumsum(np.interp(T(s), [0, .35, s], [74, 118, 121])) / SR; sing = sum(np.sin(TAU * ph * k * (1 + .0004 * k * k)) / k ** .7 for k in range(1, 18)) * np.interp(T(s), [0, .28, .4, .6, s], [0, .2, 1, .3, 0])
    c = .5; creak = tv(sat(np.sin(TAU * np.cumsum(np.interp(T(c), [0, c], [130, 240]) * (1 + .12 * lp(r.n(c), 40) / .05)) / SR), 7), (700, 1900), 3, 'band') * bell(c, .6, .24)
    return cut(norm(sat(mix((norm(y, .8), 0, 1), (norm(air(sing, 400, 5), .62), .1, 1), (norm(creak, .45), .12, 1)), 1.4), .8))
@sound('reel')
def _(i):
    """The hook comes home with nothing and locks into its pipe."""
    r = R(1311); s = .46; y = teeth(r, np.interp(T(s), [0, .15, s], [46, 92, 124]), 800, 2200, .14) * swell(s, .04, .05)
    lock = mix((iron(.35, 420, .07, 1312, .9), 0, .6), (sine(240, 110, .08) * dec(.08, .02), 0, .8), (bp(r.n(.03), 900, 5200) * dec(.03, .005, .0002), 0, .9))
    return cut(norm(mix((norm(y, .5), 0, 1), (norm(lock, .9), s - .02, 1)), .75))
@sound('wire_step', 'wire_step_2', 'wire_step_3')
def _(i):
    """A boot on a taut cable: it creaks and hums a little."""
    r = R(1321 + i); s = .16 + .02 * i; f = np.interp(T(s), [0, s * .6, s], [300 - 30 * i, 430 + 40 * i, 340]) * (1 + .08 * lp(r.n(s), 45) / .05)
    cr = tv(sat(np.sin(TAU * np.cumsum(f) / SR), 6), (1100 + 150 * i, 1900), 4, 'band') * bell(s, .45, .25); ping = modes(.3, [(233 + 18 * i, .06, 1), (470 + 36 * i, .05, .8), (948, .03, .5), (1910, .016, .3)])
    return cut(norm(mix((norm(cr, .6), .012, 1), (norm(ping, .5), 0, 1), (lp(r.n(.03), 2200) * dec(.03, .006), 0, .5)), .55))
@sound('keg_bat', 'keg_bat_2')
def _(i):
    """A club against a full barrel: hollow, wooden, and off it goes."""
    r = R(1331 + i); k = 1 + .09 * i; s = .4
    y = mix((modes(.5, [(148 * k, .09, 1), (262 * k, .075, 1), (418 * k, .055, 1), (690 * k, .032, .8), (1240 * k, .018, .6)]), 0, 1), (sat(sine(420, 84, .2, .35) * dec(.2, .045), 3), 0, .9), (bp(r.n(.05), 900, 6500) * dec(.05, .007, .0002), 0, 1.5),
            (iron(.4, 540, .06, 1332 + i, .9), .003, .2), (grains(r, .4, 22, 500, 3000, .006, at=lambda u: .05 + .33 * u), 0, .3))
    off = tv(r.n(s), np.interp(T(s), [0, .14, s], [500, 2100, 600]), 1.8, 'band') * bell(s, .4, .22)
    return cut(norm(mix((norm(sat(norm(y, 1), 2.2), .9), 0, 1), (norm(off, .32), .05, 1)), .9))

LONG = {'fire_loop', 'rain_loop', 'wind_loop', 'waves_loop', 'lava_loop'}
def write(name):
    f, i = BANK[name]; x = np.asarray(f(i), float); assert np.isfinite(x).all(), name
    x = x - x.mean(); p = np.abs(x).max(); x = x * (.92 / p) if p > .92 else x
    for e in ('wav', 'ogg'):
        q = os.path.join(OUT, f'{name}.{e}')
        if os.path.exists(q) and (e == 'ogg') != (name in LONG): os.remove(q); (os.path.exists(q + '.meta') and os.remove(q + '.meta'))
    (write_ogg(os.path.join(OUT, name + '.ogg'), x, 5) if name in LONG else write_wav(os.path.join(OUT, name + '.wav'), x))
    return name, len(x) / SR

if __name__ == '__main__':
    from concurrent.futures import ProcessPoolExecutor
    names = sys.argv[1:] or list(BANK)
    with ProcessPoolExecutor(4) as ex:
        for n, s in ex.map(write, names, chunksize=1): print(f'{n} {s:.2f}', end='  ')
    print()
