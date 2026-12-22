# Makes every weapon, reload and impact sound of Room Wars from nothing (no recordings, so no licences): python3 make.py
# A shot is built the way a real one reaches your ear: supersonic crack, muzzle blast, a chest thump, the action moving,
# and the room answering. The thump is driven into soft clipping, because a phone speaker can't play 50 Hz but it can play
# the overtones at 100-400 Hz that make the ear hear 50 Hz.
import numpy as np, subprocess, os, sys
from scipy.signal import butter, sosfilt, fftconvolve
SR = 44100; OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/Assets/Resources/Audio')
R = np.random.default_rng(7)
def T(s): return np.arange(int(SR * s)) / SR
def bp(x, lo=None, hi=None, o=2):
    if lo and hi: s = butter(o, [lo, hi], 'band', fs=SR, output='sos')
    elif lo: s = butter(o, lo, 'high', fs=SR, output='sos')
    else: s = butter(o, hi, 'low', fs=SR, output='sos')
    return sosfilt(s, x)
def noise(s): return R.standard_normal(int(SR * s))
def pad(x, n): return np.pad(x, (0, max(0, n - len(x))))[:n]
def add(a, b, at=0, g=1):
    i = int(at * SR); n = max(len(a), i + len(b)); o = pad(a, n).copy(); o[i:i + len(b)] += b * g; return o
def norm(x, p=.97): return x / (np.abs(x).max() + 1e-9) * p
def sat(x, k): return np.tanh(x * k) / np.tanh(k)
def fade(x, s=.01): n = int(s * SR); x = x.copy(); x[-n:] *= np.linspace(1, 0, n); return x
def env(s, a, d): t = T(s); return np.minimum(1, t / max(a, 1e-5)) * np.exp(-t / d)
# struck metal or plastic: a handful of ringing modes
def ring(s, fs, ds, gs, click=.4):
    t = T(s); y = sum(g * np.sin(2 * np.pi * f * (1 + R.uniform(-.015, .015)) * t + R.uniform(0, 6)) * np.exp(-t / d) for f, d, g in zip(fs, ds, gs))
    return y + click * noise(s) * np.exp(-t / .0012)
def clack(size=1, bright=1, s=.12):          # steel on steel; size 1 = rifle bolt
    f = np.array([780, 1430, 2290, 3310, 4720, 6480]) / size; d = np.array([.028, .02, .015, .011, .008, .005]) * size
    y = ring(s, f, d, np.array([.9, .8, .7, .55 * bright, .45 * bright, .3 * bright]), .8 * bright); y += 1.2 * np.sin(2 * np.pi * 210 / size * T(s)) * env(s, .0005, .018); return norm(y)
def thunk(f=170, d=.035, s=.18): t = T(s); return norm(np.sin(2 * np.pi * (f * np.exp(-t * 6)) * t) * env(s, .0006, d) + .35 * bp(noise(s), 200, 1400) * env(s, .0005, d * .5))
def scrape(s, lo=1800, hi=5200, rough=70):   # a part sliding in its rails
    x = bp(noise(s), lo, hi); t = T(s); w = .6 + .4 * np.abs(np.interp(t, np.linspace(0, s, max(4, int(rough * s) + 2)), R.uniform(0, 1, max(4, int(rough * s) + 2)))); return norm(x * w * np.sin(np.pi * np.minimum(1, t / s)) ** .6)
# room answer: early slaps off the walls, then a dark falling tail
def room(s, dark=2600, size=1.0, early=6):
    t = T(s); n = noise(s) * np.exp(-t / (s / 5)); lo = bp(n, 60, 500) * 1.6; mid = bp(n, 500, dark) * np.exp(-t / (s / 9)); y = (lo + mid) * np.minimum(1, t / .012) * .5
    for i in range(early): d = size * (.011 + .013 * i + R.uniform(0, .007)); y[int(d * SR)] += (.9 ** i) * R.choice([-1, 1]) * 5
    return bp(y, 45)
