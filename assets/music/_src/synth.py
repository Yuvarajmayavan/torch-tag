# Torch Tag music + UI sound synthesis kit (numpy + scipy + ffmpeg). Original instruments, all synthesized.
# Everything renders at 48 kHz (most phones run Web Audio at 48 kHz, so loop points land on whole samples).
import subprocess, numpy as np
from scipy import signal as ss

SR = 48000


def N(sec): return int(round(sec * SR))
def T(n): return np.arange(n) / SR
def mtof(m): return 440.0 * 2 ** ((m - 69) / 12)
def db(v): return 20 * np.log10(max(float(v), 1e-12))
def pk(x): return x / (np.max(np.abs(x)) + 1e-12)


# ---------------- filters ----------------
def _sos(kind, f, order): return ss.butter(order, f, kind, fs=SR, output='sos')
def lp(x, fc, order=2): return ss.sosfilt(_sos('lowpass', min(fc, SR / 2 - 200), order), x, axis=0)
def hp(x, fc, order=2): return ss.sosfilt(_sos('highpass', fc, order), x, axis=0)
def bp(x, lo, hi, order=2): return ss.sosfilt(_sos('bandpass', [lo, min(hi, SR / 2 - 200)], order), x, axis=0)


def _rbj(kind, f0, gdb, q):
    A = 10 ** (gdb / 40); w = 2 * np.pi * f0 / SR; al = np.sin(w) / (2 * q); c = np.cos(w)
    if kind == 'peak':
        b = [1 + al * A, -2 * c, 1 - al * A]; a = [1 + al / A, -2 * c, 1 - al / A]
    elif kind == 'low':
        s = 2 * np.sqrt(A) * al
        b = [A * ((A + 1) - (A - 1) * c + s), 2 * A * ((A - 1) - (A + 1) * c), A * ((A + 1) - (A - 1) * c - s)]
        a = [(A + 1) + (A - 1) * c + s, -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - s]
    else:
        s = 2 * np.sqrt(A) * al
        b = [A * ((A + 1) + (A - 1) * c + s), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - s)]
        a = [(A + 1) - (A - 1) * c + s, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - s]
    return np.array(b) / a[0], np.array(a) / a[0]
def peq(x, f0, gdb, q=1.0): b, a = _rbj('peak', f0, gdb, q); return ss.lfilter(b, a, x, axis=0)
def lshelf(x, f0, gdb, q=.7): b, a = _rbj('low', f0, gdb, q); return ss.lfilter(b, a, x, axis=0)
def hshelf(x, f0, gdb, q=.7): b, a = _rbj('high', f0, gdb, q); return ss.lfilter(b, a, x, axis=0)


def tvlp(x, fc, q=.75, block=64, stages=1):
    """Time-varying resonant low-pass (RBJ biquad, coefficients updated every `block` samples)."""
    n = len(x); fc = np.broadcast_to(np.asarray(fc, float), (n,))
    y = np.asarray(x, float)
    for _ in range(stages):
        out = np.empty(n); zi = np.zeros(2)
        for i in range(0, n, block):
            f = min(max(fc[i], 20.0), SR * .45); w = 2 * np.pi * f / SR; al = np.sin(w) / (2 * q); c = np.cos(w)
            b = np.array([(1 - c) / 2, 1 - c, (1 - c) / 2]) / (1 + al); a = np.array([1, -2 * c / (1 + al), (1 - al) / (1 + al)])
            out[i:i + block], zi = ss.lfilter(b, a, y[i:i + block], zi=zi)
        y = out
    return y


def sat(x, drive=2.0, asym=0.0):
    y = np.tanh(drive * (x + asym * x * x)) / np.tanh(drive)
    return hp(y, 15, 1) if asym else y


# ---------------- oscillators (band-limited) ----------------
def _blep(t, dt):
    y = np.zeros_like(t)
    m = t < dt; x = t[m] / dt[m]; y[m] = x + x - x * x - 1
    m = t > 1 - dt; x = (t[m] - 1) / dt[m]; y[m] = x * x + x + x + 1
    return y


def phase(freq, n, ph0=0.0):
    f = np.broadcast_to(np.asarray(freq, float), (n,)); dt = f / SR
    return (ph0 + np.cumsum(dt) - dt) % 1.0, dt


