# v7 designed sounds for Torch Tag: UI, stingers, lock-on, hit markers, heal, pickup, heartbeat, drone hum,
# enemy plasma bolts, robot power-down / warp-in. All original, synthesized (no samples).
#   python3 -I designed.py <output dir>      (needs numpy, scipy, ffmpeg; uses ../../music/_src)
# Design rule: no pure sine/square "beeps" in the 700-1300 Hz band (that is what read as a walkie-talkie);
# tonal parts are short, wideband, layered with transients, or musical (brass / bells) and sit in reverb.
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'music', '_src'))
import subprocess
import numpy as np
from synth import *
from instruments import *

IR_S = make_ir(.7, 1.0, .008, 21, .8)          # small bright room for UI
IR_H = make_ir(2.4, 3.2, .02, 22, 1.0)         # hall for stingers


LOOP_PRE = 0.1


def mono(x): return x.mean(1) if x.ndim == 2 else x


def phone_bass(x, amt=.35):
    """Add harmonics of the 40-160 Hz band (150-900 Hz) so phone speakers still feel the low end."""
    st = x if x.ndim == 2 else x[:, None]
    low = bp(st.mean(1), 40, 160, 2); g = np.max(np.abs(low)) + 1e-9
    h = bp(sat(low / g * 2.5, 2.5, .4), 160, 900, 2)
    y = st + (amt * g * h / (np.max(np.abs(h)) + 1e-9))[:, None]
    return y if x.ndim == 2 else y[:, 0]


def finish(x, ceiling=-1.0, hpf=40, tail_db=-62, bass=0.0, shelf=0.0, drive=0.0):
    """bass: phone-speaker harmonics; shelf: dB cut below 110 Hz (sub that phones can't play);
    drive: dB pushed into the peak limiter (denser, louder on small speakers)."""
    x = hp(x, hpf, 2)
    if bass: x = phone_bass(x, bass)
    if shelf: x = peq(lshelf(x, 110, -shelf), 2400, 1.5, .8)
    x = limiter(x / (np.max(np.abs(x)) + 1e-12) * 10 ** ((ceiling + drive) / 20) * 1.05, ceiling, 1.0, 50)
    # trim silent tail
    a = np.max(np.abs(x if x.ndim == 2 else x[:, None]), 1); idx = np.where(a > 10 ** (tail_db / 20))[0]
    end = min(len(x), (idx[-1] if len(idx) else len(x) - 1) + N(.02))
    return fadeio(x[:end], .0003, .015)


def mp3(name, x, out, q=2):
    st = x if x.ndim == 2 else x[:, None]
    data = np.ascontiguousarray(st.astype(np.float32)).tobytes()
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', str(st.shape[1]), '-i', '-',
                    '-c:a', 'libmp3lame', '-q:a', str(q), os.path.join(out, name + '.mp3')], input=data, check=True)


def canvas(sec, st=False): return np.zeros((N(sec), 2)) if st else np.zeros(N(sec))
def put(buf, sig, t0, g=1.0, p=0.0):
    if buf.ndim == 2: return place(buf, sig, t0, g, p)
    i = N(t0); n = min(len(sig), len(buf) - i); buf[i:i + n] += g * mono(sig)[:n]; return buf


# ---------------- building blocks ----------------
def thock(rng, f_hi=430, f_lo=190, tau=.035, click=1.0, length=.16):
    """Deep clean key 'thock': pitched body sweep + small sub + plastic mode + soft high click."""
    n = N(length); t = T(n)
    f = f_lo + (f_hi - f_lo) * np.exp(-t / .012)
    body = sine(f, n) * np.exp(-t / tau)
    sub = sine(f_lo * .55, n) * np.exp(-t / (tau * 1.4)) * .35
    plast = sine(1050 * (1 + rng.uniform(-.02, .02)), n, 1) * np.exp(-t / .005) * .3
    hi = hp(rng.standard_normal(n), 4500, 2) * np.exp(-t / .0012)
    hi = .55 * click * hi / np.max(np.abs(hi))
    tk = sine(3300, n, 2) * np.exp(-t / .004) * .2 * click
    y = body + sub + plast + hi + tk
    y[:N(.0008)] *= np.linspace(0, 1, N(.0008))
    return sat(y, 1.3)


