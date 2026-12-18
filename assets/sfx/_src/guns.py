# Procedural firearm / explosion / foley generator for Torch Tag.
import numpy as np
from dsp import *


def pk(x): return x / (np.max(np.abs(x)) + 1e-12)


def master(x, ceiling=-1.0, pre_db=6.0, bass_harm=.5, lo_mid_db=3.0, pres_db=2.0, glue=1.6, hs_db=-1.5, hpf=40):
    x = hp(x, hpf, 2)
    # psycho-acoustic bass: harmonics of the 45-180 Hz punch, so a phone speaker still "hears" the low end
    low = bp(x, 45, 180, 2)
    h = sat(pk(low) * 2.5, 3.0, .45)
    h = bp(h, 170, 1400, 2)
    x = x + bass_harm * h * np.max(np.abs(low)) / (np.max(np.abs(h)) + 1e-9) * 1.2
    x = peq(x, 320, lo_mid_db, .8)
    x = peq(x, 2600, pres_db, .9)
    x = hshelf(x, 9000, hs_db)
    x = pk(x)
    x = sat(x * glue, 1.0) if glue else x            # glue saturation: denser body, lower crest
    x = pk(x) * 10 ** (pre_db / 20)
    return limiter(x, ceiling, 1.2, 50)


def tail_noise(rng, n, start, attack, bands, lp_start=None):
    """Diffuse outdoor reverb tail (independent per channel)."""
    t = T(n); e = np.clip((t - start) / attack, 0, 1) ** 1.5
    y = band_noise(rng, n, [(lo, hi, g, tau) for lo, hi, g, tau in bands], attack=0)
    # decays are measured from t=0; shift so they start at 'start'
    return y * e


def gunshot(seed, P):
    rng = np.random.default_rng(seed)
    L = N(P['len']); dn = N(.25)
    j = lambda v, s=.06: v * (1 + rng.uniform(-s, s))
    # --- dry mono shot ---
    dry = np.zeros(dn)
    lead = 0.0
    if P.get('crack'):
        c = hp(nwave(j(P['crack'][0], .1)), 900, 2)
        whip = hp(rng.standard_normal(N(.006)), 3000, 2) * np.exp(-T(N(.006)) / .0012)
        place(dry, pk(c), 0, P['crack'][1]); place(dry, pk(whip), 0, P['crack'][1] * .35)
        lead = P['crack'][2] / 1000
    bl = friedlander(j(P['blast'][0]), P['blast'][0] * 8)
    place(dry, bl, lead, P['blast'][1])
    burst = band_noise(rng, dn, [(lo, hi, g, j(tau, .12)) for lo, hi, g, tau in P['bands']], attack=.00015, hold=j(P.get('hold', .003), .2))
    place(dry, burst / (4 * np.sqrt(np.mean(burst[:N(.02)] ** 2))), lead, P['burst'])
    if P.get('modes'):
        place(dry, pk(modes(rng, dn, [(j(f), a, j(t, .1)) for f, a, t in P['modes']], P.get('drop', .12), True)), lead, P['modes_amp'])
    f0, f1, tf, ta, ta_amp = P['thump']
    place(dry, sweep(dn, j(f0), f1, tf, ta), lead, ta_amp)
    for tm, a, base in P.get('mech', []):
        place(dry, metal_click(rng, .05, j(base), 1, .01, .8), lead + j(tm, .08), a)
    dry = sat(pk(dry) * P.get('pre_sat', 1.8), 1.0, .1)
    # make the dry shot dense and loud *before* the room, so the tail stays where we put it
    dry = master(dry, -.3, P.get('pre_db', 6), P.get('bass_harm', .5), P.get('lo_mid_db', 3), P.get('pres_db', 2), P.get('glue', 1.6), P.get('hs_db', -1.5), P.get('hpf', 40))
    dry = pk(dry)
    # --- stereo space ---
    out = np.zeros((L, 2))
    out[:dn] += dry[:, None]
    for ch in (0, 1):
        r2 = np.random.default_rng(seed * 7 + ch + 1)
        for d, g, f in P['refl']:
            dd = d * (1 + r2.uniform(-.18, .18))
            place(out[:, ch], lp(dry, f * (1 + r2.uniform(-.1, .1)), 2), dd, g * (1 + r2.uniform(-.15, .15)))
        tn = tail_noise(r2, L, P['tail_start'], P['tail_attack'], P['tail_bands'])
        out[:, ch] += P['tail_amp'] * tn / (np.max(np.abs(tn)) + 1e-9)
        for d, g, f, smear in P.get('echoes', []):
            dd = d * (1 + r2.uniform(-.1, .1))
            e = lp(dry, f, 2)
            # smear the echo (terrain scatters it): convolve with a short noise burst
            k = r2.standard_normal(N(smear)) * np.exp(-T(N(smear)) / (smear / 3))
            e = np.convolve(e, k)[:dn * 3]
            place(out[:, ch], pk(e), dd, g)
    out = limiter(hp(out, 35, 2) / np.max(np.abs(out)) * 10 ** (P.get('final_db', 1.5) / 20), -1.3, 1.2, 60)
    return trim_silence(out, -58, 40)