def saw(freq, n, ph0=None, rng=None):
    ph0 = (rng.uniform() if rng is not None else 0.0) if ph0 is None else ph0
    ph, dt = phase(freq, n, ph0)
    return 2 * ph - 1 - _blep(ph, dt)


def square(freq, n, pw=.5, ph0=0.0):
    ph, dt = phase(freq, n, ph0); ph2 = (ph + pw) % 1.0
    return (2 * ph - 1 - _blep(ph, dt)) - (2 * ph2 - 1 - _blep(ph2, dt))


def sine(freq, n, ph0=0.0):
    f = np.broadcast_to(np.asarray(freq, float), (n,))
    return np.sin(2 * np.pi * (np.cumsum(f) / SR) + ph0)


def adsr(n, a=.01, d=.1, s=.7, r=.2, hold=None):
    """hold = seconds until release starts (default: n - r)."""
    t = T(n); hold = (n / SR - r) if hold is None else hold
    e = np.where(t < a, (t / max(a, 1e-6)) ** 1.5, s + (1 - s) * np.exp(-(t - a) / max(d, 1e-6)))
    rel = t > hold
    if rel.any():
        lvl = e[np.argmax(rel)] if rel.any() else s
        e[rel] = lvl * np.exp(-(t[rel] - hold) / max(r / 4, 1e-6))
    return e


def fadeio(x, a=.002, r=.01):
    n = len(x); na, nr = min(n, N(a)), min(n, N(r))
    w = np.ones(n)
    if na > 1: w[:na] = np.linspace(0, 1, na) ** 2
    if nr > 1: w[-nr:] *= np.linspace(1, 0, nr) ** 2
    return x * (w if x.ndim == 1 else w[:, None])


# ---------------- stereo helpers ----------------
def pan(x, p=0.0):
    a = (p + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], 1) * np.sqrt(2)


def place(buf, sig, t0, gain=1.0, p=0.0):
    """Add sig (mono -> panned, or stereo) into buf at time t0 (seconds; may run past the end: caller folds)."""
    if sig.ndim == 1: sig = pan(sig, p)
    i = N(t0); n = min(len(sig), len(buf) - i)
    if n > 0: buf[i:i + n] += gain * sig[:n]
    return buf


def fold(buf, L):
    """Circular wrap: everything past the loop length lands back at the start (seamless loop by construction)."""
    y = buf[:L].copy(); k = L
    while k < len(buf):
        m = min(L, len(buf) - k); y[:m] += buf[k:k + m]; k += L
    return y


def circ(fn, x):
    """Run a stateful (IIR / dynamics) process on a looped signal in steady state: process x,x,x and keep the middle."""
    L = len(x); y = fn(np.concatenate([x, x, x], 0)); return y[L:2 * L]


def width(x, w=1.3, mono_below=140):
    m = (x[:, 0] + x[:, 1]) / 2; s = (x[:, 0] - x[:, 1]) / 2
    s = hp(s, mono_below, 2) * w
    return np.stack([m + s, m - s], 1)


# ---------------- reverb ----------------
def make_ir(rt60=2.2, length=None, predelay=.02, seed=1, bright=1.0, early=True):
    rng = np.random.default_rng(seed); length = length or min(rt60 * 1.3, 4.0); n = N(length); t = T(n)
    ir = np.zeros((n, 2))
    bands = [(30, 250, 1.15, 1.0), (250, 1200, 1.0, 1.0), (1200, 4000, .72, .7 * bright), (4000, 12000, .45, .45 * bright)]
    for ch in range(2):
        for lo, hi, rk, g in bands:
            x = bp(rng.standard_normal(n), lo, hi, 2) * np.exp(-6.9 * t / (rt60 * rk))
            ir[:, ch] += g * x / (np.sqrt(np.mean(x[:N(.2)] ** 2)) + 1e-9)
    att = np.minimum(1, t / .03) ** 2; ir *= att[:, None]
    if early:
        for d, g in [(.007, .5), (.013, .35), (.019, .3), (.029, .22), (.041, .18), (.053, .12)]:
            for ch in range(2):
                i = N(d * (1 + .13 * ch * rng.uniform(-1, 1)))
                if i < n: ir[i, ch] += g * 40 * (1 if rng.uniform() > .5 else -1)
    ir = np.concatenate([np.zeros((N(predelay), 2)), ir])
    return ir / np.sqrt(np.sum(ir ** 2) / 2)


