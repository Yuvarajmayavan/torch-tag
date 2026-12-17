# Original synthesized instruments for the Torch Tag score: taiko ensemble, hybrid kit, spiccato strings,
# string pad, horns, braam, synth bass, felt keys, risers and impacts. Every function returns a mono or
# stereo float64 array at synth.SR, peak around 1.
import numpy as np
from synth import *


# ---------------- percussion ----------------
def taiko(rng, f0=58.0, vel=1.0, size=1.0):
    """Big barrel drum: pitch-dropping membrane, two body modes, hand slap, skin tick. Saturated for phone speakers."""
    n = N(1.5 * size); t = T(n)
    f = f0 * (1 + .85 * np.exp(-t / .016)) * (1 + rng.uniform(-.02, .02))
    body = sine(f, n) * np.exp(-t / (.3 * size))
    m2 = sine(f * 1.59, n, 1.0) * np.exp(-t / (.16 * size)) * .85
    m3 = sine(f * 2.13, n, 2.0) * np.exp(-t / (.1 * size)) * .65
    m4 = sine(f * 2.92, n, 3.0) * np.exp(-t / (.06 * size)) * .45
    m5 = sine(f * 3.6, n, 4.0) * np.exp(-t / (.04 * size)) * .3
    slap = bp(rng.standard_normal(n), 180, 3200, 2) * np.exp(-t / .022)
    slap = 2.2 * slap / np.max(np.abs(slap))
    tick = hp(rng.standard_normal(n), 2500, 2) * np.exp(-t / .003)
    tick = .6 * tick / np.max(np.abs(tick))
    y = body + m2 + m3 + m4 + m5 + slap * (.5 + .5 * vel) + tick * vel
    y[:N(.0015)] *= np.linspace(0, 1, N(.0015))
    return pk(sat(pk(y) * (1.4 + vel), 1.0, .15)) * vel


def drum_mid(rng, f0=140.0, vel=1.0):
    """Smaller hand drum / tom for the ensemble patterns."""
    n = N(.6); t = T(n)
    f = f0 * (1 + .5 * np.exp(-t / .01))
    y = sine(f, n) * np.exp(-t / .16) + .4 * sine(f * 1.5, n, 1) * np.exp(-t / .07)
    y += bp(rng.standard_normal(n), 400, 3500, 2) * np.exp(-t / .008) * .8
    return pk(sat(pk(y) * 1.6, 1.0)) * vel


def kick(rng, vel=1.0, f0=47.0):
    n = N(.7); t = T(n)
    f = f0 * (1 + 2.4 * np.exp(-t / .028))
    y = sine(f, n) * np.exp(-t / .26) + hp(rng.standard_normal(n), 3000, 2) * np.exp(-t / .0018) * .4
    y += .5 * sine(f * 2, n) * np.exp(-t / .05)
    return pk(sat(pk(y) * 2.2, 1.0, .1)) * vel


def snare(rng, vel=1.0):
    n = N(.5); t = T(n)
    body = sine(190 * (1 + .3 * np.exp(-t / .01)), n) * np.exp(-t / .07) + .6 * sine(330, n, 1) * np.exp(-t / .045)
    nz = bp(rng.standard_normal(n), 700, 9000, 2) * np.exp(-t / .13)
    nz += lp(rng.standard_normal(n), 900, 2) * np.exp(-t / .05) * .5
    y = .9 * body + 1.2 * nz / np.max(np.abs(nz))
    return pk(sat(pk(y) * 1.8, 1.0)) * vel


def hat(rng, vel=1.0, open_=False):
    n = N(.35 if open_ else .09); t = T(n)
    y = hp(rng.standard_normal(n), 7000, 2) * np.exp(-t / (.09 if open_ else .018))
    return pk(y) * vel


def shaker(rng, vel=1.0):
    n = N(.12); t = T(n); e = (t / .012) ** 2 * np.exp(-np.maximum(t - .012, 0) / .03); e[t < .012] = (t[t < .012] / .012) ** 2
    return pk(bp(rng.standard_normal(n), 4500, 12000, 2) * e) * vel


def tick(rng, vel=1.0, f=1900):
    """Dry wooden/metal clock tick (calm layer)."""
    n = N(.08); t = T(n)
    y = sum(a * sine(f * r * (1 + rng.uniform(-.01, .01)), n, rng.uniform(0, 6)) * np.exp(-t / tau)
            for r, a, tau in [(1, 1, .012), (1.48, .6, .008), (2.27, .35, .005)])
    y += hp(rng.standard_normal(n), 3000, 2) * np.exp(-t / .002) * .6
    return pk(y) * vel


