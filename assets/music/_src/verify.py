# Check the exported loops:  python3 -I verify.py ../menu.mp3:55.384 ...   (path:loop_seconds)
#  - seam: audio around loopStart (PRE) and loopEnd (PRE + loop) must match (what audio.js loops between)
#  - jump: sample step across the loop point vs. the track's typical sample-to-sample step
#  - loudness (BS.1770), true peak, spectrum split, per-section short-term loudness
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from synth import *

PRE = 0.25
for arg in sys.argv[1:]:
    path, loop = arg.rsplit(':', 1); loop = float(loop)
    x = load(path, 2); s0 = int(round(PRE * SR)); s1 = s0 + int(round(loop * SR)); w = N(.2)
    # MP3 codes noisy highs as 'similar noise', not the same waveform, so compare below 1.5 kHz
    a = lp(x[s0 - w:s0 + w], 1500, 4); b = lp(x[s1 - w:s1 + w], 1500, 4)
    snr = db(np.sqrt(np.mean(a ** 2))) - db(np.sqrt(np.mean((a - b) ** 2)))
    # click test: what the player hears across the jump (end of loop -> loopStart) vs normal playback, >6 kHz, 3 ms
    y = np.concatenate([x[s1 - w:s1], x[s0:s0 + w]]); z = x[s1 - w:s1 + w]
    hf = lambda v: np.sqrt(np.mean(hp(v, 6000, 4)[w - N(.003):w + N(.003)] ** 2))
    click = db(hf(y)) - db(hf(z) + 1e-9)
    step = np.abs(np.diff(x[s0:s1], axis=0)); jump = np.abs(x[s0] - x[s1 - 1])
    body = x[s0:s1]
    bars = []
    seg = len(body) // 6
    for i in range(6): bars.append(round(lufs(body[i * seg:(i + 1) * seg]), 1))
    print(f"{os.path.basename(path):12s} len={len(x)/SR:6.2f}s room_after_loopEnd={(len(x)-s1)/SR:.3f}s  seam SNR(<1.5k)={snr:5.1f} dB  HF at jump vs normal={click:+.1f} dB  "
          f"jump={jump.max():.4f} (median step {np.median(step):.4f}, p99 {np.percentile(step, 99):.4f})")
    print(f"{'':12s} LUFS={lufs(body):6.2f}  TP={true_peak(body):5.2f} dBTP  bands<150/1k/4k/10k/+={band_split(body)}  sixths LUFS={bars}")