def shot(blast=3.2, body=.055, crack=1, sub=(150, 46), subd=.12, subg=1.0, bright=1.0, mech=.35, size=1.0, s=.55, drive=2.2, roomg=.22, second=0, mix=(17, 33, 27, 17, 6)):
    t = T(s)
    # muzzle blast: a sharp push and a slower pull (Friedlander), made rough by noise
    tb = blast / 1000; fr = (1 - t / tb) * np.exp(-1.1 * t / tb); fr[t > tb * 6] = 0; bl = bp(fr, None, 5200) * 1.0
    nz = bp(noise(s), 140, 3400) * env(s, .0004, body) + .55 * bp(noise(s), 2400, 9500) * env(s, .0002, body * .33) * bright
    cr = bp(noise(s), 3200, None) * env(s, .00008, .0032) * crack
    ph = 2 * np.pi * np.cumsum(sub[1] + (sub[0] - sub[1]) * np.exp(-t / .028)) / SR; d2 = subd * .42; th = np.sin(ph) * env(s, .0012, d2)
    rumble = bp(noise(s), 45, 170, 1); rumble = rumble / np.abs(rumble).max() * (env(s, .002, d2 * 1.5) + .22 * env(s, .02, subd * 1.3)); low = sat(th * .8 + rumble * 1.3, 2.4)
    y = 1.25 * bl / (np.abs(bl).max()) + 1.0 * nz / np.abs(nz).max() + .8 * cr / max(1e-6, np.abs(cr).max()) + subg * 1.25 * low
    y = sat(y * .62, drive)
    if second: y = add(y, sat(low, 2) * .5, second)
    if mech: y = add(y, clack(size) * mech, .034 + .012 * size) ; y = add(y, clack(size * .9) * mech * .7, .072 + .018 * size)
    r = fftconvolve(y, room(.42, 2400, size))[:len(y)]; y = pad(y, len(r)) + roomg * r / np.abs(r).max()
    return fade(norm(sat(norm(balance(y, mix), 1) * 1.25, 1.35)), .06)
# share of the energy in each band: sub, bass, low-mid, mid, top. The overtones (90-900 Hz) carry the weight on a phone speaker
EDGE = [90, 250, 900, 3500]
def balance(y, want):
    lo = y; parts = []
    for e in EDGE: b = bp(lo, None, e, 4); parts.append(b); lo = lo - b
    parts.append(lo); w = np.array(want) / sum(want)
    # overtones of the thump: driven bass, so the ear fills in the deep note
    h = bp(sat(norm(parts[0] + parts[1], 1), 4.5), 160, 900); parts[2] = norm(parts[2], 1) + .8 * norm(h, 1)
    return sum(p / np.sqrt((p ** 2).sum() + 1e-12) * np.sqrt(k) for p, k in zip(parts, w))
def tail(s, dark, g=1): t = T(s); x = balance(room(s, dark, 1.6, 9), (8, 34, 34, 20, 4)); return fade(norm(x * np.minimum(1, t / .03)) * g, .2)
def stereo(x, w=.0007): d = int(w * SR); hi = bp(x, 900); lo = x - hi; return np.stack([lo + hi, lo + pad(np.concatenate([np.zeros(d), hi]), len(x)) * .94], 1)
def save(name, x, st=False, q='160k'):
    x = np.asarray(x, dtype=np.float64); x = stereo(x) if st else x; raw = (np.clip(x, -1, 1) * 32767).astype('<i2').tobytes(); ch = 2 if st else 1
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 's16le', '-ar', str(SR), '-ac', str(ch), '-i', '-', '-c:a', 'libvorbis', '-q:a', '6', os.path.join(OUT, name + '.ogg')], input=raw, check=True)
    old = os.path.join(OUT, name + '.mp3'); os.path.exists(old) and os.remove(old); done.append((name, x if not st else x[:, 0]))