def fm_bell(f, dur, ratio=3.5, index=2.5, tau=.6, rng=None):
    n = N(dur); t = T(n)
    m = sine(f * ratio, n) * index * np.exp(-t / (tau * .35))
    y = np.sin(2 * np.pi * np.cumsum(np.full(n, f)) / SR + m) * np.exp(-t / tau)
    y[:N(.002)] *= np.linspace(0, 1, N(.002))
    return y


def brass_chord(rng, midis, dur, vel=1.0):
    out = np.zeros((N(dur + .4), 2))
    for i, m in enumerate(midis):
        h = horn(rng, m, dur, vel, vib=False)
        place(out, h, 0, 1 / len(midis) ** .6, (i / max(1, len(midis) - 1) - .5) * .8)
    return out


def hall(x, wet=.35, ir=IR_H):
    st = x if x.ndim == 2 else pan(x)
    w = reverb(st, ir, wet); y = np.zeros((max(len(st), len(w)), 2)); y[:len(st)] += st; y[:len(w)] += w
    return y


# ---------------- UI ----------------
def tap(seed=1):
    r = np.random.default_rng(seed); x = canvas(.2)
    put(x, thock(r, 520, 220, .03), 0)
    y = hall(x, .08, IR_S)
    return finish(mono(y), -1.0, 70, -50, 0, 0, 3)


def confirm(seed=2):
    r = np.random.default_rng(seed); x = canvas(.9, True)
    place(x, thock(r, 380, 160, .05, 1.0, .2), 0, 1.0)
    place(x, whoosh(r, .22, 900, 6000, True), .0, .22)
    place(x, clack_(r), .045, .35)
    b = fm_bell(mtof(83), .5, 2.0, 1.2, .14) + .5 * fm_bell(mtof(90), .5, 2.0, 1.0, .1)   # B5 + F#6 glassy sparkle
    place(x, hp(b, 1500, 2), .05, .16, .2)
    return finish(hall(x, .14, IR_S), -1.0, 60, -52, 0, 0, 3)


def back(seed=3):
    r = np.random.default_rng(seed); x = canvas(.4)
    put(x, thock(r, 520, 260, .028, .8, .14), 0)
    put(x, whoosh(r, .16, 700, 3500, False), .01, .15)
    return finish(mono(hall(x, .08, IR_S)), -1.0, 80, -50, 0, 0, 3)


def clack_(rng):
    n = N(.05); t = T(n)
    y = sum(a * sine(f, n, rng.uniform(0, 6)) * np.exp(-t / tau) for f, a, tau in [(2100, 1, .006), (3500, .7, .004), (5200, .4, .003)])
    y += hp(rng.standard_normal(n), 3000, 2) * np.exp(-t / .0015)
    return pk(y)


def tick_(seed=4):
    """Countdown tick: heavy mechanical tick + low drum 'dum'."""
    r = np.random.default_rng(seed); x = canvas(1.0, True)
    place(x, taiko(r, 74, .8, .45), 0, .9)
    place(x, clack_(r), 0, .55)
    place(x, thock(r, 600, 300, .02, 1.0, .1), 0, .4)
    return finish(hall(x, .22), -1.0, 50, -58, .4, 5, 4)


def start(seed=5):
    """PLAY / match start: 0.6 s riser into a big cinematic hit (impact + taiko + braam stab + hall)."""
    r = np.random.default_rng(seed); HIT = .6; x = canvas(4.2, True)
    place(x, riser(r, HIT, 250, 9000, 45), 0, .55)
    place(x, swell(r, HIT, 3000), 0, .35)
    place(x, impact(r, 1.0, 58, 3.0), HIT, 1.0)
    place(x, taiko(r, 52, 1.0), HIT, .8)
    place(x, braam(r, [38, 45, 50, 57], 1.1, 1.0, .08, 3000), HIT, .75)
    place(x, clack_(r), HIT, .25)
    return finish(hall(x, .4), -1.0, 30, -62, .5, 8, 6)


