# Paints the bullet marks: one 2048 x 1024 sheet of 4 x 2 marks at 512, each in its own material. python3 marks.py
#   0 plaster wall   1 stone or floor   2 wood   3 metal   4 glass or screen   5 cloth   6 far hit   7 person (energy, no gore)
import numpy as np, cv2, os
from scipy.ndimage import gaussian_filter as G
N = 512; R = np.random.default_rng(11); y, x = np.mgrid[0:N, 0:N] / N * 2 - 1; r = np.hypot(x, y); a = np.arctan2(y, x)
def fbm(s, o=5):
    f = np.zeros((N, N))
    for i in range(o): k = max(2, int(s * 2 ** i)); f += cv2.resize(R.standard_normal((k, k)).astype(np.float32), (N, N), interpolation=cv2.INTER_CUBIC) / 2 ** i
    return f / 1.6
def wob(am, fr, seed): q = np.random.default_rng(seed); return sum(am / (k + 1) * np.sin(a * f + q.uniform(0, 6)) for k, f in enumerate(fr))
st = lambda e0, e1, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - e0) / (e1 - e0), 0, 1))
def lit(h, k=6):                       # light from the upper left on a height picture
    gy, gx = np.gradient(G(h, 1.2)); return np.clip((-gx - gy) * k * 40, -1, 1)
def cracks(n, l0, l1, w, bend=.5, inner=.16):
    c = np.zeros((N, N), np.float32)
    def walk(px, py, an, ln, wd, dep):
        k = int(ln * 60)
        for i in range(k):
            nx, ny = px + np.cos(an) * ln / k, py + np.sin(an) * ln / k; t = i / k
            cv2.line(c, (int((px + 1) * N * 8), int((py + 1) * N * 8)), (int((nx + 1) * N * 8), int((ny + 1) * N * 8)), float(1 - t * .6), max(1, int(round(wd * (1 - t)))), cv2.LINE_AA, 4); px, py = nx, ny; an += R.normal(0, bend * .12)
            if dep and R.random() < .03: walk(px, py, an + R.choice([-1, 1]) * R.uniform(.4, .9), ln * R.uniform(.2, .45), wd * .6, dep - 1)
    for i in range(n): an = i / n * 6.283 + R.uniform(-.25, .25); walk(np.cos(an) * inner, np.sin(an) * inner, an, R.uniform(l0, l1), w, 2)
    return np.clip(c, 0, 1)
def out(rgb, al): return np.dstack([np.clip(rgb, 0, 1), np.clip(al, 0, 1)])
def three(v): return np.dstack([v, v, v])
def crater(hole, chip, seed, body, dark=.03, crack=None, dust=.35, dustc=(.8, .78, .74), rough=.06):
    w1, w2 = wob(.022, (3, 6, 11, 19), seed), wob(.075, (3, 5, 8, 13), seed + 1); f = fbm(6); f2 = fbm(18)
    H = 1 - st(hole - .02, hole + .05, r + w1); C = 1 - st(chip - .025, chip + .015, r + w2 + f * rough + f2 * .035); D = (1 - st(chip, chip + .45, r + f * .12)) * dust
    hgt = -C * (.22 + .5 * np.exp(-(r / (chip * .62)) ** 2)) + (f * .05 + f2 * .055) * C; L = np.clip(lit(hgt, 3.2), -.8, .8)
    col = np.array(body)[None, None] * (1 + .16 * f[..., None] * 1)
    rgb = np.array(dustc)[None, None] * np.ones((N, N, 1)); al = D.copy()
    rgb = rgb * (1 - C[..., None]) + (col + three(L) * .28) * C[..., None]; al = np.maximum(al, C * .96)
    rim = np.exp(-((r + w2 + f * rough - chip) / .02) ** 2) * .5; rgb += three(rim * .35 * (lit(hgt, 3) + .2))
    s = np.exp(-(np.maximum(0, r - hole) / .09) ** 2) * .75; rgb *= 1 - three(s * .8); al = np.maximum(al, s * .8)
    deep = np.exp(-(r / (hole * 1.5)) ** 2) * .8; rgb *= 1 - three(deep); rgb = rgb * (1 - three(H)) + dark * three(H); al = np.maximum(al, H)
    if crack is not None: k = G(crack, .7); rgb = rgb * (1 - three(k * .85)) + three(k * .03); al = np.maximum(al, k * .85)
    return out(rgb, al)