done = []
def bal(x, m): return norm(sat(norm(balance(x, m), 1), 1.3))
G = dict(
    pistol=dict(mix=(8, 31, 30, 22, 9), blast=2.4, body=.038, sub=(185, 62), subd=.075, crack=.8, bright=1.1, mech=.42, size=.72, s=.42),
    magnum=dict(mix=(20, 34, 25, 15, 6), blast=4.2, body=.07, sub=(150, 44), subd=.15, crack=1.1, subg=1.25, mech=.4, size=.95, s=.62, drive=2.8),
    smg=dict(mix=(7, 30, 31, 23, 9), blast=2.1, body=.032, sub=(175, 66), subd=.055, crack=.7, bright=1.15, mech=.5, size=.78, s=.34),
    spectre=dict(mix=(12, 40, 32, 13, 3), blast=1.6, body=.03, sub=(130, 58), subd=.06, crack=.12, bright=.35, mech=.75, size=.78, s=.32, drive=1.5, roomg=.08, subg=.8),
    rifle=dict(mix=(14, 32, 28, 19, 7), blast=3.0, body=.05, sub=(160, 50), subd=.095, crack=1.15, mech=.36, size=1, s=.46),
    burst=dict(mix=(11, 31, 29, 21, 8), blast=2.7, body=.043, sub=(170, 56), subd=.08, crack=1.2, bright=1.2, mech=.36, size=.95, s=.4),
    dmr=dict(mix=(19, 33, 26, 16, 6), blast=3.8, body=.066, sub=(145, 44), subd=.14, crack=1.3, subg=1.15, mech=.34, size=1.1, s=.62, drive=2.5),
    lmg=dict(mix=(19, 35, 26, 15, 5), blast=3.6, body=.056, sub=(140, 46), subd=.1, crack=1, subg=1.2, mech=.5, size=1.25, s=.46, drive=2.6),
    shotgun=dict(mix=(25, 36, 24, 11, 4), blast=5.4, body=.095, sub=(130, 40), subd=.19, crack=.7, subg=1.4, bright=.8, mech=.2, size=1.2, s=.78, drive=3.0),
    riot=dict(mix=(22, 36, 25, 12, 5), blast=4.8, body=.08, sub=(138, 43), subd=.15, crack=.75, subg=1.3, bright=.85, mech=.45, size=1.15, s=.62, drive=2.8),
    sniper=dict(mix=(26, 34, 22, 13, 5), blast=5.2, body=.1, sub=(135, 38), subd=.24, crack=1.6, subg=1.4, mech=.15, size=1.3, s=1.0, drive=3.0, roomg=.3),
    goliath=dict(mix=(32, 34, 20, 10, 4), blast=7.2, body=.14, sub=(120, 32), subd=.34, crack=1.8, subg=1.6, bright=.9, mech=.18, size=1.6, s=1.3, drive=3.4, roomg=.34, second=.05))
for g, k in G.items():
    for i in range(1, 5):
        q = dict(k); 
        for m in ('blast', 'body', 'subd'): q[m] = k[m] * R.uniform(.93, 1.07)
        save(f'g_{g}{i}', shot(**q), True)