# ---------------- game stingers ----------------
def wave_start(seed=6):
    r = np.random.default_rng(seed); x = canvas(3.0, True)
    place(x, swell(r, .35, 3000), 0, .3)
    place(x, braam(r, [40, 47, 52, 59], .55, 1.0, .05, 3200), .35, .85)
    place(x, brass_chord(r, [52, 59, 64, 67], .5, 1.0), .35, .45)
    place(x, taiko(r, 54, 1.0), .35, .85)
    place(x, taiko(r, 66, .7, .7), .35 + .23, .5, -.3)
    place(x, impact(r, .7, 60, 2.0), .35, .5)
    return finish(hall(x, .35), -1.0, 35, -62, .5, 7, 6)


def wave_clear(seed=7):
    """bVI - bVII - I (C - D - E major) brass cadence with drum and shimmer."""
    r = np.random.default_rng(seed); x = canvas(3.2, True)
    for i, (ch, d) in enumerate([([48, 55, 60, 64], .14), ([50, 57, 62, 66], .14), ([52, 59, 64, 68, 71], 1.0)]):
        place(x, brass_chord(r, ch, d, .8 + .1 * i), i * .17, .8 + .15 * i)
        place(x, taiko(r, 70 - 4 * i, .5 + .2 * i, .6), i * .17, .45, (-.3, .3, 0)[i])
    sh = hp(r.standard_normal((N(1.4), 2)), 5000, 2) * np.exp(-T(N(1.4)) / .35)[:, None]
    place(x, sh * .12, .34, 1.0)
    place(x, fm_bell(mtof(88), 1.4, 2.0, 1.5, .5), .34, .05, .3)
    return finish(hall(x, .4), -1.0, 40, -62, 0, 3, 4)


def victory(seed=8):
    r = np.random.default_rng(seed); x = canvas(5.5, True)
    place(x, swell(r, .55, 2800), 0, .45)
    for i, (ch, d) in enumerate([([46, 53, 58, 62], .2), ([48, 55, 60, 64], .2), ([50, 57, 62, 66, 69], 2.4)]):
        t0 = .55 + i * .26
        place(x, brass_chord(r, ch, d, .85 + .08 * i), t0, .9)
        place(x, taiko(r, 60 - 3 * i, .7 + .15 * i), t0, .6)
    t3 = .55 + .52
    place(x, braam(r, [38, 45, 50], 2.2, .8, .2, 2400), t3, .5)
    place(x, impact(r, .9, 56, 3.0), t3, .6)
    for k, m in enumerate([74, 78, 81]): place(x, fm_bell(mtof(m), 2.0, 2.0, 1.2, .7), t3 + .12 * k, .06, (-.4, 0, .4)[k])
    return finish(hall(x, .45), -1.0, 30, -62, .45, 6, 5)


def defeat(seed=9):
    r = np.random.default_rng(seed); x = canvas(5.5, True)
    place(x, braam(r, [38, 45, 50], 1.1, .9, .15, 2200), 0, .8)
    place(x, taiko(r, 50, 1.0), 0, .8)
    # second chord sags down a semitone (tape-stop feel)
    n = N(3.0); t = T(n); sag = 2 ** (-np.minimum(1, t / 2.2) ** 1.5 / 12); out = np.zeros((n, 2))
    for m in [34, 41, 46, 49]:
        out += detune_stack(mtof(m) * sag, n, r, (-12, 0, 12), (-.6, 0, .6))
    e = adsr(n, .05, .8, .7, 1.2, hold=1.6)
    for c in range(2): out[:, c] = tvlp(out[:, c], 300 + 1500 * np.exp(-t / .5), .8, 64, 2)
    out = sat(out * e[:, None] * 1.5, 1.6)
    out += pan(sine(mtof(34) * sag, n) * e * .6)
    place(x, out, 1.15, .8)
    place(x, taiko(r, 46, .9), 1.15, .7)
    place(x, impact(r, .6, 48, 3.0), 1.15, .5)
    return finish(hall(x, .45), -1.0, 28, -62, .5, 8, 6)