def anvil(rng, vel=1.0, f=620):
    """Metallic hit for accents (kept mostly under 1 kHz so it doesn't fight gunfire)."""
    n = N(1.0); t = T(n)
    y = sum(a * sine(f * r, n, rng.uniform(0, 6)) * np.exp(-t / tau) for r, a, tau in
            [(1, 1, .35), (1.34, .7, .25), (2.03, .45, .15), (2.71, .3, .1), (3.9, .2, .05)])
    y += bp(rng.standard_normal(n), 800, 6000, 2) * np.exp(-t / .006) * 1.5
    return pk(y) * vel


# ---------------- tonal ----------------
def detune_stack(freq, n, rng, cents=(-9, 0, 9), pans=(-.6, 0, .6), osc=saw):
    out = np.zeros((n, 2))
    for c, p in zip(cents, pans):
        out += pan(osc(freq * 2 ** (c / 1200), n, rng=rng) if osc is saw else osc(freq * 2 ** (c / 1200), n), p)
    return out / len(cents)


def spic(rng, midi, vel=1.0, bright=1.0, length=.22):
    """Spiccato string ensemble note (short bowed attack)."""
    n = N(length + .12); t = T(n); f = mtof(midi)
    y = detune_stack(f, n, rng, (-7, -2, 4, 8), (-.5, -.15, .2, .55))
    e = np.minimum(1, t / .004) * np.exp(-t / (.07 + .06 * vel)); e[t > length] *= np.exp(-(t[t > length] - length) / .02)
    fc = (1100 + 3200 * vel * bright)
    y = lp(y, fc, 2) + .08 * hp(np.random.default_rng(int(midi * 7 + vel * 100)).standard_normal((n, 2)), 3000, 2) * np.exp(-t / .006)[:, None]
    return hp(y * e[:, None], 55, 2)


def pad(rng, midis, dur, bright=1.0, att=.8, rel=1.2):
    """Sustained string pad chord."""
    n = N(dur + rel); t = T(n); out = np.zeros((n, 2))
    for m in midis:
        f = mtof(m) * (1 + .002 * np.sin(2 * np.pi * rng.uniform(4.5, 5.5) * t + rng.uniform(0, 6)))   # ensemble vibrato
        out += detune_stack(f, n, rng, (-11, -4, 3, 10), (-.8, -.25, .3, .8))
    e = adsr(n, att, .5, .9, rel, hold=dur)
    out = lp(out, 1400 + 2200 * bright, 2) * e[:, None]
    return out / max(1, len(midis) ** .7)


def horn(rng, midi, dur, vel=1.0, vib=True):
    """French-horn-like brass: saw pair through an envelope-driven low-pass (the 'bwah'), soft breath, late vibrato."""
    n = N(dur + .35); t = T(n); f0 = mtof(midi)
    v = 1 + (.0035 * np.minimum(1, np.maximum(0, t - .35) / .4) * np.sin(2 * np.pi * 5.2 * t) if vib else 0)
    f = f0 * v * (1 - .012 * np.exp(-t / .03))           # tiny scoop up into the note
    x = .5 * saw(f * 2 ** (-4 / 1200), n, rng=rng) + .5 * saw(f * 2 ** (4 / 1200), n, rng=rng) + .25 * square(f * .5, n)
    e = adsr(n, .07, .35, .8, .3, hold=dur)
    fc = f0 * (2.2 + 7.0 * vel * np.minimum(1, e * 1.25)) + 250
    y = tvlp(x, np.minimum(fc, 7000), .8, 64, 2)
    y += .03 * bp(rng.standard_normal(n), 900, 2500, 2) * e
    return sat(y * e * 1.6, 1.2)


def braam(rng, midis, dur, vel=1.0, open_t=.22, peak_fc=3200):
    """Huge low brass + synth 'braam': detuned saws + sub-octave square, envelope filter, flutter, heavy drive."""
    n = N(dur + .9); t = T(n); out = np.zeros((n, 2))
    flutter = 1 + .25 * np.sin(2 * np.pi * 9 * t) * np.exp(-t / .5)
    for i, m in enumerate(midis):
        f = mtof(m) * (1 - .02 * np.exp(-t / .05))
        x = detune_stack(f, n, rng, (-14, -5, 5, 14), (-.7, -.2, .25, .7))
        x += pan(.35 * square(f * .5, n), 0)
        out += x
    e = adsr(n, .025, .6, .65, .8, hold=dur)
    fc = 120 + (peak_fc * vel) * (1 - np.exp(-t / open_t)) * np.exp(-np.maximum(t - open_t, 0) / (dur * .9 + .2))
    for c in range(2): out[:, c] = tvlp(out[:, c], fc, .9, 64, 2)
    out = sat(out * e[:, None] * flutter[:, None] * 2.2 / len(midis) ** .5, 2.0, .1)
    sub = sine(mtof(min(midis)) * (1 - .02 * np.exp(-t / .05)), n) * e * .55
    return lp(out, 6500, 2) + pan(sub)


