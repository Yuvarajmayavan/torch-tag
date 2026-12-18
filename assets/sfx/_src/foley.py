# Mechanical foley, explosions and sci-fi processing for Torch Tag.
import numpy as np
from dsp import *
from guns import pk, master


def finish(x, ceiling=-1.3, gain_db=3.0, glue=0.0, hpf=60, room=0.0, seed=0):
    """Light room, high-pass, optional glue saturation, peak limit."""
    x = hp(x, hpf, 2)
    if room:
        rng = np.random.default_rng(seed + 999); y = x.copy()
        for d, g, f in [(.011, .35, 5000), (.023, .25, 3500), (.037, .18, 2500)]:
            place(y, lp(x, f, 2) * (1 + rng.uniform(-.1, .1)), d, g * room)
        x = y
    x = pk(x)
    if glue: x = pk(sat(x * glue, 1.0))
    return limiter(x * 10 ** (gain_db / 20), ceiling, 1.0, 40)


def canvas(sec): return np.zeros(N(sec))


# ---------- guns: after-shot mechanics ----------
def pump(seed=1):
    r = np.random.default_rng(seed); x = canvas(.42)
    place(x, slide(r, .055, 700, 4500, 1, 60), 0.0, .45)              # forend back (polymer on steel tube)
    place(x, clack(r, .09, 1150, 1, .02, .5, 170, .6), .055, 1.0)      # hits the rear stop
    place(x, metal_click(r, .05, 4200, 1, .02, 1.0), .07, .18)         # spent shell flicks out
    place(x, slide(r, .045, 800, 5000, 1, 70), .12, .5)               # forend forward
    place(x, clack(r, .11, 950, 1, .026, .7, 150, .7), .165, 1.15)     # slams home
    return finish(x, -1.3, 4, 1.6, 90, .8, seed)


def bolt(seed=2):
    r = np.random.default_rng(seed); x = canvas(.72)
    place(x, metal_click(r, .04, 2600, 1, .012), 0.0, .55)             # bolt handle lifts
    place(x, slide(r, .1, 1800, 8000, 1, 90), .05, .45)                # bolt drawn back
    place(x, clack(r, .07, 1500, 1, .015, .3, 220, .8), .15, .8)       # rear stop
    ping = modes(r, N(.16), [(4700, 1, .05), (7300, .6, .035), (10400, .3, .02)])
    place(x, ping * .25, .2, 1)                                        # brass casing rings out
    place(x, slide(r, .09, 1800, 8000, 1, 90), .33, .45)               # bolt pushed forward
    place(x, clack(r, .1, 1100, 1, .024, .6, 160, .8), .42, 1.1)        # chambers the round
    place(x, metal_click(r, .05, 2200, 1, .018), .52, .8)              # handle locks down
    return finish(x, -1.3, 4, 1.5, 90, .8, seed)


def dryfire(seed=3):
    r = np.random.default_rng(seed); x = canvas(.12)
    place(x, metal_click(r, .03, 3600, 1, .006, 1.0), 0, .6)           # trigger break
    place(x, clack(r, .06, 1800, 1, .009, .35, 260, .9), .011, 1.0)    # striker falls on empty chamber
    return finish(x, -1.5, 3, 1.4, 150, .5, seed)


def draw(seed=4):
    r = np.random.default_rng(seed); x = canvas(.38)
    cloth = lp(bp(r.standard_normal(N(.16)), 300, 3000, 2), 2500) * np.sin(np.pi * np.linspace(0, 1, N(.16))) ** 2
    place(x, pk(cloth), 0, .35)
    place(x, slide(r, .06, 1500, 6000, 1, 50), .1, .35)
    place(x, clack(r, .08, 1300, 1, .018, .4, 200, .7), .17, .85)
    place(x, metal_click(r, .04, 3000, 1, .012), .24, .45)
    return finish(x, -1.5, 3, 1.3, 120, .6, seed)