# ---------------- combat feedback ----------------
def lockon(seed=10):
    """Target acquired: two fast rising FM chirps with transients, plus a small weighty tick. 110 ms, wideband."""
    r = np.random.default_rng(seed); x = canvas(.16)
    for t0, f0, f1, g in [(0, 2000, 2900, .8), (.042, 2900, 3800, 1.0)]:
        n = N(.03); t = T(n); f = f1 + (f0 - f1) * np.exp(-t / .006)
        m = sine(f * 1.41, n) * 1.6 * np.exp(-t / .006)
        ch = np.sin(2 * np.pi * np.cumsum(f) / SR + m) * np.exp(-t / .009)
        ch += hp(r.standard_normal(n), 5000, 2) * np.exp(-t / .0008) * .6
        put(x, ch, t0, g)
    put(x, thock(r, 700, 380, .012, .5, .05), 0, .55)
    return finish(x, -1.0, 250)


def hm_hit(seed=11):
    r = np.random.default_rng(seed); x = canvas(.09)
    put(x, clack_(r), 0, .8)
    put(x, thock(r, 900, 450, .01, 1.0, .05), 0, .7)
    return finish(x, -1.0, 200, -60, 0, 0, 3)


def hm_head(seed=12):
    """Headshot: bright metallic 'tink' over a crack, short ring."""
    r = np.random.default_rng(seed); x = canvas(.3); n = N(.28); t = T(n)
    ping = sum(a * sine(f, n, r.uniform(0, 6)) * np.exp(-t / tau) for f, a, tau in [(4300, 1, .07), (6150, .6, .05), (8400, .35, .03), (2950, .3, .04)])
    put(x, ping, 0, .7)
    put(x, clack_(r), 0, .7)
    put(x, thock(r, 800, 400, .015, 1.0, .06), 0, .6)
    return finish(x, -1.0, 200, -60, 0, 0, 3)


def hm_kill(seed=13):
    """Kill confirm: deep thunk + metallic sheen + short air."""
    r = np.random.default_rng(seed); x = canvas(.6, True); n = N(.5); t = T(n)
    place(x, impact(r, 1.0, 80, .5), 0, .8)
    sheen = sum(a * sine(f, n, r.uniform(0, 6)) * np.exp(-t / tau) for f, a, tau in [(2400, 1, .12), (3560, .6, .09), (5100, .4, .06)])
    place(x, sheen, .015, .35, .1)
    place(x, whoosh(r, .25, 1500, 7000, True), 0, .12)
    place(x, clack_(r), 0, .5)
    return finish(mono(hall(x, .12, IR_S)), -1.0, 45, -55, .5, 6, 4)


def arm(seed=14):
    """Wasp close: tight double 'tk-tik' warning (resonant clicks, no sustained tone)."""
    r = np.random.default_rng(seed); x = canvas(.07)
    for t0, f, g in [(0, 2300, .8), (.024, 3100, 1.0)]:
        n = N(.02); t = T(n)
        k = bp(r.standard_normal(n), f * .85, f * 1.15, 2) * np.exp(-t / .004)
        k += sine(f, n) * np.exp(-t / .005) * .25
        put(x, pk(k), t0, g)
    return finish(x, -1.0, 400)