def reverb(x, ir, wet=.3):
    if x.ndim == 1: x = pan(x)
    y = np.stack([ss.fftconvolve(x[:, c], ir[:, c]) for c in range(2)], 1)
    return y * wet


# ---------------- loudness / peaks ----------------
def lufs(x):
    """ITU-R BS.1770-4 integrated loudness (K-weighted, gated), 48 kHz."""
    if x.ndim == 1: x = x[:, None]
    b1, a1 = [1.53512485958697, -2.69169618940638, 1.19839281085285], [1, -1.69065929318241, .73248077421585]
    b2, a2 = [1, -2, 1], [1, -1.99004745483398, .99007225036621]
    y = ss.lfilter(b2, a2, ss.lfilter(b1, a1, x, axis=0), axis=0)
    blk, hop = N(.4), N(.1); ms = []
    for i in range(0, len(y) - blk, hop): ms.append(np.sum(np.mean(y[i:i + blk] ** 2, 0)))
    ms = np.array(ms); l = -0.691 + 10 * np.log10(ms + 1e-15)
    g = ms[l > -70]
    if not len(g): return -99
    rel = -0.691 + 10 * np.log10(g.mean()) - 10
    g2 = ms[(l > -70) & (l > rel)]
    return -0.691 + 10 * np.log10(g2.mean())


def true_peak(x): return db(np.max(np.abs(ss.resample_poly(x, 4, 1, axis=0))))


def limiter(x, ceiling_db=-1.0, look_ms=2.0, rel_ms=80):
    st = x if x.ndim == 2 else x[:, None]
    c = 10 ** (ceiling_db / 20); L = max(1, N(look_ms / 1000))
    pkv = np.max(np.abs(st), axis=1); req = np.minimum(1.0, c / np.maximum(pkv, 1e-9))
    pad = np.pad(req, (L, L), constant_values=1.0)
    g = np.lib.stride_tricks.sliding_window_view(pad, 2 * L + 1).min(axis=1)
    # release: one-pole up-smoothing (vectorised via a running-min trick is hard; loop in chunks)
    r = 1 - np.exp(-1 / (rel_ms / 1000 * SR)); gs = np.empty_like(g); v = 1.0
    for i in range(len(g)):
        gi = g[i]; v = gi if gi < v else v + (gi - v) * r; gs[i] = v
    k = np.ones(2 * L + 1) / (2 * L + 1)
    gsm = np.convolve(np.pad(gs, (L, L), mode='edge'), k, 'valid')
    y = np.clip(st * gsm[:, None], -c, c)
    return y if x.ndim == 2 else y[:, 0]


def band_split(x):
    """Share of energy (%) in <150 / 150-1k / 1-4k / 4-10k / >10k Hz."""
    m = x.mean(1) if x.ndim == 2 else x
    P = np.abs(np.fft.rfft(m)) ** 2; f = np.fft.rfftfreq(len(m), 1 / SR); tot = P[f > 20].sum()
    return [round(100 * P[(f >= lo) & (f < hi)].sum() / tot, 1) for lo, hi in [(20, 150), (150, 1000), (1000, 4000), (4000, 10000), (10000, 24000)]]


# ---------------- io ----------------
def write_mp3(path, x, kbps=128, sr=SR):
    st = x if x.ndim == 2 else x[:, None]
    data = np.ascontiguousarray(st.astype(np.float32)).tobytes()
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', str(st.shape[1]), '-i', '-',
                    '-ar', str(sr), '-c:a', 'libmp3lame', '-b:a', f'{kbps}k', path], input=data, check=True)


def write_wav(path, x):
    st = x if x.ndim == 2 else x[:, None]
    data = np.ascontiguousarray(st.astype(np.float32)).tobytes()
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', str(st.shape[1]), '-i', '-', path], input=data, check=True)


def load(path, ch=2):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-f', 'f32le', '-ac', str(ch), '-ar', str(SR), '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, dtype=np.float32).astype(np.float64)
    return x.reshape(-1, ch) if ch > 1 else x