def pin(seed=5):
    r = np.random.default_rng(seed); x = canvas(.4)
    place(x, slide(r, .05, 3000, 9000, 1, 120), 0, .5)                 # pin slides out of the fuse
    ring = modes(r, N(.3), [(3100, 1, .09), (5200, .6, .06), (8100, .35, .04)], phase0=True)
    place(x, ring, .045, .5)                                           # split ring chimes
    place(x, metal_click(r, .05, 1900, 1, .015), .05, .8)
    place(x, clack(r, .07, 1400, 1, .015, .2, 300, .8), .16, .7)       # spoon flips off
    return finish(x, -1.5, 3, 1.2, 200, .5, seed)


# ---------- reloads (timed to the game's reload lengths: rifle 2.0 s, shotgun 2.4 s, sniper 2.7 s) ----------
def reload_rifle(seed=6):
    r = np.random.default_rng(seed); x = canvas(1.9)
    place(x, metal_click(r, .04, 2800, 1, .01), .12, .55)              # mag release button
    place(x, slide(r, .14, 900, 5000, 1, 70), .15, .55)                # mag slides out
    place(x, clack(r, .09, 800, 1, .02, .4, 160, .3), .29, .45)        # clears the well
    place(x, slide(r, .12, 900, 5000, 1, 70), .78, .5)                 # new mag slides in
    place(x, clack(r, .13, 750, 1, .03, .9, 140, .9), .9, 1.2)         # seats with a hard clack
    place(x, metal_click(r, .04, 3200, 1, .01), .93, .5)               # catch snaps
    place(x, metal_click(r, .04, 2500, 1, .012), 1.32, .55)            # grab charging handle
    place(x, slide(r, .1, 1600, 8000, 1, 100), 1.34, .55)              # pull back
    place(x, clack(r, .14, 1050, 1, .03, .7, 170, 1.0), 1.47, 1.25)    # bolt slams forward
    return finish(x, -1.3, 4, 1.5, 90, .7, seed)


def reload_shotgun(seed=7):
    r = np.random.default_rng(seed); x = canvas(2.3)
    for i, t in enumerate([.18, .55, .92, 1.29]):                      # four shells thumbed into the tube
        place(x, slide(r, .06, 600, 3500, 1, 40), t, .45)
        place(x, clack(r, .08, 700 + 60 * i, 1, .02, .7, 180, .4), t + .055, .9)
        place(x, metal_click(r, .04, 3600, 1, .01), t + .07, .3)
    s = pump(seed + 50); place(x, s / np.max(np.abs(s)), 1.68, 1.15)
    return finish(x, -1.3, 4, 1.4, 90, .6, seed)


def reload_sniper(seed=8):
    r = np.random.default_rng(seed); x = canvas(2.6)
    place(x, metal_click(r, .04, 2600, 1, .012), .1, .6)               # bolt up
    place(x, slide(r, .11, 1800, 8000, 1, 90), .15, .45)               # bolt back
    place(x, clack(r, .07, 1500, 1, .015, .3, 220, .8), .26, .8)
    place(x, metal_click(r, .04, 2900, 1, .01), .62, .5)               # mag release
    place(x, slide(r, .15, 900, 5000, 1, 60), .65, .5)                 # mag out
    place(x, slide(r, .13, 900, 5000, 1, 60), 1.3, .5)                 # mag in
    place(x, clack(r, .13, 780, 1, .03, .9, 140, .9), 1.43, 1.2)       # seats
    place(x, slide(r, .1, 1800, 8000, 1, 90), 1.95, .45)               # bolt forward
    place(x, clack(r, .1, 1100, 1, .024, .6, 160, .8), 2.05, 1.15)     # chambers
    place(x, metal_click(r, .05, 2200, 1, .018), 2.17, .85)            # handle down
    return finish(x, -1.3, 4, 1.5, 90, .7, seed)