def heal(seed=15):
    r = np.random.default_rng(seed); x = canvas(1.6, True)
    place(x, whoosh(r, .5, 400, 5000, True), 0, .35, -.2)
    p = pad(r, [64, 68, 71, 76], .55, .9, .18, .6)
    place(x, p, .05, .9)
    for k, m in enumerate([83, 88, 92]): place(x, fm_bell(mtof(m), .8, 2.0, .8, .25), .25 + .07 * k, .12, (-.5, 0, .5)[k])
    sp = hp(r.standard_normal(N(.8)), 6000, 2) * (np.abs(r.standard_normal(N(.8))) > 2.2) * np.exp(-T(N(.8)) / .25)
    place(x, sp, .2, .2, .3)
    return finish(hall(x, .3, IR_S), -1.0, 120, -60, 0, 0, 3)


def pickup(seed=16):
    r = np.random.default_rng(seed); x = canvas(.8, True)
    place(x, clack_(r), 0, .7)
    place(x, thock(r, 500, 240, .03, .8, .12), 0, .6)
    place(x, whoosh(r, .2, 1200, 8000, True), .0, .25)
    place(x, fm_bell(mtof(86), .5, 3.0, 1.2, .14) + .6 * fm_bell(mtof(93), .5, 3.0, 1.0, .1), .05, .22, .15)
    return finish(hall(x, .15, IR_S), -1.0, 80, -60, 0, 0, 3)


def heartbeat(seed=17):
    """Seamless 1.5 s loop (80 BPM, two beats): lub-dub, low and dark with harmonics for small speakers."""
    r = np.random.default_rng(seed); L = N(1.5); x = np.zeros(L + N(1))
    def beat(f0, g):
        n = N(.35); t = T(n); f = f0 * (1 + .6 * np.exp(-t / .02))
        y = sine(f, n) * np.exp(-t / .07) + .5 * sine(f * 2.1, n, 1) * np.exp(-t / .035)
        y += .45 * sine(175, n, 2) * np.exp(-t / .03)                      # chest 'thud' a phone can play
        k = lp(r.standard_normal(n), 900, 2) * np.exp(-t / .012); y += .5 * k / np.max(np.abs(k))
        return sat(pk(y) * 3.0, 1.0, .2) * g
    for b in (0, .75):
        put(x, beat(52, 1.0), b + .02); put(x, beat(46, .6), b + .2)
    y = fold(x[:, None], L)[:, 0]
    y = circ(lambda z: lshelf(hp(z, 30, 2), 110, -4), y)
    return y / np.max(np.abs(y)) * 10 ** (-1.5 / 20)


def hum(seed=18):
    """Drone rotor buzz, seamless 2 s loop (all rates are multiples of 0.5 Hz)."""
    r = np.random.default_rng(seed); L = N(2.0); t = T(L)
    def rotor(f, am):
        x = saw(f, L, 0.0) + .5 * saw(f * 2, L, .3)
        return x * (1 - .35 * (.5 + .5 * np.sin(2 * np.pi * am * t)))
    y = rotor(150, 24) + .8 * rotor(157.5, 26.5)
    y = circ(lambda z: lp(hp(z, 90, 2), 1800, 2), y)
    nz = circ(lambda z: bp(z, 400, 2500, 2), r.standard_normal(L)) * (1 + .4 * np.sin(2 * np.pi * 24 * t))
    y = y / np.max(np.abs(y)) + .35 * nz / np.max(np.abs(nz))
    y = sat(y * 1.2, 1.2)
    return y / np.max(np.abs(y)) * 10 ** (-2 / 20)


