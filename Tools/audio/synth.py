"""Small numpy synthesiser shared by the sound and music generators (all sounds are made from scratch)."""
import numpy as np, wave, subprocess, os

SR = 44100
rng = np.random.default_rng(7)

def t(sec): return np.arange(int(sec * SR)) / SR

def env_exp(n, decay):  # decay in seconds to ~1/e
    return np.exp(-np.arange(n) / SR / decay)

def adsr(n, a=0.005, d=0.05, s=0.6, r=0.1):
    e = np.ones(n) * s
    na, nd, nr = int(a * SR), int(d * SR), int(r * SR)
    na = max(1, min(na, n)); e[:na] = np.linspace(0, 1, na)
    if nd > 0 and na + nd < n: e[na:na + nd] = np.linspace(1, s, nd)
    if nr > 0 and nr < n: e[-nr:] *= np.linspace(1, 0, nr)
    return e

def noise(n): return rng.standard_normal(n)

def lowpass(x, cutoff):
    """One-pole lowpass; cutoff may be an array (sweeps)."""
    c = np.broadcast_to(np.asarray(cutoff, float), x.shape)
    a = 1 - np.exp(-2 * np.pi * c / SR)
    y = np.empty_like(x); acc = 0.0
    # vectorised in blocks where a is constant enough: do it simply in python for short sounds
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc); y[i] = acc
    return y

def lp_fast(x, cutoff):
    """Constant one-pole lowpass via FFT-free recursion using scipy-less trick: repeated moving average."""
    k = max(1, int(SR / (2.2 * cutoff)))
    ker = np.ones(k) / k
    y = np.convolve(x, ker, mode='same')
    return np.convolve(y, ker, mode='same')

def hp_fast(x, cutoff): return x - lp_fast(x, cutoff)

def sweep(f0, f1, n, curve='exp'):
    if curve == 'exp': f = f0 * (f1 / f0) ** np.linspace(0, 1, n)
    else: f = np.linspace(f0, f1, n)
    return 2 * np.pi * np.cumsum(f) / SR

def norm(x, peak=0.9):
    m = np.max(np.abs(x)) + 1e-9
    return x / m * peak

def reverb(x, sec=1.2, wet=0.25, seed=3):
    r = np.random.default_rng(seed)
    n = int(sec * SR)
    ir = r.standard_normal(n) * np.exp(-np.arange(n) / SR / (sec / 5))
    ir = lp_fast(ir, 5000); ir /= np.sqrt(np.sum(ir ** 2))
    m = len(x) + n
    size = 1 << (m - 1).bit_length()
    y = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size)[:m]
    out = np.concatenate([x, np.zeros(n)]) * (1 - wet) + y * wet
    return out

def write_wav(path, x, sr=SR):
    x = np.clip(x, -1, 1)
    if x.ndim == 1: x = x[:, None]
    pcm = (x * 32767).astype('<i2')
    with wave.open(path, 'wb') as w:
        w.setnchannels(pcm.shape[1]); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes(pcm.tobytes())

def write_ogg(path, x, q=5):
    tmp = path + '.tmp.wav'
    write_wav(tmp, x)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', tmp, '-c:a', 'libvorbis', '-q:a', str(q), path], check=True)
    os.remove(tmp)