RIFLE = dict(len=.62,
    blast=(1.1, .8), burst=1.0,
    bands=[(60, 180, .35, .018), (180, 500, .8, .026), (500, 1400, 1.1, .022), (1400, 4000, 1.2, .013), (4000, 10000, .9, .006), (10000, 18000, .35, .0025)],
    modes=[(210, .5, .04), (380, .55, .03), (640, .45, .02), (1050, .3, .014)], modes_amp=.2, drop=.15,
    thump=(150, 60, .015, .028, .12), hpf=70,
    mech=[(.028, .10, 3300), (.058, .07, 2500)],
    crack=(.25, .45, .4), pre_sat=2.2,
    refl=[(.0045, .4, 6000), (.034, .2, 3500), (.071, .14, 2600), (.118, .09, 1900)],
    tail_start=.02, tail_attack=.045, tail_amp=.09,
    tail_bands=[(80, 300, .8, .16), (300, 1200, 1.0, .12), (1200, 3500, .5, .07), (3500, 9000, .2, .035)],
    pre_db=7.0, bass_harm=.55, lo_mid_db=3.0, pres_db=2.5, glue=1.7)

SHOTGUN = dict(len=1.25,
    blast=(4.0, 1.0), burst=1.0,
    bands=[(50, 160, .9, .045), (160, 450, 1.0, .05), (450, 1200, .95, .035), (1200, 3500, .7, .018), (3500, 9000, .4, .008), (9000, 16000, .15, .003)],
    modes=[(110, .7, .09), (190, .6, .07), (330, .5, .05), (600, .3, .03)], modes_amp=.55, drop=.2,
    thump=(120, 42, .03, .11, 1.0),
    mech=[],
    crack=None, pre_sat=2.6,
    refl=[(.005, .5, 4000), (.042, .36, 2600), (.088, .28, 2000), (.15, .2, 1500), (.23, .12, 1100)],
    tail_start=.025, tail_attack=.06, tail_amp=.30,
    tail_bands=[(60, 250, 1.0, .35), (250, 900, 1.0, .25), (900, 2500, .5, .13), (2500, 7000, .18, .06)],
    pre_db=7.5, bass_harm=.65, lo_mid_db=3.5, pres_db=1.5, glue=1.9)

SNIPER = dict(len=2.4,
    blast=(3.4, 1.0), burst=1.0,
    bands=[(45, 160, .9, .05), (160, 450, 1.0, .055), (450, 1300, 1.0, .04), (1300, 3800, .8, .02), (3800, 10000, .55, .009), (10000, 18000, .3, .003)],
    modes=[(95, .7, .12), (165, .6, .09), (290, .5, .06), (520, .3, .035)], modes_amp=.5, drop=.22,
    thump=(110, 38, .035, .14, 1.0),
    mech=[],
    crack=(.45, 1.0, 1.2), pre_sat=2.4,
    refl=[(.006, .5, 5000), (.05, .34, 2800), (.11, .26, 2000)],
    tail_start=.03, tail_attack=.08, tail_amp=.30,
    tail_bands=[(50, 250, 1.0, .6), (250, 900, .9, .42), (900, 2500, .45, .2), (2500, 7000, .15, .08)],
    echoes=[(.28, .42, 1800, .05), (.52, .30, 1300, .08), (.86, .22, 1000, .12), (1.3, .14, 800, .18), (1.75, .08, 650, .22)],
    pre_db=7.5, bass_harm=.65, lo_mid_db=3.5, pres_db=2.5, glue=1.8)

# v7.2 sidearm: short, snappy 9 mm style crack; less low end and a quicker room tail than the rifle,
# with the slide cycling (two quick clicks) inside the shot
PISTOL = dict(RIFLE)
PISTOL.update(len=.5, blast=(1.3, .85),
    bands=[(70, 200, .3, .012), (200, 550, .75, .018), (550, 1500, 1.15, .016), (1500, 4200, 1.3, .01), (4200, 11000, 1.0, .005), (11000, 18000, .4, .002)],
    modes=[(260, .5, .03), (470, .55, .022), (780, .45, .016), (1300, .3, .011)], modes_amp=.18, drop=.12,
    thump=(175, 70, .012, .022, .1), hpf=85,
    mech=[(.021, .09, 3900), (.047, .065, 2900)],
    crack=(.2, .35, .3), pre_sat=2.4,
    refl=[(.004, .38, 6500), (.03, .18, 3800), (.064, .12, 2800)],
    tail_start=.018, tail_attack=.035, tail_amp=.07,
    tail_bands=[(90, 300, .6, .11), (300, 1200, 1.0, .09), (1200, 3500, .55, .05), (3500, 9000, .22, .025)],
    pre_db=7.0, bass_harm=.45, lo_mid_db=2.5, pres_db=3.0, glue=1.7)
