"""A tiny score language on top of MIDI and FluidSynth.

part("d3/1 a3/.5 g#3/.5 [d3 f3 a3]/2 r/1") = notes with lengths in beats. A tune is a list of such lines.
Every instrument group (stem) is rendered on its own, then mixed, so drums and brass can be treated differently.
Sound bank: FluidR3 GM by Frank Wen, MIT licence (Debian/Ubuntu package fluid-soundfont-gm)."""
import os, re, struct, subprocess, tempfile
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from synth import SR

BANK = '/usr/share/sounds/sf2/FluidR3_GM.sf2'
TPQ = 480
STEP = {'c': 0, 'd': 2, 'e': 4, 'f': 5, 'g': 7, 'a': 9, 'b': 11}

def pitch(s):
    m = re.fullmatch(r'([a-g])(#|b)?(-?\d)', s)
    if not m: raise ValueError('bad note ' + s)
    return 12 * (int(m[3]) + 1) + STEP[m[1]] + {'#': 1, 'b': -1, None: 0}[m[2]]

def parse(line):
    """-> [(start, length, [pitches], accent)], total beats"""
    out, at = [], 0.0
    for tok in re.findall(r'\[[^\]]*\][^\s]*|\S+', line):
        if tok == '|': continue
        body, ln = tok.rsplit('/', 1)
        acc = 0
        while ln[-1] in '!-': acc += 12 if ln[-1] == '!' else -14; ln = ln[:-1]
        ln = float(ln)
        if body != 'r':
            ps = [pitch(x) for x in body.strip('[]').split()]
            out.append((at, ln, ps, acc))
        at += ln
    return out, at

