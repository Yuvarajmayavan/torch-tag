# Torch Tag original score: menu theme, combat loop, calm (between-waves) layer.
#   python3 -I compose.py [menu|combat|calm ...]      (writes ../<name>.mp3; numpy, scipy, ffmpeg)
# Each track is written as one seamless loop of exactly L samples (48 kHz), with PRE seconds of the loop's end
# before it and PRE seconds of its start after it. audio.js plays it with loopStart = PRE, loopEnd = PRE + L/48000,
# so any constant MP3 decoder offset (< PRE) still lands on identical audio at both loop points.
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from synth import *
from instruments import *

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.dirname(HERE)
PRE = 0.25


class Track:
    def __init__(self, name, bpm, bars, seed):
        self.name, self.bpm, self.bars = name, bpm, bars
        self.spb = int(round(60 / bpm * SR)); self.L = bars * 4 * self.spb
        self.ext = self.L + N(7); self.rng = np.random.default_rng(seed); self.buses = {}
        self.sb = self.spb / SR                                   # seconds per beat

    def t(self, bar, beat=0.0): return (bar * 4 + beat) * self.sb

    def add(self, bus, sig, bar, beat=0.0, gain=1.0, p=0.0, human=.004):
        b = self.buses.setdefault(bus, np.zeros((self.ext, 2)))
        t0 = max(0.0, self.t(bar, beat) + (self.rng.normal(0, human) if human else 0))
        place(b, sig, t0, gain, p)

    def hv(self, v, j=.07): return v * (1 + self.rng.uniform(-j, j))


def active_rms(x):
    m = np.sqrt(np.convolve((x ** 2).mean(1), np.ones(N(.1)) / N(.1), 'valid'))
    thr = m.max() * 10 ** (-40 / 20); a = m[m > thr]
    return db(np.sqrt(np.mean(a ** 2))) if len(a) else -99


def mixdown(tr, levels, sends, rt60, target_lufs, eq, bus_fx=None):
    L = tr.L; dry = np.zeros((L, 2)); wet_in = np.zeros((L, 2)); report = {}
    for name, b in tr.buses.items():
        x = fold(b, L)
        if bus_fx and name in bus_fx: x = circ(bus_fx[name], x)
        g = 10 ** ((levels[name] - active_rms(x)) / 20); x = x * g
        report[name] = levels[name]
        if os.environ.get('DIAG'): print('  ', name, band_split(x), round(active_rms(x),1))
        dry += x; wet_in += x * sends.get(name, 0)
    ir = make_ir(rt60, None, .025, 7)
    wet = fold(reverb(wet_in, ir, 1.0), L)
    wet = circ(lambda z: hp(lp(z, 7000, 2), 180, 2), wet)               # keep the low end dry and tight
    mix = dry + .55 * wet
    m = circ(lambda z: master_chain(z, eq), mix)
    # psycho-acoustic bass so phone speakers still feel the drums/bass: harmonics of the 40-160 Hz band
    low = circ(lambda z: bp(z.mean(1), 40, 160, 2), m)
    harm = circ(lambda z: bp(sat(z / (np.max(np.abs(z)) + 1e-9) * 2.5, 2.5, .4), 160, 900, 2), low)
    m = m + (.22 * np.max(np.abs(low)) * harm)[:, None]
    m = width(m, 1.25, 140)
    for _ in range(3):
        m *= 10 ** ((target_lufs - lufs(m)) / 20)
        m = circ(lambda z: limiter(z, -1.5, 2.0, 120), m)
    return m


def master_chain(z, eq):
    z = hp(z, 32, 2); z = peq(z, 280, -1.5, .8)
    for f, g, q in eq: z = peq(z, f, g, q)
    return sat(z * 1.2, 1.1) / 1.2


def export(tr, m, kbps=128):
    P = N(PRE); out = np.concatenate([m[-P:], m, m[:P]], 0)
    out = fadeio(out, .002, .002)                                       # only the outer pads get faded
    path = os.path.join(OUT, tr.name + '.mp3'); write_mp3(path, out, kbps)
    return path


