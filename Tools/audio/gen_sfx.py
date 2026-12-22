"""Generates every sound effect of the game from scratch (no third-party samples).
Run: python3 Tools/audio/gen_sfx.py  -> Assets/Resources/Audio/Sfx/*.wav"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from synth import *

OUT = os.path.join(os.path.dirname(__file__), '../../Assets/Resources/Audio/Sfx')
os.makedirs(OUT, exist_ok=True)
def save(name, x, peak=0.9): write_wav(os.path.join(OUT, name + '.wav'), norm(x, peak))

def boom(sec, low, bright, crackle, seed):
    r = np.random.default_rng(seed); n = int(sec * SR)
    body = r.standard_normal(n)
    # bright noise burst that darkens fast, plus a deep thump
    b1 = lp_fast(body, bright) * env_exp(n, sec * 0.12)
    b2 = lp_fast(body, 300) * env_exp(n, sec * 0.35) * 2.2
    thump = np.sin(sweep(low * 2.2, low * 0.6, n)) * env_exp(n, sec * 0.18) * 1.6
    cr = (r.random(n) < crackle / SR) * r.standard_normal(n) * 3 * env_exp(n, sec * 0.4)
    cr = hp_fast(np.convolve(cr, np.ones(40) / 40, 'same'), 1500)
    x = b1 + b2 + thump + cr
    x[:int(0.004 * SR)] *= np.linspace(0, 1, int(0.004 * SR))
    x = reverb(x, 1.4, 0.18)
    return np.tanh(2.8 * x / np.max(np.abs(x)))  # squash the crackle peaks so the boom is loud

save('explosion_small', boom(1.0, 70, 3500, 400, 1))
save('explosion', boom(1.6, 55, 2600, 600, 2))
save('explosion_big', boom(3.0, 40, 1800, 900, 3))

# rocket launch: rising whoosh with a pop
n = int(0.7 * SR); x = noise(n)
w = lp_fast(x, 2500) * np.sin(np.linspace(0, np.pi, n)) ** 0.7
pop = np.sin(sweep(220, 80, n)) * env_exp(n, 0.05) * 2
save('launch', w + pop, 0.7)

# throw: short whoosh
n = int(0.35 * SR); x = hp_fast(lp_fast(noise(n), 1800), 300) * np.sin(np.linspace(0, np.pi, n)) ** 2
save('throw', x, 0.55)

# bounce / knock
n = int(0.25 * SR); x = (np.sin(sweep(340, 180, n)) + 0.4 * np.sin(sweep(900, 600, n))) * env_exp(n, 0.035) + lp_fast(noise(n), 2000) * env_exp(n, 0.008)
save('bounce', x, 0.6)

# blaster: zappy sweep with buzz and a sizzle tail
n = int(0.6 * SR); ph = sweep(2400, 260, n)
x = (np.sign(np.sin(ph)) * 0.35 + np.sin(ph) + 0.5 * np.sin(ph * 2.01)) * env_exp(n, 0.16)
x += hp_fast(noise(n), 4000) * 0.25 * env_exp(n, 0.25)
save('blaster', reverb(x, 0.8, 0.2), 0.75)

# orbital: rising charge then a heavy zap
n1 = int(0.9 * SR); n2 = int(1.4 * SR)
ch = np.sin(sweep(90, 900, n1)) * np.linspace(0, 1, n1) ** 2 * (1 + 0.5 * np.sin(2 * np.pi * 30 * np.arange(n1) / SR))
ph = sweep(1400, 60, n2)
zap = (np.sign(np.sin(ph)) * 0.5 + np.sin(ph)) * env_exp(n2, 0.4) + lp_fast(noise(n2), 3000) * env_exp(n2, 0.5) * 1.2
save('orbital', reverb(np.concatenate([ch * 0.6, zap]), 1.5, 0.25), 0.85)

# breaks by material
def knocks(count, f0, f1, dec, noise_cut, sec, seed):
    r = np.random.default_rng(seed); n = int(sec * SR); x = np.zeros(n)
    for i in range(count):
        s = int(r.random() ** 1.6 * n * 0.6); m = n - s
        f = r.uniform(f0, f1)
        g = r.uniform(0.4, 1.0)
        x[s:] += g * (np.sin(2 * np.pi * f * np.arange(m) / SR) + 0.3 * np.sin(2 * np.pi * f * 2.7 * np.arange(m) / SR)) * env_exp(m, dec)
        x[s:] += g * lp_fast(r.standard_normal(m), noise_cut) * env_exp(m, dec * 0.5)
    return x
save('break_wood', knocks(7, 160, 420, 0.05, 2500, 0.8, 4), 0.8)
save('break_stone', knocks(10, 60, 180, 0.06, 1200, 1.0, 5) + lp_fast(noise(int(1.0 * SR)), 600) * env_exp(int(1.0 * SR), 0.2), 0.85)
save('break_glass', knocks(22, 2500, 6500, 0.09, 9000, 1.0, 6), 0.6)
r = np.random.default_rng(9); n = int(1.2 * SR); tt = np.arange(n) / SR
metal = sum(np.sin(2 * np.pi * f * tt) * np.exp(-tt / d) for f, d in [(310, .5), (742, .35), (1290, .25), (2133, .15)])
save('break_metal', metal + lp_fast(noise(n), 3000) * env_exp(n, 0.02), 0.6)

# splash
n = int(1.0 * SR); x = lp_fast(noise(n), 1800) * env_exp(n, 0.18)
bub = np.zeros(n)
for i in range(14):
    s = int(r.uniform(0.05, 0.7) * SR); m = int(0.08 * SR)
    if s + m < n: bub[s:s + m] += np.sin(sweep(r.uniform(500, 900), r.uniform(1200, 2000), m)) * env_exp(m, 0.02) * 0.4
save('splash', x + bub, 0.7)

# fire crackle loop (3 s, seamless: crossfaded)
n = int(3.0 * SR); base = lp_fast(noise(n), 900) * 0.35
cr = (r.random(n) < 35 / SR) * r.standard_normal(n) * 4
cr = hp_fast(np.convolve(cr, np.hanning(60), 'same'), 1200)
x = base + cr; f = int(0.3 * SR)
x[:f] = x[:f] * np.linspace(0, 1, f) + x[-f:] * np.linspace(1, 0, f); x = x[:-f]
save('fire_loop', x, 0.5)

# dig: gritty scrape bursts
n = int(0.45 * SR); x = np.zeros(n)
for i in range(5):
    s = int(i * 0.08 * SR); m = int(0.07 * SR)
    x[s:s + m] += lp_fast(noise(m), 2500) * np.hanning(m)
save('dig', x + np.sin(sweep(120, 80, n)) * 0.2 * env_exp(n, 0.2), 0.6)

# jump: cartoon boing
n = int(0.35 * SR); ph = sweep(220, 520, n); vib = 1 + 0.03 * np.sin(2 * np.pi * 18 * np.arange(n) / SR)
save('jump', np.sin(ph * vib) * adsr(n, 0.005, 0.1, 0.5, 0.15), 0.5)

# hurt: squeaky "ouch" (two formants sliding down)
n = int(0.32 * SR); ph = sweep(900, 420, n)
x = (np.sin(ph) + 0.5 * np.sin(ph * 2.5) + 0.25 * np.sign(np.sin(ph))) * adsr(n, 0.01, 0.08, 0.7, 0.12)
save('hurt', lp_fast(x, 3500), 0.55)

# death: descending slide whistle + plop
n = int(1.0 * SR); ph = sweep(1300, 180, n, 'lin')
x = np.sin(ph) * adsr(n, 0.02, 0.1, 0.8, 0.2)
p = int(0.2 * SR); plop = np.sin(sweep(300, 90, p)) * env_exp(p, 0.06)
save('death', np.concatenate([x, plop]), 0.55)

# thunder: long rumble
n = int(4.0 * SR); x = lp_fast(noise(n), 250) * 3 + lp_fast(noise(n), 1500) * env_exp(n, 0.25)
am = 0.6 + 0.4 * lp_fast(np.abs(noise(n)), 4)
save('thunder', x * am * np.minimum(1, np.arange(n) / (0.03 * SR)) * env_exp(n, 1.3), 0.9)

# ui
n = int(0.06 * SR); save('click', np.sin(sweep(1400, 900, n)) * env_exp(n, 0.015), 0.5)
n = int(0.18 * SR); save('pop', np.sin(sweep(400, 900, n)) * env_exp(n, 0.05), 0.5)
n = int(0.05 * SR); save('tick', np.sin(2 * np.pi * 1800 * np.arange(n) / SR) * env_exp(n, 0.01), 0.45)

def tone(freq, sec, kind='bell'):
    n = int(sec * SR); tt = np.arange(n) / SR
    if kind == 'bell': x = np.sin(2 * np.pi * freq * tt) + 0.35 * np.sin(2 * np.pi * freq * 2 * tt) + 0.15 * np.sin(2 * np.pi * freq * 3.01 * tt)
    else: x = np.sign(np.sin(2 * np.pi * freq * tt)) * 0.4 + np.sin(2 * np.pi * freq * tt)
    return x * adsr(n, 0.005, 0.1, 0.5, sec * 0.5)
def seq(notes, kind='bell'):
    parts = [tone(440 * 2 ** ((m - 69) / 12), d, kind) for m, d in notes]
    return reverb(np.concatenate(parts), 1.0, 0.2)
save('turn', seq([(72, .12), (76, .12), (79, .3)]), 0.5)
save('victory', seq([(72, .14), (76, .14), (79, .14), (84, .3), (79, .14), (84, .6)], 'square'), 0.6)
save('select', seq([(79, .07), (84, .12)]), 0.4)

# fuse hiss loop
n = int(1.0 * SR); x = hp_fast(noise(n), 3000) * (0.8 + 0.2 * np.sin(2 * np.pi * 7 * np.arange(n) / SR))
save('fuse', x, 0.3)
print('sfx done', sorted(os.listdir(OUT)))
