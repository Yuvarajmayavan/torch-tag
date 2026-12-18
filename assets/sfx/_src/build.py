# Rebuild the gun / foley / explosion sfx:  python3 -I build.py <output dir>   (needs numpy, scipy, ffmpeg)
# The v7 designed sounds (UI, stingers, lock-on, hit markers, lasers, hum, ...):  python3 -I designed.py <output dir>
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from guns import gunshot
from foley import *
OUT = sys.argv[1]; OLD = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'kenney') + '/'
from guns import RIFLE, SHOTGUN, SNIPER, PISTOL
R = dict(RIFLE); R.update(tail_amp=.1, tail_bands=[(80, 300, .35, .2), (300, 1200, 1.0, .17), (1200, 3500, .6, .08), (3500, 9000, .25, .04)],
         modes=[(210, .5, .03), (380, .55, .025), (640, .45, .018), (1050, .3, .013)], hold=.004, pre_sat=3.0, pre_db=8, final_db=2,
         mech=[(.028, .035, 3300), (.058, .025, 2500)])
S = dict(SHOTGUN); S.update(thump=(120, 45, .02, .045, .18), modes_amp=.22, hold=.008, pre_sat=3.2, pre_db=8, final_db=2, hpf=55,
         bands=[(50, 160, .6, .035), (160, 450, 1.0, .04), (450, 1200, 1.1, .032), (1200, 3500, 1.0, .02), (3500, 9000, .7, .009), (9000, 16000, .25, .003)],
         modes=[(130, .6, .04), (230, .7, .035), (390, .6, .026), (680, .4, .018), (1100, .25, .012)],
         refl=[(.005, .45, 4500), (.042, .26, 2800), (.088, .2, 2100), (.15, .14, 1600), (.23, .09, 1200)],
         tail_amp=.06, tail_bands=[(70, 300, .5, .35), (300, 1000, 1.0, .26), (1000, 2800, .55, .12), (2800, 7000, .2, .05)])
X = dict(SNIPER); X.update(thump=(110, 40, .025, .05, .18), modes_amp=.22, hold=.006, pre_sat=3.2, pre_db=8, final_db=2, hpf=50,
         bands=[(45, 160, .55, .04), (160, 450, .9, .045), (450, 1300, 1.1, .035), (1300, 3800, 1.25, .02), (3800, 10000, 1.1, .009), (10000, 18000, .4, .003)],
         modes=[(115, .6, .05), (200, .7, .04), (340, .6, .03), (600, .4, .022), (1000, .25, .015)],
         refl=[(.006, .45, 5000), (.05, .26, 3000), (.11, .18, 2200)],
         echoes=[(.24, .12, 2200, .12), (.45, .10, 1600, .18), (.75, .08, 1200, .25), (1.1, .06, 900, .3), (1.5, .04, 750, .35)], pres_db=3.5,
         tail_amp=.06, tail_bands=[(60, 300, .5, .6), (300, 1000, 1.0, .45), (1000, 2800, .5, .2), (2800, 7000, .15, .08)])
def mp3(name, x, q=2): write_mp3(os.path.join(OUT, name + '.mp3'), x, q)
for i, s in enumerate([106, 107, 102]): mp3(f'g_rifle{i+1}', gunshot(s, R))
for i, s in enumerate([204, 206]): mp3(f'g_shotgun{i+1}', gunshot(s, S))
for i, s in enumerate([307, 303]): mp3(f'g_sniper{i+1}', gunshot(s, X))
mp3('pump', pump()); mp3('bolt', bolt()); mp3('dryfire', dryfire()); mp3('draw', draw()); mp3('pin', pin())
mp3('rl_rifle', reload_rifle()); mp3('rl_shotgun', reload_shotgun()); mp3('rl_sniper', reload_sniper())
for i, s in enumerate([511, 515, 518]): mp3(f'g_pistol{i+1}', gunshot(s, PISTOL))   # v7.2 sidearm
mp3('rl_pistol', reload_pistol()); mp3('rack', rack_pistol())
mp3('blast1', explosion(401, 1.0, 3.2)); mp3('blast2', explosion(402, 1.05, 3.2)); mp3('blastSmall', explosion(403, .6, 1.9))
# v7: laser1/laser2/laserBig, hum, UI and stingers are made by designed.py (original plasma bolts, no Kenney source)
for k in (1, 2, 3): mp3(f'metal{k}', meaty_metal(load(OLD + f'metal{k}.mp3'), 600 + k))
mp3('hurt', hurt()); mp3('die', die())