def reload_pistol(seed=9):
    """1.5 s pistol reload: mag release + drop, new mag in and seated, slide release (empty) at 1.1 s."""
    r = np.random.default_rng(seed); x = canvas(1.55)
    place(x, metal_click(r, .035, 3300, 1, .008), .06, .6)             # mag release button
    place(x, slide(r, .09, 1100, 6000, 1, 80), .08, .5)                # mag slides out
    place(x, clack(r, .06, 1300, 1, .012, .25, 240, .5), .2, .35)      # clears the grip
    place(x, slide(r, .09, 1100, 6000, 1, 80), .62, .5)                # new mag in
    place(x, clack(r, .1, 950, 1, .022, .8, 170, .9), .7, 1.15)        # palm seats it
    place(x, metal_click(r, .035, 3500, 1, .008), .72, .45)            # catch snaps
    place(x, metal_click(r, .035, 2900, 1, .01), 1.1, .55)             # slide grabbed / release pressed
    place(x, slide(r, .07, 1800, 9000, 1, 110), 1.12, .5)              # slide runs home
    place(x, clack(r, .1, 1250, 1, .02, .55, 190, 1.0), 1.19, 1.2)     # slams into battery
    return finish(x, -1.3, 4, 1.5, 90, .6, seed)


def rack_pistol(seed=10):
    """Slide rack on the draw: pull back, let go."""
    r = np.random.default_rng(seed); x = canvas(.4)
    place(x, metal_click(r, .03, 2700, 1, .01), 0, .5)
    place(x, slide(r, .08, 1600, 8000, 1, 100), .01, .55)
    place(x, metal_click(r, .03, 3600, 1, .008), .1, .4)
    place(x, slide(r, .05, 1800, 9000, 1, 110), .14, .45)
    place(x, clack(r, .09, 1200, 1, .018, .5, 200, .9), .19, 1.1)
    return finish(x, -1.4, 3.5, 1.4, 100, .5, seed)

# ---------- explosions ----------
def explosion(seed, size=1.0, length=3.2):
    r = np.random.default_rng(seed); L = N(length); dn = N(.7)
    dry = np.zeros(dn)
    place(dry, friedlander(9 * size, 90), 0, .9)
    b = band_noise(r, dn, [(35, 120, .9, .22 * size), (120, 350, 1.1, .17 * size), (350, 900, 1.1, .1 * size),
                           (900, 2500, .9, .05 * size), (2500, 7000, .65, .02 * size), (7000, 15000, .3, .007)],
                   attack=.0004, hold=.012 * size)
    place(dry, b / (4 * np.sqrt(np.mean(b[:N(.03)] ** 2))), 0, 1.0)
    place(dry, sweep(dn, 95, 30, .06, .3 * size), 0, .35)
    dry = sat(pk(dry) * 3.5, 1.0, .2)
    dry = pk(master(dry, -.3, 9, .8, 4, 1.5, 2.0, -2, 35))
    out = np.zeros((L, 2)); out[:dn] += dry[:, None] * .9
    for ch in (0, 1):
        r2 = np.random.default_rng(seed * 13 + ch)
        roar = band_noise(r2, L, [(30, 120, 1, .75 * size), (120, 400, 1, .55 * size), (400, 1200, .75, .3 * size),
                                  (1200, 3500, .4, .12 * size), (3500, 8000, .15, .05)], attack=.025)
        mod = np.abs(lp(r2.standard_normal(L), 7, 2)); mod = .45 + mod / mod.max()
        roar = sat(pk(roar * mod) * 2.0, 1.0, .1)
        out[:, ch] += .5 * roar
        n_deb = int(30 * size)                                          # debris / gravel raining down
        for k in range(n_deb):
            t = .06 + r2.exponential(.4 * size)
            if t > length - .2: continue
            a = .22 * np.exp(-t / (.8 * size)) * r2.uniform(.3, 1)
            if r2.random() < .6:
                d = bp(r2.standard_normal(N(.012)), 1200, 6500, 2) * np.exp(-T(N(.012)) / .003)
            else:
                d = metal_click(r2, .03, r2.uniform(1800, 4500), 1, .008, .6, 4)
            place(out[:, ch], pk(d), t, a)
        for d, g, f in [(.21, .22, 1400), (.43, .15, 1000), (.78, .1, 750)]:  # terrain echoes
            dd = d * (1 + r2.uniform(-.12, .12))
            k = r2.standard_normal(N(.15)) * np.exp(-T(N(.15)) / .05)
            e = np.convolve(lp(dry, f, 2), k)[:N(1)]
            place(out[:, ch], pk(e), dd, g)
    out = hp(out, 30, 2)
    out = limiter(out / np.max(np.abs(out)) * 10 ** (2.5 / 20), -1.3, 1.5, 80)
    return trim_silence(out, -60, 80)