def plasma(seed, f0=1600, f1=170, tau_f=.045, tau_a=.08, big=False):
    """Enemy energy bolt: crack + resonant noise sweep + low FM body + sub punch + air tail. Not a 'pew' beep."""
    r = np.random.default_rng(seed); length = .7 if big else .45; n = N(length); t = T(n)
    f = f1 + (f0 - f1) * np.exp(-t / tau_f)
    nz = tvlp(r.standard_normal(n), f * 2.2, 4.0, 32, 1) * np.exp(-t / tau_a)
    m = sine(f * .5, n) * 2.2 * np.exp(-t / (tau_a * .6))
    fm = np.sin(2 * np.pi * np.cumsum(f) / SR + m) * np.exp(-t / tau_a) * .5
    crack = hp(r.standard_normal(n), 2500, 2) * np.exp(-t / .0025)
    sub = sine(90 * (1 + 1.5 * np.exp(-t / .015)) if not big else 62 * (1 + 1.5 * np.exp(-t / .02)), n) * np.exp(-t / (.05 if not big else .12))
    air = lp(r.standard_normal(n), 2500, 2) * np.exp(-t / (.12 if not big else .25))
    y = 1.3 * pk(nz) + fm + .7 * pk(crack) + (1.0 if big else .7) * sub + .35 * pk(air)
    y[:N(.0008)] *= np.linspace(0, 1, N(.0008))
    return finish(sat(pk(y) * 1.8, 1.2), -1.2, 50, -58, .3 if big else .15, 3 if big else 0, 3)


def powerdown(seed=19):
    r = np.random.default_rng(seed); n = N(1.0); t = T(n)
    f = 40 + 220 * np.exp(-t / .25)
    x = .6 * saw(f, n, 0.0) + .4 * square(f * 1.5, n)
    x = tvlp(x, 200 + 2500 * np.exp(-t / .2), 1.5, 64, 1)
    whine = sine(1800 * np.exp(-t / .3) + 200, n) * np.exp(-t / .35) * .15
    crackle = hp(r.standard_normal(n), 2000, 2) * (r.uniform(size=n) > .995) * np.exp(-t / .5) * 2
    y = (x + whine + crackle) * np.minimum(1, t / .01) * np.exp(-t / .45)
    return finish(sat(pk(y) * 1.6, 1.3), -1.2, 40, -60, .3, 3, 3)


def warp(seed=20):
    """Robot warp-in: reverse swell into a low thump and a shimmer."""
    r = np.random.default_rng(seed); x = canvas(1.1)
    put(x, mono(swell(r, .4, 1200)), 0, .6)
    put(x, whoosh(r, .4, 300, 3000, True), 0, .5)
    put(x, impact(r, .8, 70, .6), .4, .8)
    n = N(.6); t = T(n)
    put(x, sum(sine(f, n, r.uniform(0, 6)) * np.exp(-t / .15) for f in (1900, 2870, 4100)) * .15, .4)
    return finish(x, -1.2, 40, -60, .5, 6, 3)


if __name__ == '__main__':
    OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(HERE)
    jobs = dict(tap=tap, confirm=confirm, back=back, tick=tick_, start=start, wave=wave_start, waveclear=wave_clear,
                victory=victory, defeat=defeat, lockon=lockon, hm_hit=hm_hit, hm_head=hm_head, hm_kill=hm_kill, arm=arm,
                heal=heal, pickup=pickup, powerdown=powerdown, warp=warp,
                laser1=lambda: plasma(501, 1600, 170, .045, .08), laser2=lambda: plasma(502, 1900, 210, .035, .07),
                laserBig=lambda: plasma(503, 1100, 70, .08, .16, True))
    only = sys.argv[2:]
    for nm, fn in jobs.items():
        if only and nm not in only: continue
        x = fn(); mp3(nm, x, OUT)
        print(f'{nm:10s} {len(x)/SR:5.2f}s ch={1 if x.ndim == 1 else 2} bands={band_split(x if x.ndim == 2 else x[:, None])}')
    # loops: written with LOOP_PRE s of the loop's end before it and of its start after it (see audio.js LOOPS)
    P = N(LOOP_PRE)
    for nm, fn in (('heartbeat', heartbeat), ('hum', hum)):
        if only and nm not in only: continue
        y = fn(); mp3(nm, fadeio(np.concatenate([y[-P:], y, y[:P]]), .002, .002), OUT); print(f'{nm:10s} loop {len(y)/SR:.3f} s')
