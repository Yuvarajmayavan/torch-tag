# Paints fire: rw_boom.png (8 x 8 frames of a fireball that turns to smoke), rw_smoke.png (2 x 2 puffs), rw_flash.png
# (2 x 2 muzzle flashes from the front, then 2 side flames below). python3 fire.py
import numpy as np, cv2, os
from scipy.ndimage import map_coordinates, gaussian_filter
R = np.random.default_rng(5); OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/Assets/Resources')
st = lambda e0, e1, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - e0) / (e1 - e0), 0, 1))
V = [gaussian_filter(R.standard_normal((64, 64, 64)).astype(np.float32), .0, mode='wrap') for _ in range(2)]
def n3(x, y, z, k=0):
    x, y, z = np.broadcast_arrays(x, y, z); return map_coordinates(V[k], [np.mod(z, 64), np.mod(y, 64), np.mod(x, 64)], order=1, mode='grid-wrap')
def fbm(x, y, z, o=5, k=0): return sum(n3(x * 2 ** i, y * 2 ** i, z * 1.7 ** i + 7 * i, k) / 2 ** i for i in range(o)) / 1.4
def grid(n): y, x = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1; return x, y
def heat(t):                                             # black body: dark red, orange, yellow, white
    t = np.clip(t, 0, 1.3); return np.dstack([st(.02, .38, t), st(.22, .8, t) * .94, st(.62, 1.12, t) * .9])
# fireball
n = 160; x, y = grid(n); r = np.hypot(x, y); sheet = np.zeros((8 * 128, 8 * 128, 4))
for f in range(64):
    t = f / 63; grow = .28 + .62 * (1 - np.exp(-t * 5.2)); wx, wy = fbm(x * 1.6 + 3, y * 1.6, t * 2.2, 3, 1), fbm(x * 1.6 + 30, y * 1.6 + 9, t * 2.2, 3, 1)
    X, Y = x + wx * .13, y + wy * .13 + t * .12; q = np.hypot(X, Y) / grow; d = fbm(X * 2.6 / (grow + .25) + 11, Y * 2.6 / (grow + .25), t * 3 + 4)
    dens = st(-.12, .34, 1 - q + d * .36); T = (1.45 - q * .55 + d * .38) * np.exp(-t * 3.1) * 1.05; shade = .5 + .5 * np.clip(d * 1.2 - Y * .5 + .2, 0, 1)
    smoke = np.dstack([shade * .30, shade * .27, shade * .25]); h = heat(T); w = st(.06, .3, T)[..., None]; rgb = smoke * (1 - w) + h * w
    al = dens * (1 - st(.62, 1, t)) * (.95 - .25 * t); al *= 1 - st(.9, 1, r); c = cv2.resize(np.dstack([rgb, al]), (128, 128), interpolation=cv2.INTER_AREA); sheet[f // 8 * 128:f // 8 * 128 + 128, f % 8 * 128:f % 8 * 128 + 128] = c
def save(name, a): im = (np.clip(a, 0, 1) * 255).astype(np.uint8); cv2.imwrite(f'{OUT}/{name}.png', cv2.cvtColor(im, cv2.COLOR_RGBA2BGRA)); print(name, os.path.getsize(f'{OUT}/{name}.png') // 1024, 'KB')
save('rw_boom', sheet)
n = 256; x, y = grid(n); r = np.hypot(x, y); q = []
for k in range(4): d = fbm(x * 2.2 + 17 * k, y * 2.2 + 5, 3.1 * k); al = st(0, .75, 1 - r + d * .34) * (1 - st(.72, 1, r)); s = np.clip(.62 + d * .3 - y * .2, 0, 1); q.append(np.dstack([s, s, s, al * .9]))
save('rw_smoke', np.vstack([np.hstack(q[:2]), np.hstack(q[2:])]))
q = []; a = np.arctan2(y, x)
for k in range(4):
    g = np.random.default_rng(40 + k); m = [5, 6, 4, 7][k]; ph = g.uniform(0, 6); sp = 0
    for i in range(m): an = ph + i / m * 6.283 + g.uniform(-.25, .25); da = np.arctan2(np.sin(a - an), np.cos(a - an)); L = g.uniform(.55, .98); w = g.uniform(.10, .2); sp = np.maximum(sp, np.exp(-(da / (w * (1.1 - r * .75).clip(.08, 2))) ** 2) * st(0, .5, L - r + fbm(x * 3 + k * 9, y * 3, i) * .12))
    d = fbm(x * 4 + 5 * k, y * 4, 9 + k); core = np.exp(-(r / (.24 + .05 * d)) ** 2 * 1.4); T = np.clip(core * 1.35 + sp * (.95 - r * .55) + d * .1 * (sp > .05), 0, 1.3); al = np.clip(core * 1.4 + sp * 1.1, 0, 1) * (1 - st(.86, 1, r)); q.append(np.dstack([heat(T * .95 + .22), al]))
front = np.vstack([np.hstack(q[:2]), np.hstack(q[2:])])
q = []
for k in range(2):                                       # from the side, pointing right: a hot jet with three lobes
    X = (x + 1) / 2; d = fbm(x * 3 + k * 21, y * 5, 2 + k * 3); w = .10 + .30 * np.sin(np.clip(X * 1.15, 0, 1) * np.pi) ** .8 * (1 - .35 * X); lob = 1 + .28 * np.sin(X * 15 + k * 2 + d); b = np.abs(y + d * .06) / (w * lob); al = st(0, .5, 1 - b) * st(0, .04, X) * (1 - st(.72, .98, X + d * .06)); T = al * (1.35 - X * .8) * (1.15 - b * .5); q.append(np.dstack([heat(T + .15), al]))
save('rw_flash', np.vstack([front, np.hstack(q)]))
im = cv2.imread(OUT + '/rw_boom.png', -1).astype(float) / 255; bg = np.full((1024, 1024, 3), .45); v = bg * (1 - im[..., 3:]) + im[..., :3] * im[..., 3:]; f = cv2.imread(OUT + '/rw_flash.png', -1).astype(float) / 255; fv = np.full((768, 512, 3), .25); fv = np.clip(fv + f[..., :3] * f[..., 3:], 0, 1); s = cv2.imread(OUT + '/rw_smoke.png', -1).astype(float) / 255; sv = np.full((512, 512, 3), .3); sv = sv * (1 - s[..., 3:]) + s[..., :3] * s[..., 3:]
C = np.zeros((1024, 2048, 3)); C[:, :1024] = v; C[:768, 1024:1536] = fv; C[:512, 1536:] = sv; cv2.imwrite('/tmp/fire.png', (C * 255).astype(np.uint8))