# ---------- sci-fi (enemy) processing: keep the laser character, add weight ----------
def meaty_laser(x, seed, big=False):
    r = np.random.default_rng(seed)
    x = pk(hp(x, 80, 2)); L = len(x) + N(.25 if big else .15)
    y = np.zeros(L); y[:len(x)] += x
    f0, f1 = (170, 45) if big else (260, 80)
    body = sweep(N(.25), f0, f1, .03, .09 if big else .05)
    place(y, body, 0, .55 if big else .45)
    burst = band_noise(r, N(.2), [(150, 600, 1, .05 if big else .03), (600, 2500, .7, .025)], attack=.0005)
    place(y, burst / (4 * np.sqrt(np.mean(burst[:N(.02)] ** 2))), 0, .5)
    y = sat(pk(y) * 2.2, 1.0, .15)
    y = peq(y, 420, 3, .8); y = peq(y, 2200, 1.5, 1)
    z = y.copy()
    for d, g in [(.045, .3), (.09, .18), (.15, .1)]:                    # short slapback, keeps it in the world
        place(z, lp(y, 3000, 2), d, g)
    return trim_silence(finish(z, -1.5, 3.5, 0, 60), -60, 40)


def meaty_metal(x, seed):
    """Bullet hitting the robot: Kenney metal ring + a short heavy impact."""
    r = np.random.default_rng(seed)
    x = pk(hp(x, 120, 2)); y = np.zeros(len(x) + N(.05)); y[:len(x)] += x * .8
    place(y, clack(r, .1, 620, 1, .02, .8, 180, .8), 0, .9)
    imp = bp(r.standard_normal(N(.03)), 400, 5000, 2) * np.exp(-T(N(.03)) / .006)
    place(y, pk(imp), 0, .6)
    y = sat(pk(y) * 1.8, 1.0)
    return trim_silence(finish(y, -1.5, 3, 0, 100), -60, 30)


# ---------- player damage ----------
def hurt(seed=9):
    r = np.random.default_rng(seed); x = canvas(.45)
    place(x, friedlander(5, 40), 0, .7)
    b = band_noise(r, N(.3), [(90, 300, .7, .04), (300, 1200, 1.2, .04), (1200, 4000, .8, .018)], attack=.0005, hold=.004)
    place(x, b / (4 * np.sqrt(np.mean(b[:N(.02)] ** 2))), 0, 1.1)
    place(x, sweep(N(.3), 140, 60, .03, .06), 0, .3)
    place(x, modes(r, N(.35), [(1450, .5, .12), (2900, .25, .08)], phase0=True), .005, .12)  # faint ear-ring
    x = sat(pk(x) * 2.5, 1.0, .2)
    return finish(x, -1.5, 3.5, 0, 60)


def die(seed=10):
    r = np.random.default_rng(seed); L = N(1.6); x = np.zeros(L)
    h = hurt(seed + 1); place(x, h, 0, 1)
    t = T(L); f = 160 * np.exp(-t / .5) + 35
    drone = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / .55)
    rumble = lp(r.standard_normal(L), 400, 2) * np.exp(-t / .4)
    place(x, sat(drone * 2.5, 1.0) * .45 + pk(rumble) * .3, .04, 1)
    whine = modes(r, L, [(2100, .5, .5)], phase0=True) * np.exp(-t / .35)
    place(x, whine * .08, .02, 1)
    return trim_silence(finish(x, -1.3, 3, 0, 40), -60, 80)