class Song:
    def __init__(self, bpm, bars, beats=4, seed=1, swing=0.0):
        self.bpm, self.beats_total, self.swing = bpm, bars * beats, swing
        self.beats = beats
        self.rng = np.random.default_rng(seed)
        self.stems = {}          # name -> list of (channel program bank pan events)
    @property
    def seconds(self): return self.beats_total * 60 / self.bpm

    def track(self, stem, program, pan=0, bank=0, drums=False):
        t = {'program': program, 'bank': bank, 'pan': pan, 'drums': drums, 'ev': [], 'cc': []}
        self.stems.setdefault(stem, []).append(t)
        return t

    def swung(self, b):
        """Off-beat eighths come late."""
        if not self.swing: return b
        w, f = divmod(b, 1.0)
        return w + (f * (1 + self.swing) if f <= .5 else .5 * (1 + self.swing) + (f - .5) * (1 - self.swing))

    def play(self, t, bar, line, vel=80, hold=.92, shift=0, loose=.012, times=1):
        notes, total = parse(line)
        for k in range(times):
            for at, ln, ps, acc in notes:
                b = bar * self.beats + at + k * total
                for i, p in enumerate(ps):
                    v = int(np.clip(vel + acc + self.rng.normal(0, 4), 8, 127))
                    s = self.swung(b) + self.rng.normal(0, loose) * self.bpm / 60 + i * .004
                    e = self.swung(b + ln * hold)
                    t['ev'].append((max(0, s), max(s + .03, e), p + shift, v))
        return total

    def drum(self, t, bar, grid, key, vel=90, step=.25, times=1, soft=48, loose=.006):
        """grid: X = accent, x = soft stroke, r = ruff (quick drag into the beat), . = silence"""
        grid = grid.replace(' ', '')
        for k in range(times):
            for i, c in enumerate(grid):
                if c == '.': continue
                b = bar * self.beats + (k * len(grid) + i) * step
                v = vel if c in 'XR' else soft
                hits = [(b, v)]
                if c in 'rR': hits = [(b - .14, v * .5), (b - .07, v * .62), (b, v)]
                for at, w in hits:
                    s = self.swung(at) if at >= 0 else at + self.beats_total
                    s += self.rng.normal(0, loose) * self.bpm / 60
                    t['ev'].append((max(0, s), max(0, s) + .1, key, int(np.clip(w + self.rng.normal(0, 5), 6, 127))))

    def roll(self, t, bar, beat, length, key, v0, v1, rate=.0833):
        n = int(length / rate)
        for i in range(n):
            u = i / max(1, n - 1); b = bar * self.beats + beat + i * rate
            t['ev'].append((b, b + rate * .9, key, int(np.clip(v0 + (v1 - v0) * u + self.rng.normal(0, 4), 6, 127))))

    def swell(self, t, bar, beat, length, c0, c1):
        """Expression pedal."""
        n = max(2, int(length * 6))
        for i in range(n + 1): t['cc'].append((bar * self.beats + beat + length * i / n, 11, int(c0 + (c1 - c0) * i / n)))

    # ---------------- to sound ----------------

    def midi(self, stem, passes):
        tracks = [struct.pack('>4sIHHH', b'MThd', 6, 1, len(self.stems[stem]) + 1, TPQ)]
        def chunk(ev):
            ev.sort(key=lambda e: (e[0], e[1]))
            out, last = b'', 0
            for tick, _, data in ev:
                d = tick - last; last = tick
                v = [d & 127]; d >>= 7
                while d: v.append(d & 127 | 128); d >>= 7
                out += bytes(reversed(v)) + data
            out += b'\x00\xff\x2f\x00'
            return struct.pack('>4sI', b'MTrk', len(out)) + out
        tracks.append(chunk([(0, 0, b'\xff\x51\x03' + struct.pack('>I', int(60e6 / self.bpm))[1:])]))
        ch = 0
        for t in self.stems[stem]:
            if t['drums']: c = 9
            else:
                c = ch; ch += 1
                if ch == 9: ch = 10
                assert c < 16
            ev = [(0, 0, bytes([0xB0 | c, 0, t['bank']])), (0, 1, bytes([0xC0 | c, t['program']])), (0, 2, bytes([0xB0 | c, 10, int(np.clip(64 + t['pan'] * 63, 0, 127))])),
                  (0, 2, bytes([0xB0 | c, 7, 110])), (0, 2, bytes([0xB0 | c, 91, 0])), (0, 2, bytes([0xB0 | c, 93, 0])), (0, 2, bytes([0xB0 | c, 11, 110]))]
            for k in range(passes):
                off = k * self.beats_total
                for s, e, p, v in t['ev']:
                    ev.append((int((s + off) * TPQ), 4, bytes([0x90 | c, p, v]))); ev.append((int((e + off) * TPQ), 3, bytes([0x80 | c, p, 0])))
                for b, n, v in t['cc']: ev.append((int((b + off) * TPQ), 2, bytes([0xB0 | c, n, int(np.clip(v, 0, 127))])))
            tracks.append(chunk(ev))
        return b''.join(tracks)

    def stem(self, name, passes=2, tail=4.0, gain=.7):
        with tempfile.TemporaryDirectory() as d:
            mid, raw = os.path.join(d, 'a.mid'), os.path.join(d, 'a.raw')
            open(mid, 'wb').write(self.midi(name, passes))
            subprocess.run(['fluidsynth', '-ni', '-q', '-R', '0', '-C', '0', '-g', str(gain), '-r', str(SR), '-O', 'float', '-T', 'raw', '-F', raw, BANK, mid], check=True,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            x = np.fromfile(raw, '<f4').reshape(-1, 2).astype(float)
        n = int((passes * self.seconds + tail) * SR)
        y = np.zeros((n, 2)); m = min(n, len(x)); y[:m] = x[:m]
        return y

def band(x, lo=None, hi=None, order=2):
    if lo: x = sosfilt(butter(order, lo, 'highpass', fs=SR, output='sos'), x, axis=0)
    if hi: x = sosfilt(butter(order, hi, 'lowpass', fs=SR, output='sos'), x, axis=0)
    return x

def shelf(x, f, db, high=True):
    """Lifts or lowers everything above (or below) f."""
    part = band(x, lo=f, order=1) if high else band(x, hi=f, order=1)
    return x + part * (10 ** (db / 20) - 1)

_rooms = {}
def room(x, sec=1.8, wet=.2, dark=4200, seed=5, pre=.018):
    """A big empty hall: decaying noise that loses its top as it dies."""
    key = (sec, dark, seed, pre)
    if key not in _rooms:
        r = np.random.default_rng(seed); n = int(sec * 1.4 * SR); t = np.arange(n) / SR
        ir = r.standard_normal((n, 2))
        a = band(ir, 180, dark) * np.exp(-t / (sec / 5.2))[:, None]; b = band(ir, 180, dark * .35) * np.exp(-t / (sec / 3.6))[:, None] * .8
        ir = np.concatenate([np.zeros((int(pre * SR), 2)), a + b]); ir /= np.sqrt((ir ** 2).sum(0))
        _rooms[key] = ir
    ir = _rooms[key]
    w = np.stack([fftconvolve(x[:, c], ir[:, c])[:len(x)] for c in range(2)], 1)
    return x * (1 - wet * .5) + w * wet

def squeeze(x, drive=1.6):
    return np.tanh(x * drive) / np.tanh(drive)

def ride(x, sec=2.5, amount=.5, most=11, loop=True):
    """A slow hand on the fader: lifts the quiet bars so that they are heard on a phone. Goes round the seam of a loop."""
    e = (x ** 2).mean(1); n = len(e); w = int(sec * SR); pad = w * 3
    e = np.pad(e, pad, mode='wrap' if loop else 'reflect')
    f = np.fft.rfftfreq(len(e), 1 / SR); e = np.fft.irfft(np.fft.rfft(e) * np.exp(-(f * sec * 1.4) ** 2), len(e))[pad:pad + n]
    db = 10 * np.log10(np.maximum(e, 1e-9)); ref = np.percentile(db, 75)
    return x * (10 ** (np.clip((ref - db) * amount, -4, most) / 20))[:, None]

def lufs(x):
    """Loudness by ffmpeg."""
    p = subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-af', 'ebur128', '-f', 'null', '-'], input=x.astype('<f4').tobytes(), capture_output=True)
    m = re.findall(r'I:\s+(-?[\d.]+) LUFS', p.stderr.decode())
    return float(m[-1])

def level(x, target=-15.0, peak=.94):
    """To an even loudness; what sticks out is rounded off."""
    for _ in range(3): x = x * 10 ** ((target - lufs(x)) / 20)
    over = np.abs(x).max()
    if over > peak:
        k = .72
        a = np.abs(x); y = np.where(a > k, k + (peak - k) * np.tanh((a - k) / (peak - k)), a)
        x = np.sign(x) * y
    return x