# ======================================================================================
def menu():
    tr = Track('menu', 104, 24, 104); r = tr.rng
    CH = [  # bass root, pad voicing, ostinato root, braam notes
        (38, [50, 53, 57, 62], 50, [38, 45, 50]),   # Dm
        (34, [50, 53, 58, 62], 46, [34, 41, 46]),   # Bb
        (31, [50, 55, 58, 62], 43, [31, 38, 43]),   # Gm
        (33, [49, 52, 57, 64], 45, [33, 40, 45])]   # A
    OST = [0, 0, 12, 0, 0, 7, 0, 12, 0, 0, 12, 0, 7, 0, 12, 7]; ACC = {0, 3, 6, 8, 11, 14}
    MOTIF = [(62, 0, 1.5), (65, 1.5, .5), (69, 2, 2), (67, 4, 1), (65, 5, 1), (64, 6, 1), (65, 7, 1),
             (62, 8, 3), (65, 11, 1), (62, 12, 1.5), (58, 13.5, .5), (62, 14, 2),
             (67, 16, 1.5), (70, 17.5, .5), (74, 18, 2), (72, 20, 1), (70, 21, 1), (69, 22, 1), (67, 23, 1),
             (69, 24, 3), (73, 27, 1), (76, 28, 2), (73, 30, 1), (69, 31, 1)]
    for bar in range(24):
        sec = bar // 8; root, voic, oroot, bnotes = CH[(bar // 2) % 4]; first = bar % 2 == 0
        last = bar == 23
        # --- spiccato ostinato
        for s, o in enumerate(OST):
            if last and s >= 12: break
            v = (1.0 if s in ACC else .6) * (.75, .9, 1.0)[sec]
            tr.add('strings', spic(r, oroot + o, tr.hv(v), (.45, .7, 1.0)[sec]), bar, s / 4, 1.0)
            if sec == 2 or (sec == 1 and s % 2 == 0): tr.add('violins', spic(r, oroot + o + 12 + (12 if sec == 2 and o == 0 else 0), tr.hv(v * .85), 1.0, .16), bar, s / 4, 1.0, .25)
        # --- low string sustain + high pad, one chord per 2 bars
        if first:
            tr.add('lowstr', pad(r, [root, root + 12], tr.sb * 8 - .1, .35, .25, .6), bar)
            tr.add('pad', pad(r, voic if sec else voic[:2], tr.sb * 8 - .1, (.45, .7, .9)[sec], .9, 1.0), bar)
        # --- taiko ensemble (16th-step grid)
        big = {0: [0], 1: [0, 8], 2: [0, 3, 6, 8, 11, 12, 14]}[sec] if not (sec == 0 and not first) else ([] if bar % 4 == 3 else [0])
        mids = {0: [10, 14], 1: [3, 6, 10, 11, 14, 15], 2: [2, 5, 7, 10, 13, 15]}[sec]
        if sec == 0 and bar < 2: mids = []
        if last: big, mids = [0, 3, 6, 8], [10, 11]
        for s in big: tr.add('taiko', taiko(r, 54 if s == 0 else 62, tr.hv(1.0 if s == 0 else .78)), bar, s / 4, 1.0, r.uniform(-.15, .15))
        for s in mids: tr.add('mid', drum_mid(r, 128 + 22 * (s % 3), tr.hv(.75 if s % 4 else .9)), bar, s / 4, 1.0, (-.45, .45)[s % 2])
        if bar in (7, 15):                                                   # ensemble roll into the next section
            for s in range(8, 16): tr.add('mid', drum_mid(r, 150, .35 + .65 * (s - 8) / 7), bar, s / 4, 1.0, (-.4, .4)[s % 2])
        # --- shaker / pulse
        if sec >= 1 and not last:
            for s in range(0, 16, 2 if sec == 1 else 1): tr.add('perc', shaker(r, tr.hv(.9 if s % 4 == 2 else .55)), bar, s / 4, 1.0, .3)
        # --- braams and impacts
        if bar in (0, 8, 16) or (sec == 2 and first):
            tr.add('braam', braam(r, bnotes, tr.sb * (7.5 if bar in (0, 8, 16) else 3.5), 1.0 if sec == 2 else .8), bar, 0, 1.0, human=0)
        if bar in (0, 8, 16): tr.add('impact', impact(r, 1.0 if bar == 0 else .8), bar, 0, 1.0, human=0)
        # --- motif: keys hint (A), horns (B), horns + octave (C)
        ph = bar % 8
        for m, st, d in MOTIF:
            if int(st // 4) != ph: continue
            b2, bt = bar, st - ph * 4
            if sec == 0 and ph in (0, 1, 4, 5): tr.add('keys', keys(r, m + 12, tr.hv(.8), 3.0), b2, bt, 1.0, .2)
            if sec >= 1: tr.add('horn', horn(r, m, d * tr.sb * .96, tr.hv(.85 if sec == 1 else 1.0)), b2, bt, 1.0, -.1, human=.006)
            if sec == 2: tr.add('horn', horn(r, m - 12, d * tr.sb * .96, tr.hv(.8)), b2, bt, .7, .15, human=.006)
    tr.add('fx', swell(r, tr.sb * 4, 3000), 7, 0, .7, human=0)
    tr.add('fx', swell(r, tr.sb * 4, 3000), 15, 0, .8, human=0)
    tr.add('fx', riser(r, tr.sb * 4, 250, 9000, 50), 23, 0, 1.0, human=0)
    levels = dict(violins=-24, taiko=-17, mid=-21, braam=-17, impact=-17, strings=-19, lowstr=-22, pad=-24, horn=-18, keys=-25, perc=-27, fx=-23)
    sends = dict(violins=.3, taiko=.3, mid=.25, braam=.2, impact=.35, strings=.22, lowstr=.15, pad=.45, horn=.35, keys=.6, perc=.2, fx=.3)
    fx = dict(taiko=lambda z: sat(z / np.max(np.abs(z)) * 1.6, 1.0) * np.max(np.abs(z)),
              strings=lambda z: peq(hp(z, 70, 2), 450, 1.5, 1.0))
    m = mixdown(tr, levels, sends, 2.6, -16.0, [(2500, 2.5, .6), (7000, 2.5, .6), (11000, 1.5, .7)], fx)
    return tr, m


def combat():
    tr = Track('combat', 128, 16, 128); r = tr.rng
    CH = [(40, [52, 55, 59, 64], 52, [40, 47, 52]),    # Em
          (36, [52, 55, 60, 64], 48, [36, 43, 48]),    # C
          (33, [52, 57, 60, 64], 45, [33, 40, 45]),    # Am
          (35, [51, 54, 59, 63], 47, [35, 42, 47])]    # B
    OST = [0, 12, 0, 7, 0, 12, 0, 7, 0, 12, 0, 7, 12, 7, 0, 12]
    BASS = [(0, 0), (2, 0), (3, 12), (4, 0), (6, 0), (7, 0), (8, 0), (10, 0), (11, 12), (12, 0), (14, 0), (15, 7)]
    MOTIF = [(62, 0, 1.5), (65, 1.5, .5), (69, 2, 2), (67, 4, 1), (65, 5, 1), (64, 6, 1), (65, 7, 1),
             (62, 8, 3), (65, 11, 1), (62, 12, 1.5), (58, 13.5, .5), (62, 14, 2),
             (67, 16, 1.5), (70, 17.5, .5), (74, 18, 2), (72, 20, 1), (70, 21, 1), (69, 22, 1), (67, 23, 1),
             (69, 24, 3), (73, 27, 1), (76, 28, 2), (73, 30, 1), (69, 31, 1)]
    for bar in range(16):
        sec = bar // 8; root, voic, oroot, bnotes = CH[(bar // 2) % 4]; first = bar % 2 == 0; last = bar == 15
        kicks = [0, 7, 8] + ([11, 14] if not first else [])
        if last: kicks = [0, 7, 8, 10]
        for s in kicks: tr.add('kick', kick(r, tr.hv(1.0 if s in (0, 8) else .85)), bar, s / 4, 1.0, human=.002)
        for s in (4, 12):
            if not (last and s == 12): tr.add('snare', snare(r, tr.hv(1.0)), bar, s / 4, 1.0, human=.002)
        if last:
            for s in (13, 14, 15): tr.add('snare', snare(r, .45 + .2 * (s - 13)), bar, s / 4, 1.0, human=.002)
        for s in range(16):
            if last and s >= 12: break
            tr.add('hats', hat(r, tr.hv(.9 if s % 4 == 2 else .5), open_=(s % 8 == 6 and sec == 1)), bar, s / 4, 1.0, .25, human=.003)
            if s % 2 == 1: tr.add('shk', shaker(r, tr.hv(.7)), bar, s / 4, 1.0, -.35, human=.004)
        # bass gallop, ducked by the kick (sidechain feel)
        for s, o in BASS:
            if last and s >= 12: break
            tr.add('bass', bass(r, root + o, tr.sb / 4 * (1.6 if s in (0, 8) else .9), tr.hv(1.0 if s % 4 == 0 else .7)), bar, s / 4, 1.0, human=.002)
        # ostinato
        for s, o in enumerate(OST):
            if last and s >= 12: break
            tr.add('strings', spic(r, oroot + o, tr.hv(1.0 if s % 4 == 0 else .65), .55, .16), bar, s / 4, 1.0)
        # taiko on chord changes, ensemble fills
        if first: tr.add('taiko', taiko(r, 52, 1.0), bar, 0, 1.0)
        if bar in (7, 15):
            for s in range(0, 12, 2): tr.add('taiko', taiko(r, 60, .5 + .5 * s / 10, .7), bar, s / 4, .8, (-.3, .3)[s // 2 % 2])
        # braam stabs: "dun ... dun"
        if first:
            tr.add('braam', braam(r, bnotes, .32, .9, .06, 1600), bar, 0, 1.0, human=0)
            tr.add('braam', braam(r, bnotes, .32, .75, .06, 1300), bar, .75, .8, human=0)
        if sec == 1:
            if first: tr.add('pad', pad(r, voic, tr.sb * 8 - .1, .5, .6, .8), bar)
            ph = bar % 8
            for m, st, d in MOTIF:
                if int(st // 4) == ph: tr.add('horn', horn(r, m + 2 - 12, d * tr.sb * .95, tr.hv(.9)), bar, st - ph * 4, 1.0, -.1, human=.005)
        if bar in (4, 12): tr.add('anvil', anvil(r, .9, 520), bar, 0, 1.0, .35)
    tr.add('fx', riser(r, tr.sb * 4, 300, 8000, 52), 15, 0, 1.0, human=0)
    tr.add('fx', swell(r, tr.sb * 2, 3500), 7, 2, .7, human=0)
    tr.add('fx', impact(r, .9, 58, 2.0), 0, 0, 1.0, human=0)
    tr.add('fx', impact(r, .7, 58, 2.0), 8, 0, .8, human=0)
    levels = dict(kick=-17, snare=-20, hats=-25, shk=-29, bass=-18, strings=-19, taiko=-17, braam=-17, horn=-20, pad=-26, anvil=-27, fx=-22)
    sends = dict(kick=.05, snare=.2, hats=.08, shk=.15, bass=0, strings=.15, taiko=.25, braam=.15, horn=.3, pad=.4, anvil=.35, fx=.25)
    # sidechain: bass and strings dip after every kick
    kick_env = np.zeros(tr.L)
    for bar in range(16):
        for s in ([0, 7, 8] + ([11, 14] if bar % 2 else [])): kick_env[N(tr.t(bar, s / 4))] = 1
    sc = 1 - .55 * np.convolve(kick_env, np.exp(-T(N(.18)) / .06))[:tr.L]
    sc = np.minimum(1, np.maximum(.3, sc))
    fx = dict(bass=lambda z: z * np.tile(sc, 3)[:, None],
              strings=lambda z: z * np.tile(.4 + .6 * sc, 3)[:, None],
              snare=lambda z: peq(z, 2500, -5, .8))
    # 1-4 kHz carved out so gunfire stays on top
    m = mixdown(tr, levels, sends, 1.5, -16.0, [(1700, -3, .8), (2800, -4.5, .7), (4200, -2.5, .9), (8000, 2, .6)], fx)
    return tr, m


def calm():
    tr = Track('calm', 128, 16, 64); r = tr.rng
    CH = [(28, [52, 55, 59, 66], 40), (24, [52, 55, 59, 64], 36), (33, [52, 57, 60, 71], 45), (35, [52, 54, 59, 64], 47)]
    for bar in range(16):
        root, voic, broot = CH[(bar // 2) % 4]; q4 = bar % 2 == 0      # same 2-bar chord rhythm as combat: they crossfade in harmony
        if q4:
            tr.add('drone', drone(r, root + 12, tr.sb * 8 + .2, .5), bar, 0, 1.0, human=0)
            tr.add('pad', pad(r, voic, tr.sb * 8 - .2, .35, 1.2, 1.4), bar)
        for s in range(0, 16, 2):
            if bar == 15 and s >= 12: break
            tr.add('pulse', bass(r, broot + (12 if s % 8 == 6 else 0), tr.sb / 2 * .8, tr.hv(.6 if s % 4 else .8), 90, 260, .3), bar, s / 4, 1.0, human=.002)
        for s in range(0, 16, 4): tr.add('tick', tick(r, tr.hv(.8), 1500), bar, s / 4, 1.0, .4, human=.002)
        for s in range(2, 16, 4): tr.add('tick', tick(r, tr.hv(.4), 2100), bar, s / 4, 1.0, -.4, human=.002)
        if bar % 2 == 0:                                                       # heartbeat-like low drum
            tr.add('taiko', taiko(r, 50, .8, .8), bar, 0, 1.0, human=0); tr.add('taiko', taiko(r, 54, .5, .7), bar, .5, 1.0, human=0)
        if bar >= 8 and q4: tr.add('trem', tremolo_strings(r, [voic[-1] + 12, voic[1] + 12], tr.sb * 8 - .3), bar)
    for st, m in [(0, 64), (1.5, 67), (2, 71), (4, 69), (8, 64), (11, 67), (12, 64)]:
        tr.add('keys', keys(r, m + 12, .7, 3.5), 8 + int(st // 4), st % 4, 1.0, .25)
    for b in (3, 7, 11): tr.add('fx', swell(r, tr.sb * 4, 2500), b, 0, .6, human=0)   # into bars 4, 8, 12
    tr.add('fx', riser(r, tr.sb * 2, 400, 5000), 15, 2, .7, human=0)
    levels = dict(drone=-21, pad=-21, pulse=-22, tick=-31, taiko=-20, trem=-28, keys=-24, fx=-27)
    sends = dict(drone=.1, pad=.5, pulse=.15, tick=.25, taiko=.35, trem=.5, keys=.7, fx=.3)
    m = mixdown(tr, levels, sends, 3.0, -18.0, [(1800, -3, .7), (3000, -3, .8)])
    return tr, m


if __name__ == '__main__':
    names = sys.argv[1:] or ['menu', 'combat', 'calm']; meta = {}
    for nm in names:
        tr, m = globals()[nm]()
        path = export(tr, m)
        meta[nm] = dict(loop=tr.L / SR, pre=PRE, samples=tr.L, bpm=tr.bpm, lufs=round(lufs(m), 2), tp=round(true_peak(m), 2),
                        bands=band_split(m), kb=round(os.path.getsize(path) / 1024))
        print(nm, json.dumps(meta[nm]))
