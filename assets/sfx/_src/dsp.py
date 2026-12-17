# Offline DSP helpers for Torch Tag sound design (numpy + scipy). All signals float64, SR 44100.
import subprocess, numpy as np
from scipy import signal as ss

SR = 44100


def N(sec): return int(round(sec * SR))
def T(n): return np.arange(n) / SR


def _sos(kind, f, order):
    return ss.butter(order, f, kind, fs=SR, output='sos')
def lp(x, fc, order=2): return ss.sosfilt(_sos('lowpass', min(fc, SR / 2 - 100), order), x, axis=0)
def hp(x, fc, order=2): return ss.sosfilt(_sos('highpass', fc, order), x, axis=0)
def bp(x, lo, hi, order=2): return ss.sosfilt(_sos('bandpass', [lo, min(hi, SR / 2 - 100)], order), x, axis=0)


def _rbj(kind, f0, db, q):
    A = 10 ** (db / 40); w = 2 * np.pi * f0 / SR; al = np.sin(w) / (2 * q); c = np.cos(w)
    if kind == 'peak':
        b = [1 + al * A, -2 * c, 1 - al * A]; a = [1 + al / A, -2 * c, 1 - al / A]
    elif kind == 'low':
        sA = 2 * np.sqrt(A) * al
        b = [A * ((A + 1) - (A - 1) * c + sA), 2 * A * ((A - 1) - (A + 1) * c), A * ((A + 1) - (A - 1) * c - sA)]
        a = [(A + 1) + (A - 1) * c + sA, -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - sA]
    else:  # high shelf
        sA = 2 * np.sqrt(A) * al
        b = [A * ((A + 1) + (A - 1) * c + sA), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - sA)]
        a = [(A + 1) - (A - 1) * c + sA, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - sA]
    return np.array(b) / a[0], np.array(a) / a[0]
def peq(x, f0, db, q=1.0): b, a = _rbj('peak', f0, db, q); return ss.lfilter(b, a, x, axis=0)
def lshelf(x, f0, db, q=.7): b, a = _rbj('low', f0, db, q); return ss.lfilter(b, a, x, axis=0)
def hshelf(x, f0, db, q=.7): b, a = _rbj('high', f0, db, q); return ss.lfilter(b, a, x, axis=0)


def sat(x, drive=2.0, asym=0.0):
    """Soft saturation; asym adds even harmonics (then DC is removed)."""
    y = np.tanh(drive * (x + asym * x * x)) / np.tanh(drive)
    return hp(y, 18, 1) if asym else y


def place(buf, sig, t0, gain=1.0):
    i = N(t0)
    if i >= len(buf): return buf
    n = min(len(sig), len(buf) - i)
    if buf.ndim == 2 and sig.ndim == 1: buf[i:i + n] += gain * sig[:n, None]
    else: buf[i:i + n] += gain * sig[:n]
    return buf


def friedlander(dur_ms, length_ms=None, b=1.6):
    """Blast-wave pressure pulse: sharp rise, positive phase of dur_ms, then the negative suction phase."""
    Td = dur_ms / 1000; n = N((length_ms or dur_ms * 6) / 1000); t = T(n)
    y = (1 - t / Td) * np.exp(-b * t / Td)
    rise = min(n, max(2, N(0.00008)))
    y[:rise] *= np.linspace(0, 1, rise)
    return y / np.max(np.abs(y))


def nwave(dur_ms):
    """Supersonic bullet crack: symmetric N-wave."""
    n = max(4, N(dur_ms / 1000)); y = np.linspace(1, -1, n); y[0] = 0; y[-1] = 0
    return y


def env(n, attack, taus, weights=None):
    """Attack ramp then sum of exponentials (fast + slow decay)."""
    t = T(n); weights = weights or [1] * len(taus)
    e = sum(w * np.exp(-t / tau) for w, tau in zip(weights, taus)) / sum(weights)
    a = N(attack)
    if a > 1: e[:a] *= np.linspace(0, 1, a) ** 2
    return e


def band_noise(rng, n, bands, attack=0.0003, shape=None, hold=0.0):
    """Noise split into bands, each with its own gain and decay (frequency-dependent decay = realistic)."""
    out = np.zeros(n); t = T(n)
    for lo, hi, g, tau in bands:
        x = bp(rng.standard_normal(n + N(.02)), lo, hi, 2)[N(.02):]
        e = np.exp(-np.maximum(t - hold, 0) / tau)
        y = x * e
        # fix each band's energy to its design value (low bands only hold a few random cycles)
        out += g * y * np.sqrt((tau / 2 + hold) * SR) / (np.linalg.norm(y) + 1e-12)
    a = N(attack)
    if a > 1: out[:a] *= np.linspace(0, 1, a)
    if shape is not None: out *= shape
    return out


def modes(rng, n, spec, drop=0.0, phase0=False):
    """Damped sinusoids (body / metal resonances). spec: list of (freq, amp, tau). drop: pitch fall fraction."""
    t = T(n); out = np.zeros(n)
    for f, a, tau in spec:
        f = f * (1 + rng.uniform(-.03, .03))
        ft = f * (1 - drop * (1 - np.exp(-t / .03)))
        ph = 2 * np.pi * np.cumsum(ft) / SR + (0 if phase0 else rng.uniform(0, 2 * np.pi))
        out += a * np.sin(ph) * np.exp(-t / tau)
    return out