save('tail_light', tail(.7, 2600), True); save('tail_mid', tail(1.1, 2000), True); save('tail_big', tail(1.9, 1500), True); save('tail_quiet', tail(.45, 1200) * .5, True)
# ---- hands and steel
z = lambda s: np.zeros(int(SR * s))
save('mag_release', norm(add(clack(.55, 1.2, .07) * .7, thunk(260, .012, .06), .004, .5)) * .7)
save('mag_out', norm(add(add(scrape(.11, 900, 3600) * .55, clack(.8, .8) * .8, .075), thunk(190, .02, .1), .08, .7)) * .9)
save('mag_touch', norm(add(clack(.7, .7, .06) * .5, scrape(.05, 900, 3000), .01, .5)) * .6)
save('mag_in', bal(sat(add(add(add(scrape(.07, 800, 3200) * .5, thunk(135, .045, .22) * 1.5, .055), clack(1.1, 1.0, .16) * 1.0, .058), clack(.6, 1.2, .08) * .45, .1), 1.6), (6, 32, 26, 28, 8)))
save('mag_slap', bal(sat(add(bp(noise(.12), 180, 1500) * env(.12, .0006, .016) * 1.4, thunk(115, .05, .2), 0, 1.0) + pad(clack(1, .6, .1) * .35, int(SR * .2)), 1.5), (8, 38, 30, 19, 5)))
d = z(.7)
for a, g in ((0, 1), (.13, .6), (.21, .38), (.26, .22), (.3, .14)): d = add(d, clack(R.uniform(.85, 1.15), .8, .1) * .8 + pad(thunk(230, .014, .08), int(SR * .1)) * .7, a, g)
save('mag_drop', norm(d) * .8)
save('rack_back', norm(add(add(clack(.9, 1) * .5, scrape(.12, 1500, 5200, 90), .012, .8), clack(1.15, 1, .14), .115, 1.0)) * .95)
sp = T(.16); spring = np.sin(2 * np.pi * (2100 + 500 * np.sin(2 * np.pi * 34 * sp)) * sp) * np.exp(-sp / .05) * .12
save('rack_fwd', bal(sat(add(add(scrape(.05, 1400, 4600, 90) * .5, clack(1.25, 1.1, .2) * 1.2, .042), thunk(150, .035, .2), .044, 1.0) + pad(spring, int(SR * .244)), 1.6), (5, 26, 26, 32, 11)))
save('rack', norm(add(add(scrape(.09, 1500, 5000) * .7, clack(1.1), .08), clack(1.25, 1.1), .19)))
save('bolt_up', norm(add(clack(.75, 1, .1) * .7, scrape(.06, 1200, 4000), .015, .5)) * .8)
save('pump_back', bal(sat(add(add(scrape(.11, 700, 3400, 60), clack(1.4, .9, .18) * 1.2, .1), thunk(140, .035, .18), .1, .9), 1.5), (6, 28, 27, 29, 10)))
save('pump_fwd', bal(sat(add(add(scrape(.09, 800, 3800, 60), clack(1.5, 1.0, .2) * 1.3, .085), thunk(118, .05, .22), .086, 1.1), 1.6), (8, 32, 27, 25, 8)))
c = T(.26); save('cloth', norm(bp(noise(.26), 500, 3800) * np.sin(np.pi * c / .26) ** 1.5 * (.6 + .4 * np.sin(2 * np.pi * 21 * c) ** 2)) * .5)
save('draw', norm(add(add(bp(noise(.2), 500, 3500) * np.sin(np.pi * T(.2) / .2) ** 1.5 * .5, clack(1, .9), .11), thunk(170, .03), .112, .7)) * .9)
save('dryfire', norm(add(clack(.6, 1.2, .07), clack(.85, .8, .08), .022, .5)) * .8); save('pin', norm(clack(.5, 1.4, .08)) * .6)
# ---- hits
def grit(s, n, lo=1200, hi=6500):            # crumbs falling after a wall hit
    y = z(s + .02)
    for _ in range(n): a = R.uniform(.03, s) ; y = add(y, bp(noise(.012), lo, hi) * env(.012, .0002, .003), a, R.uniform(.15, .8) * (1 - a / s) ** 1.2)
    return y
for i in range(1, 4):
    save(f'imp_wall{i}', bal(sat(add(add(bp(noise(.18), 300, 4200) * env(.18, .0002, .018 * R.uniform(.8, 1.3)), thunk(R.uniform(130, 175), .03), 0, .9), grit(.38, 26) * .35, 0), 1.7), (5, 24, 28, 30, 13)))
    save(f'imp_floor{i}', bal(sat(add(add(bp(noise(.16), 160, 2400) * env(.16, .0003, .022), thunk(R.uniform(85, 115), .05), 0, 1.2), grit(.3, 14, 700, 4200) * .3, 0), 1.7), (14, 34, 28, 18, 6)))
    save(f'imp_wood{i}', norm(sat(add(ring(.2, np.array([310, 560, 930, 1480]) * R.uniform(.88, 1.12), [.03, .022, .014, .009], [1, .8, .5, .35], .9), bp(noise(.1), 900, 4500) * env(.1, .0002, .008), 0, .7), 1.6)))
    f = R.uniform(.85, 1.2); save(f'metal{i}', norm(add(ring(.4, np.array([620, 1170, 1890, 2760, 4050, 5700]) * f, [.11, .13, .09, .06, .04, .02], [.5, .8, .9, .7, .4, .3], 1.2), thunk(200, .015), 0, .6)) * .9)
    # a person: a dull, close thud in a padded vest and a short digital zap, nothing wet
    zz = T(.16); zap = np.sin(2 * np.pi * np.cumsum(2300 * np.exp(-zz * 14) + 500) / SR) * np.exp(-zz / .035)
    save(f'imp_body{i}', bal(sat(add(add(thunk(R.uniform(82, 100), .06, .24) * 1.5, bp(noise(.09), 150, 900) * env(.09, .0008, .02), 0, 1.4), zap * .28, .006), 1.8), (18, 40, 24, 16, 2)))
    save(f'imp_far{i}', norm(bp(add(bp(noise(.22), 120, 1300) * env(.22, .002, .03), thunk(R.uniform(110, 150), .045), .004, .9), 70, 1900)) * .7)