plaster = crater(.13, .42, 1, (.86, .85, .82), crack=cracks(6, .25, .5, 3), dust=.42)
stone = crater(.12, .36, 5, (.42, .41, .40), crack=cracks(8, .3, .6, 3), dust=.5, dustc=(.16, .15, .14))
# wood: a tall hole, pale splinters along the grain
f = fbm(5); X, Y = x * 1.5, y * .8; q = np.hypot(X, Y) + wob(.02, (4, 9, 15), 9); gr = np.sin((x * 46 + f * 2.2)) * .5 + .5; H = 1 - st(.13, .19, q); C = 1 - st(.33 + .12 * gr, .37 + .12 * gr, q + f * .05)
wc = np.array([.80, .62, .40])[None, None] * (.75 + .35 * gr[..., None]) + three(lit(-C * (1 - q) + gr * .06) * .22); s = np.exp(-(np.maximum(0, q - .15) / .08) ** 2) * .8
rgb = wc * (1 - three(s * .85)); rgb = rgb * (1 - three(H)) + three(H * .03); al = np.maximum(C * .95, H); D = (1 - st(.35, .8, q + f * .1)) * .22; rgb = np.where(three(al) > .05, rgb, .12); al = np.maximum(al, D); wood = out(rgb, al)
# metal: torn bright petals around a clean hole, burnt blue ring
pet = .24 + .07 * np.abs(np.sin(a * 3 + .4)) + wob(.02, (5, 9), 3); H = 1 - st(.145, .165, r + wob(.015, (4, 7), 4)); C = 1 - st(pet, pet + .025, r); L = lit(np.exp(-((r - .19) / .05) ** 2) * .9 + .05 * f)
rgb = three(np.full((N, N), .58)) + three(np.clip(G(L, 2.5), -1, 1) * .36 + .05 * np.sin(a * 24)); ring = np.exp(-((r - .36) / .1) ** 2); burnt = np.dstack([ring * .16 + .06, ring * .10 + .06, ring * .26 + .07]); al2 = (1 - st(.3, .62, r + f * .05)) * .72; rgb = burnt * (1 - three(C)) + rgb * three(C); al = np.maximum(al2, C); rgb = rgb * (1 - three(H)) + three(H * .02)
sc = np.zeros((N, N), np.float32)
for i in range(16): an = R.uniform(0, 6.28); l0, l1 = R.uniform(.26, .36), R.uniform(.45, .8); cv2.line(sc, tuple(int((v + 1) * N / 2) for v in (np.cos(an) * l0, np.sin(an) * l0)), tuple(int((v + 1) * N / 2) for v in (np.cos(an) * l1, np.sin(an) * l1)), float(R.uniform(.3, .9)), 1, cv2.LINE_AA)
rgb = rgb * (1 - three(sc)) + three(sc * .85); al = np.maximum(al, sc * .7); metal = out(rgb, al)
# glass: white web
c1 = cracks(15, .5, .85, 3, .25, .05); web = np.zeros((N, N))
for k, ns in ((.17, 11), (.3, 13), (.46, 15), (.68, 12)):
    ph = R.uniform(0, 6); w = 6.2832 / ns; q = np.mod(a + ph, 6.2832); i = np.floor(q / w).astype(int); jr = R.uniform(-.045, .045, ns + 1); seg = (k + jr[i]) / np.cos((q - (i + .5) * w)) * np.cos(w / 2) + .02; web = np.maximum(web, np.exp(-((r - seg) / .005) ** 2) * (.85 - k * .7) * (R.random(ns + 1) > .22)[i])
k = np.clip(G(c1, .6) + web, 0, 1); H = 1 - st(.05, .08, r + wob(.008, (5, 9, 14), 6)); fr = (1 - st(.1, .34, r + f * .06)) * .55; al = np.maximum(np.maximum(k * .95, fr), H); rgb = three(np.full((N, N), .93)) + three(lit(k, 2) * .3); rgb = rgb * (1 - three(H)) + three(H * .04); glass = out(rgb, al * (1 - st(.85, 1, r)))
# cloth: a small dark hole, pulled threads, a scorched ring
th = np.abs(np.sin(a * 26 + f * 1.5)); H = 1 - st(.10, .15 + .05 * th, r); s = (1 - st(.14, .46, r + f * .1 + .05 * th)) * .78; rgb = three(np.full((N, N), .07) + .10 * th * (r > .12)); cloth = out(rgb, np.maximum(H, s))
# far hit: simple, strong, readable when small
H = 1 - st(.2, .34, r + wob(.018, (3, 6, 11), 8)); D = (1 - st(.28, .9, r + f * .16)) * .62; rgb = three(np.full((N, N), .10)) * (1 - three(H)) + three(H * .02); lp = np.exp(-((r - .37) / .045) ** 2) * .5; rgb += three(lp * .5); far = out(rgb, np.maximum(np.maximum(H, D), lp))
# person: hexagon plates of light, breaking up from the middle
def hexd(px, py): px, py = np.abs(px), np.abs(py); return np.maximum(px * .866 + py * .5, py)
s0 = .17; qx = x / s0; qy = y / s0; bx = np.round(qx / 1.732); d1 = hexd(qx - bx * 1.732, qy - np.round(qy)) ; ox, oy = qx - .866, qy - .5; bx2 = np.round(ox / 1.732); d2 = hexd(ox - bx2 * 1.732, oy - np.round(oy)); hx = np.minimum(d1, d2)
edge = np.exp(-((hx - .5) / .045) ** 2); fall = np.exp(-(r / .52) ** 2 * 1.6); core = np.exp(-(r / .13) ** 2); ringp = np.exp(-((r - .62 - .02 * np.sin(a * 6)) / .02) ** 2) * .8; tick = (np.abs(np.sin(a * 2)) > .5) * 1.
v = np.clip(edge * fall * 1.2 + core + ringp * tick + .16 * fall, 0, 1); person = out(np.dstack([np.ones((N, N)), .25 + .75 * core + .2 * edge * fall, .22 + .78 * core]), v)
rows = [[plaster, stone, wood, metal], [glass, cloth, far, person]]; sheet = np.vstack([np.hstack(q) for q in rows]); edgefade = 1
im = (np.clip(sheet, 0, 1) * 255).astype(np.uint8); p = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/Assets/Resources/rw_marks.png'); cv2.imwrite(p, cv2.cvtColor(im, cv2.COLOR_RGBA2BGRA))
bg = np.vstack([np.hstack([np.full((N, N, 3), c) for c in q]) for q in [[(.72, .70, .66), (.45, .42, .40), (.45, .28, .16), (.35, .38, .42)], [(.05, .06, .08), (.42, .22, .24), (.62, .6, .58), (.35, .4, .35)]]]); A = sheet[..., 3:]; cv2.imwrite('/tmp/marks.png', cv2.cvtColor(((bg * (1 - A) + np.clip(sheet[..., :3], 0, 1) * A) * 255).astype(np.uint8), cv2.COLOR_RGB2BGR)); print(os.path.getsize(p) // 1024, 'KB')