def sweep(n, f0, f1, tau_f, amp_tau):
    t = T(n); f = f1 + (f0 - f1) * np.exp(-t / tau_f)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / amp_tau)


def metal_click(rng, dur=.06, base=2400, amp=1.0, tau=.012, bright=1.0, n_modes=6, noise=.6):
    """Small steel part hitting steel: inharmonic modes + very short noise excitation."""
    n = N(dur); ratios = [1, 1.47, 2.09, 2.76, 3.51, 4.33, 5.2, 6.1][:n_modes]
    spec = [(base * r, (1 / (1 + .35 * i)) * (bright if i > 2 else 1), tau * (1.2 - .12 * i)) for i, r in enumerate(ratios)]
    y = modes(rng, n, spec)
    ex = hp(rng.standard_normal(n), 1500, 2) * np.exp(-T(n) / .0012)
    y = y / (np.max(np.abs(y)) + 1e-9) + noise * ex / (np.max(np.abs(ex)) + 1e-9)
    return amp * y / np.max(np.abs(y))


def clack(rng, dur=.12, base=900, amp=1.0, tau=.025, body=.6, body_f=140, metal=.5):
    """Heavier impact (magazine seating / bolt slamming home): lower modes + short thump + metallic tick."""
    n = N(dur); tau = tau * .6
    m = modes(rng, n, [(base, 1, tau), (base * 1.71, .8, tau * .8), (base * 2.43, .6, tau * .6), (base * 3.3, .45, tau * .45), (base * 4.6, .3, tau * .35)])
    th = sweep(n, body_f * 1.6, body_f, .006, .018)
    ex = bp(rng.standard_normal(n), 700, 9000, 2) * np.exp(-T(n) / .003)
    y = .8 * m / np.max(np.abs(m)) + body * th + 1.2 * ex / np.max(np.abs(ex))
    y[:N(.004)] += metal * metal_click(rng, .004, base * 3.1, 1, .003)[:N(.004)]
    return amp * y / np.max(np.abs(y))


def slide(rng, dur=.08, lo=1500, hi=7000, amp=1.0, grain=40):
    """Metal-on-metal / polymer sliding: band noise with a scrape texture."""
    n = N(dur); x = bp(rng.standard_normal(n), lo, hi, 2)
    g = np.abs(lp(rng.standard_normal(n), grain, 1)); g = .4 + g / (g.max() + 1e-9)
    w = np.sin(np.pi * np.linspace(0, 1, n)) ** .7
    y = x * g * w
    return .6 * amp * y / (np.max(np.abs(y)) + 1e-9)


def limiter(x, ceiling_db=-1.0, look_ms=1.5, rel_ms=60):
    """Linked look-ahead peak limiter (no overshoot)."""
    st = x if x.ndim == 2 else x[:, None]
    c = 10 ** (ceiling_db / 20); L = max(1, N(look_ms / 1000))
    pk = np.max(np.abs(st), axis=1)
    req = np.minimum(1.0, c / np.maximum(pk, 1e-9))
    pad = np.pad(req, (L, L), constant_values=1.0)
    g = np.lib.stride_tricks.sliding_window_view(pad, 2 * L + 1).min(axis=1)
    r = 1 - np.exp(-1 / (rel_ms / 1000 * SR)); gs = np.empty_like(g); v = 1.0
    for i in range(len(g)):
        v = g[i] if g[i] < v else v + (g[i] - v) * r
        gs[i] = v
    k = np.ones(2 * L + 1) / (2 * L + 1)
    gsm = np.convolve(np.pad(gs, (L, L), mode='edge'), k, 'valid')
    y = st * gsm[:, None]
    y = np.clip(y, -c, c)
    return y if x.ndim == 2 else y[:, 0]


def fade_out(x, sec):
    n = min(len(x), N(sec)); w = np.cos(np.linspace(0, np.pi / 2, n)) ** 2
    x[-n:] *= w if x.ndim == 1 else w[:, None]
    return x


def trim_silence(x, thresh_db=-60, keep_ms=30):
    st = x if x.ndim == 2 else x[:, None]
    a = np.max(np.abs(st), axis=1); idx = np.where(a > 10 ** (thresh_db / 20))[0]
    end = min(len(x), (idx[-1] if len(idx) else len(x) - 1) + N(keep_ms / 1000))
    return fade_out(x[:end].copy(), keep_ms / 1000)


def write_mp3(path, x, q=2, max_db=-0.8):
    for _ in range(4):
        _enc(path, x, q)
        pkdb = 20 * np.log10(np.max(np.abs(load(path, x.shape[1] if x.ndim == 2 else 1))) + 1e-12)
        if pkdb <= max_db: return
        x = x * 10 ** ((max_db - pkdb - .1) / 20)


def _enc(path, x, q=2):
    st = x if x.ndim == 2 else x[:, None]; ch = st.shape[1]
    data = np.ascontiguousarray(st.astype(np.float32)).tobytes()
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', str(ch), '-i', '-',
                    '-c:a', 'libmp3lame', '-q:a', str(q), path], input=data, check=True)


def write_wav(path, x):
    st = x if x.ndim == 2 else x[:, None]; ch = st.shape[1]
    data = np.ascontiguousarray(st.astype(np.float32)).tobytes()
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', str(ch), '-i', '-', path], input=data, check=True)


def load(path, ch=1):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-f', 'f32le', '-ac', str(ch), '-ar', str(SR), '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, dtype=np.float32).astype(np.float64)
    return x.reshape(-1, ch) if ch > 1 else x