for i in (1, 2, 3):
    t = T(.55); f0 = R.uniform(2600, 4200); fr = f0 * np.exp(-t * R.uniform(1.6, 3)) * (1 + .012 * np.sin(2 * np.pi * R.uniform(28, 55) * t)); save(f'ric{i}', norm(np.sin(2 * np.pi * np.cumsum(fr) / SR) * np.exp(-t / .16) * np.minimum(1, t / .004) + .25 * bp(noise(.55), 2500, 8000) * np.exp(-t / .03)) * .6)
save('imp_head', norm(sat(add(thunk(150, .03), ring(.35, [1870, 2790, 4210], [.09, .07, .04], [1, .7, .4], .6), 0, .8), 1.5)))
# ---- hit markers and screens
t = T(.05); save('hm_hit', norm(np.sin(2 * np.pi * 1250 * t) * np.exp(-t / .008) + .7 * bp(noise(.05), 2500, 7000) * np.exp(-t / .004)) * .8)
t = T(.22); save('hm_head', norm(sum(np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, d in ((2093, .05), (3136, .06), (4186, .035))) + .8 * bp(noise(.22), 3000, 9000) * np.exp(-t / .004)) * .85)
t = T(.4); save('hm_kill', norm(sat(pad(thunk(95, .09, .3), len(t)) * 1.4 + sum(np.sin(2 * np.pi * f * t) * np.exp(-t / .07) * .4 for f in (784, 1175, 1568)) + .6 * bp(noise(.4), 2000, 8000) * np.exp(-t / .01), 1.4)))
def ui(fs, s=.09, d=.02, g=.6): t = T(s); return norm(sum(np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f in fs) + .5 * bp(noise(s), 2500, 8000) * np.exp(-t / .003)) * g
save('tap', ui([1480, 2220])); save('back', ui([980, 740], .1)); a = add(ui([880], .1, .03, .5), ui([1320, 1980], .24, .07, .8), .055); save('confirm', norm(add(a, thunk(110, .05), .055, .7)) * .9)
def radio(s, lvl=1): return bp(noise(s), 700, 3000) * lvl
t = T(.16); save('radio_on', norm(add(add(ui([1900], .05, .012, .5), radio(.12) * np.linspace(1, .3, int(SR * .12)) * .25, .03), ui([1250], .04, .01, .35), .1)) * .6)
save('radio_off', norm(add(radio(.1) * np.linspace(.4, 1, int(SR * .1)) * .25, ui([900], .06, .014, .6), .09)) * .55)
def talk(n):                                 # a radio voice you can't make out: a filtered buzz with speech-like syllables
    y = z(.02)
    for _ in range(n): s = R.uniform(.07, .16); t = T(s); f = R.uniform(105, 165) * (1 + .1 * np.sin(2 * np.pi * 3 * t)); b = np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * .6 + .25 * noise(s); f1, f2 = R.uniform(350, 800), R.uniform(1000, 2300); v = bp(b, f1 * .75, f1 * 1.3) + .8 * bp(b, f2 * .8, f2 * 1.2); y = add(y, v / np.abs(v).max() * np.sin(np.pi * t / s) ** .5, len(y) / SR + R.uniform(-.005, .045))
    return norm(sat(bp(y, 450, 2900) * 3 + .02 * noise(len(y) / SR)[:len(y)], 1.8)) * .5
for i in range(1, 5): save(f'radio{i}', talk(9 + i))
save('pickup', norm(add(ui([1046, 1568], .16, .05, .7), ui([2093], .2, .06, .6), .07)) * .8)
if '-v' in sys.argv:
    for n, x in done:
        X = np.abs(np.fft.rfft(x, 1 << 17)) ** 2; f = np.fft.rfftfreq(1 << 17, 1 / SR); tot = X[f < 16000].sum(); b = lambda a, c: 100 * X[(f >= a) & (f < c)].sum() / tot
        if n[-1] in '1tdgnr' or n.startswith('tail'): print(f'{n:14s} {len(x)/SR:.2f}s  sub<90 {b(20,90):3.0f}%  bass90-250 {b(90,250):3.0f}%  low-mid {b(250,900):3.0f}%  mid {b(900,3500):3.0f}%  top {b(3500,16000):3.0f}%  rms {np.sqrt((x[:int(.12*SR)]**2).mean()):.2f}')
print(len(done), 'sounds')