def bass(rng, midi, dur, vel=1.0, fc0=180, fc1=900, sub=.6):
    """Driving synth bass note (saw + sub sine), plucky envelope filter."""
    n = N(dur + .06); t = T(n); f = mtof(midi)
    x = .6 * saw(f, n, rng=rng) + .4 * saw(f * 2 ** (7 / 1200), n, rng=rng)
    e = adsr(n, .003, .12, .55, .05, hold=dur)
    fc = fc0 + fc1 * vel * np.exp(-t / .06)
    y = tvlp(x, fc, 1.1, 32, 1) * e + sub * sine(f, n) * e
    return sat(y * 1.5, 1.4)


def keys(rng, midi, vel=1.0, dur=2.5):
    """Dark felt-piano / celesta hybrid (inharmonic partials, highs decay first)."""
    n = N(dur); t = T(n); f = mtof(midi); y = np.zeros(n)
    for k in range(1, 11):
        fk = f * k * np.sqrt(1 + .0004 * k * k)
        if fk > 12000: break
        y += (1 / k ** 1.4) * sine(fk, n, rng.uniform(0, 6)) * np.exp(-t / (1.8 / k ** .8))
    y += bp(rng.standard_normal(n), 1000, 5000, 2) * np.exp(-t / .004) * .15
    y[:N(.003)] *= np.linspace(0, 1, N(.003))
    return lp(pk(y), 2500, 2) * vel


def drone(rng, midi, dur, bright=.5):
    n = N(dur); t = T(n); f = mtof(midi)
    x = detune_stack(f, n, rng, (-6, 0, 6), (-.5, 0, .5)) + .6 * pan(sine(f, n))
    fc = 160 + 260 * bright * (1 + .5 * np.sin(2 * np.pi * .11 * t))
    for c in range(2): x[:, c] = tvlp(x[:, c], fc, .9, 128, 2)
    return x


def tremolo_strings(rng, midis, dur, rate=11.0):
    n = N(dur + .6); t = T(n); out = np.zeros((n, 2))
    for m in midis:
        x = detune_stack(mtof(m), n, rng, (-6, 5), (-.5, .5))
        am = .55 + .45 * np.abs(np.sin(np.pi * (rate + rng.uniform(-.5, .5)) * t + rng.uniform(0, 3)))
        out += x * am[:, None]
    e = adsr(n, .5, .5, .9, .6, hold=dur)
    return lp(hp(out, 300, 2), 2600, 2) * e[:, None] / len(midis) ** .5


# ---------------- fx ----------------
def riser(rng, dur=2.0, f0=300, f1=7000, tone_from=None):
    n = N(dur); t = T(n); u = t / dur
    nz = rng.standard_normal((n, 2))
    fc = f0 * (f1 / f0) ** (u ** 1.3)
    for c in range(2): nz[:, c] = tvlp(nz[:, c], fc, 2.5, 64, 1)
    y = nz * (u ** 2.2)[:, None] * .5
    if tone_from is not None:
        f = mtof(tone_from) * 2 ** (2 * u ** 1.6)
        y += pan(lp(saw(f, n, rng=rng) + saw(f * 1.006, n, rng=rng), 3000, 2) * u ** 2 * .18, 0)
    y += pan(hp(rng.standard_normal(n), 5000, 2) * u ** 4 * .35)     # reverse-cymbal top
    y = fadeio(y, .01, .004)
    return y / np.max(np.abs(y))


def swell(rng, dur=1.2, fc=2500):
    """Reverse-cymbal swell into a downbeat."""
    n = N(dur); t = T(n); u = t / dur
    y = hp(rng.standard_normal((n, 2)), fc, 2) * (u ** 3)[:, None]
    return fadeio(y / np.max(np.abs(y)), .01, .003)


def impact(rng, vel=1.0, f0=62, length=2.4):
    """Cinematic hit: sub drop, body thump, noise blast, crack."""
    n = N(length); t = T(n)
    f = f0 * (1 + 1.6 * np.exp(-t / .03)) * (1 - .35 * (1 - np.exp(-t / .5)))
    sub = sine(f, n) * np.exp(-t / .75)
    body = lp(rng.standard_normal(n), 700, 2) * np.exp(-t / .22)
    crack = hp(rng.standard_normal(n), 1800, 2) * np.exp(-t / .012)
    y = 1.0 * sub + .6 * body / np.max(np.abs(body)) + .45 * crack / np.max(np.abs(crack))
    y[:N(.001)] *= np.linspace(0, 1, N(.001))
    return pk(sat(pk(y) * 1.8, 1.0, .1)) * vel


def whoosh(rng, dur=.35, f0=600, f1=4000, up=True):
    n = N(dur); t = T(n); u = t / dur
    fc = f0 * (f1 / f0) ** (u if up else 1 - u)
    y = tvlp(rng.standard_normal(n), fc, 1.8, 32, 1) * np.sin(np.pi * u) ** 1.5
    return pk(y)
