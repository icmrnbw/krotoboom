"""Composes the two looping music tracks from scratch.
Run: python3 Tools/audio/gen_music.py -> Assets/Resources/Audio/Music/{menu,battle}.ogg"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from synth import *

OUT = os.path.join(os.path.dirname(__file__), '../../Assets/Resources/Audio/Music')
os.makedirs(OUT, exist_ok=True)

def hz(m): return 440.0 * 2 ** ((m - 69) / 12)

def marimba(f, sec):
    n = int(sec * SR); tt = np.arange(n) / SR
    x = np.sin(2 * np.pi * f * tt) * np.exp(-tt / 0.35) + 0.4 * np.sin(2 * np.pi * f * 3.93 * tt) * np.exp(-tt / 0.08) \
        + 0.15 * np.sin(2 * np.pi * f * 9.2 * tt) * np.exp(-tt / 0.03)
    x[:40] *= np.linspace(0, 1, 40)
    return x

def pluck(f, sec):
    n = int(sec * SR); tt = np.arange(n) / SR
    x = sum((0.7 ** k) * np.sin(2 * np.pi * f * (k + 1) * tt) * np.exp(-tt * (3 + 2.5 * k)) for k in range(6))
    x[:30] *= np.linspace(0, 1, 30)
    return x

def bass(f, sec):
    n = int(sec * SR); tt = np.arange(n) / SR
    x = np.sin(2 * np.pi * f * tt) + 0.3 * np.sin(2 * np.pi * 2 * f * tt) + 0.12 * np.sign(np.sin(2 * np.pi * f * tt))
    return x * adsr(n, 0.005, 0.12, 0.6, min(0.08, sec * 0.3))

def lead(f, sec):
    n = int(sec * SR); tt = np.arange(n) / SR
    vib = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * tt) * np.minimum(1, tt / 0.25)
    ph = 2 * np.pi * np.cumsum(f * vib) / SR
    x = np.sign(np.sin(ph)) * 0.25 + np.sin(ph) + 0.3 * np.sin(2 * ph)
    return lp_fast(x, 3200) * adsr(n, 0.01, 0.08, 0.7, min(0.12, sec * 0.4))

def pad(fs, sec):
    n = int(sec * SR); tt = np.arange(n) / SR
    x = sum(np.sin(2 * np.pi * f * d * tt) for f in fs for d in (0.997, 1.003))
    return lp_fast(x, 1500) * adsr(n, 0.3, 0.2, 0.8, 0.4)

def kick(sec=0.35):
    n = int(sec * SR); return np.sin(sweep(150, 45, n)) * env_exp(n, 0.12) * 1.4
def snare(sec=0.25):
    n = int(sec * SR); return (hp_fast(noise(n), 1200) * env_exp(n, 0.06) + np.sin(sweep(260, 180, n)) * env_exp(n, 0.04)) * 0.7
def hat(sec=0.06):
    n = int(sec * SR); return hp_fast(noise(n), 7000) * env_exp(n, 0.015) * 0.35
def clap(sec=0.2):
    n = int(sec * SR); x = hp_fast(noise(n), 1500) * env_exp(n, 0.05)
    return x * 0.6

class Track:
    def __init__(self, bpm, bars):
        self.beat = 60.0 / bpm; self.len = bars * 4 * self.beat
        self.n = int(self.len * SR)
        self.L = np.zeros(self.n + 4 * SR); self.R = np.zeros(self.n + 4 * SR)
    def add(self, x, beat_pos, gain=1.0, pan=0.0):
        s = int(beat_pos * self.beat * SR)
        e = min(len(self.L), s + len(x)); x = x[:e - s] * gain
        self.L[s:e] += x * (1 - max(0, pan)); self.R[s:e] += x * (1 + min(0, pan))
    def render(self, rev_sec=1.6, wet=0.2):
        out = []
        for ch, seed in ((self.L, 1), (self.R, 2)):
            y = reverb(ch, rev_sec, wet, seed)
            # wrap the tail into the start so the loop is seamless
            loop = y[:self.n].copy(); tail = y[self.n:]
            loop[:len(tail)] += tail[:self.n]
            out.append(loop)
        x = np.stack(out, 1)
        return np.tanh(1.3 * x / np.max(np.abs(x))) * 0.85

# Chords as (root midi, quality)
MAJ, MIN = (0, 4, 7), (0, 3, 7)
def chord_notes(root, q): return [root + i for i in q]

def menu():
    tr = Track(100, 16)
    prog = [(60, MAJ), (57, MIN), (65, MAJ), (67, MAJ)] * 4   # C Am F G
    melody = [  # (beat offset within 2 bars, midi, length) — a light, curious tune
        [(0, 76, 1), (1, 79, .5), (1.5, 76, .5), (2, 74, 1), (3, 72, 1), (4, 74, 1.5), (5.5, 76, .5), (6, 72, 2)],
        [(0, 72, 1), (1, 76, .5), (1.5, 77, .5), (2, 79, 1.5), (3.5, 77, .5), (4, 76, 1), (5, 74, 1), (6, 74, 2)],
    ]
    for bar, (root, q) in enumerate(prog):
        b0 = bar * 4
        notes = chord_notes(root, q)
        tr.add(pad([hz(m) for m in notes], 4 * tr.beat), b0, 0.10)
        tr.add(bass(hz(root - 24), 1.4 * tr.beat), b0, 0.5)
        tr.add(bass(hz(root - 24 + 7), 0.9 * tr.beat), b0 + 2, 0.4)
        tr.add(bass(hz(root - 24), 0.9 * tr.beat), b0 + 3, 0.35)
        for k in range(8):  # marimba arpeggio in eighths
            m = notes[[0, 1, 2, 1, 0, 2, 1, 2][k]] + (12 if k in (2, 5) else 0)
            tr.add(marimba(hz(m), 0.6), b0 + k * 0.5, 0.18, pan=-0.3)
        for k in range(4):
            tr.add(hat(), b0 + k + 0.5, 0.6, pan=0.3)
        tr.add(kick(), b0, 0.6); tr.add(kick(), b0 + 2.5, 0.4)
        tr.add(clap(), b0 + 1, 0.35); tr.add(clap(), b0 + 3, 0.35)
    for half in range(8):  # melody plays in bars 4..15
        if half < 2: continue
        phrase = melody[half % 2]
        for off, m, ln in phrase:
            tr.add(pluck(hz(m), ln * tr.beat + 0.3), half * 8 + off, 0.32, pan=0.15)
    return tr.render(1.8, 0.22)

def battle():
    tr = Track(132, 24)
    prog = [(57, MIN), (53, MAJ), (60, MAJ), (55, MAJ)] * 6   # Am F C G
    riff = [(0, 69, .5), (.5, 72, .5), (1, 76, .5), (1.5, 74, .5), (2, 72, .5), (2.5, 69, .5), (3, 71, .5), (3.5, 72, .5)]
    hook = [(0, 81, 1), (1, 79, .5), (1.5, 77, .5), (2, 76, 1), (3, 72, .5), (3.5, 74, .5),
            (4, 76, 1.5), (5.5, 79, .5), (6, 77, 1), (7, 76, 1)]
    for bar, (root, q) in enumerate(prog):
        b0 = bar * 4
        notes = chord_notes(root, q)
        tr.add(pad([hz(m) for m in notes], 4 * tr.beat), b0, 0.07)
        for k in range(8):  # driving bass in eighths with an octave jump
            m = root - 24 + (12 if k % 4 == 3 else 0)
            tr.add(bass(hz(m), 0.45 * tr.beat), b0 + k * 0.5, 0.42)
        for k in range(4): tr.add(kick(), b0 + k, 0.75)
        tr.add(snare(), b0 + 1, 0.7); tr.add(snare(), b0 + 3, 0.7)
        if bar % 4 == 3: tr.add(snare(), b0 + 3.5, 0.5); tr.add(snare(), b0 + 3.75, 0.5)
        for k in range(8): tr.add(hat(), b0 + k * 0.5 + 0.25, 0.8, pan=0.35)
        if 4 <= bar < 12 or bar >= 16:   # marimba riff transposed to the chord
            for off, m, ln in riff:
                tr.add(marimba(hz(m + (root - 57)), 0.5), b0 + off, 0.16, pan=-0.35)
    for half in range(12):
        if half in (2, 3, 4, 5, 8, 9, 10, 11):
            for off, m, ln in hook:
                tr.add(lead(hz(m - (5 if half % 2 else 0)), ln * tr.beat), half * 8 + off, 0.22, pan=0.1)
    return tr.render(1.2, 0.16)

write_ogg(os.path.join(OUT, 'menu.ogg'), menu(), 4)
write_ogg(os.path.join(OUT, 'battle.ogg'), battle(), 4)
print('music done')
