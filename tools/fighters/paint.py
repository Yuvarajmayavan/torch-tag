# Dresses the Rocketbox characters (Microsoft, MIT licence) for Room Wars: no police words, flags or brand marks, their own
# colours and name tapes, Indian skin tones, and a mask that says where skin is (so a scanned face can tint hands and neck).
#   python3 paint.py [id ...]      reads /tmp/rb/av/<name>/*.tga, writes /tmp/rb/tex/<id>_<part>_{c,n,s}.jpg
import sys, os, glob, numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter as G
AV, OUT = '/tmp/rb/av', os.environ.get('TEX', '/tmp/rb/tex'); os.makedirs(OUT, exist_ok=True)
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/Assets/Fonts/ChakraPetch-Bold.ttf')
def load(a, n): return np.asarray(Image.open(glob.glob(f'{AV}/{a}/*_{n}.tga')[0]).convert('RGB')).astype(np.float32)
def lum(i): return i @ np.array([.299, .587, .114], np.float32)
def hsv(i): h = cv2.cvtColor(np.clip(i, 0, 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32); return h[..., 0] * 2, h[..., 1] / 255, h[..., 2] / 255
def box(s, *r):                     # rectangles in 1024 units -> mask
    m = np.zeros((s, s), np.float32); k = s / 1024
    for x0, y0, x1, y1 in r: m[int(y0 * k):int(y1 * k), int(x0 * k):int(x1 * k)] = 1
    return m
def soft(m, r=1.2): return np.clip(G(m.astype(np.float32), r), 0, 1)
def mix(a, b, m): return a * (1 - m[..., None]) + b * m[..., None]
def tint(i, m, col, ref, floor=0, gam=1): L = np.clip(lum(i) / ref, 0, 1.5) ** gam; return mix(i, np.array(col, np.float32)[None, None] * (floor + (1 - floor) * L)[..., None], soft(m))
def ramp(i, m, cols, lo, hi):       # brightness -> a row of colours
    t = np.clip((lum(i) - lo) / (hi - lo), 0, 1) * (len(cols) - 1); a = np.floor(t).astype(int).clip(0, len(cols) - 2); f = (t - a)[..., None]; c = np.array(cols, np.float32); return mix(i, c[a] * (1 - f) + c[a + 1] * f, soft(m))
def patch(i, r, text, fg=(214, 208, 192), bg=(24, 25, 27), turn=0, edge=(74, 72, 66), size=.62):     # a sewn name tape
    s = i.shape[0]; k = s / 1024; x0, y0, x1, y1 = [int(v * k) for v in r]; w, h = x1 - x0, y1 - y0; p = Image.new('RGB', (w * 3, h * 3), bg); d = ImageDraw.Draw(p); d.rectangle([4, 4, w * 3 - 5, h * 3 - 5], outline=edge, width=5)
    f = ImageFont.truetype(FONT, int(h * 3 * size)); b = d.textbbox((0, 0), text, font=f)
    while b[2] - b[0] > w * 3 * .88: f = ImageFont.truetype(FONT, int(f.size * .94)); b = d.textbbox((0, 0), text, font=f)
    d.text(((w * 3 - b[2] - b[0]) / 2, (h * 3 - b[3] - b[1]) / 2), text, font=f, fill=fg); p = p.resize((w, h), Image.LANCZOS).rotate(turn); a = np.asarray(p).astype(np.float32); n = np.random.default_rng(3).normal(0, 5, (h, w, 1)); wv = (np.indices((h, w)).sum(0) % 4 < 2)[..., None] * 5.; i[y0:y1, x0:x1] = np.clip(a + n - wv, 0, 255); return i
def clone(i, src, dst, flip=False):
    k = i.shape[0] / 1024; a = [int(v * k) for v in src]; b = [int(v * k) for v in dst]; w, h = b[2] - b[0], b[3] - b[1]; p = i[a[1]:a[1] + h, a[0]:a[0] + w].copy(); p = p[:, ::-1] if flip else p; m = np.zeros((h, w), np.float32); m[6:-6, 6:-6] = 1; m = G(m, 5); i[b[1]:b[3], b[0]:b[2]] = mix(i[b[1]:b[3], b[0]:b[2]], p, np.clip(m * 1.3, 0, 1)); return i
def skinmask(i, inside): h, s, v = hsv(G(i, (2, 2, 0))); return soft(((h < 34) | (h > 350)) & (s > .22) & (s < .72) & (v > .30) & (inside > 0), 3)
def skin(i, m, ratio): return mix(i, np.clip(i * np.array(ratio, np.float32), 0, 255), m)
def save(id, part, c, n, s, mask=None, cs=2048):
    c = np.clip(c, 0, 255).astype(np.uint8); Image.fromarray(c).resize((cs, cs), Image.LANCZOS).save(f'{OUT}/{id}_{part}_c.jpg', quality=92, subsampling=0)
    Image.fromarray(n.astype(np.uint8)).resize((1024, 1024), Image.LANCZOS).save(f'{OUT}/{id}_{part}_n.jpg', quality=95, subsampling=0)
    sp = np.asarray(Image.fromarray(lum(s).astype(np.uint8)).resize((512, 512), Image.LANCZOS)); k = np.zeros_like(sp) if mask is None else np.asarray(Image.fromarray((np.clip(mask, 0, 1) * 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS)); Image.fromarray(np.dstack([sp, k, sp * 0])).save(f'{OUT}/{id}_{part}_s.png')
def rest(id, a, parts):
    for p, (n, cs) in parts.items(): c = glob.glob(f'{AV}/{a}/*_{n}_color*.tga')[0]; i = np.asarray(Image.open(c).convert('RGB')).astype(np.float32); save(id, p, i, tex(a, n, 'normal'), tex(a, n, 'specular'), None, cs)
def tex(a, n, k): f = glob.glob(f'{AV}/{a}/*_{n}_{k}.tga'); return np.asarray(Image.open(f[0]).convert('RGB')).astype(np.float32) if f else (np.full((1024, 1024, 3), (128, 128, 255), np.float32) if k == 'normal' else np.full((512, 512, 3), 30, np.float32))
def eyes(i, r, col):                # iris colour
    k = i.shape[0] / 1024; x0, y0, x1, y1 = [int(v * k) for v in r]; p = i[y0:y1, x0:x1]; h, w = p.shape[:2]; y, x = np.mgrid[0:h, 0:w]; d = np.hypot((x - w / 2) / (w / 2), (y - h / 2) / (h / 2)); m = np.clip((1 - d) / .12, 0, 1); L = lum(p)[..., None] / 95; i[y0:y1, x0:x1] = mix(p, np.clip(np.array(col, np.float32) * L, 0, 255), m); return i
def flowers(s, seed=5):             # a printed hibiscus shirt
    R = np.random.default_rng(seed); W = s; im = Image.new('RGB', (W, W), (150, 26, 34)); d = ImageDraw.Draw(im); pts = []
    for _ in range(6000):
        p = R.uniform(0, W, 2)
        if all(np.hypot(*(p - q[:2])) > (q[2] + 34) for q in pts): pts.append((p[0], p[1], R.uniform(38, 62)))
        if len(pts) > 420: break
    import math
    for x, y, r in pts:
        r *= W / 2048 * 1.0; a0 = R.uniform(0, 6.28); kind = R.random()
        for k in range(3):
            a = a0 + k * 2.1 + R.uniform(-.3, .3); lx, ly = x + math.cos(a) * r * 1.15, y + math.sin(a) * r * 1.15; c = [(38, 72, 58), (24, 52, 46), (64, 96, 62)][R.integers(3)]; n = 14; P = []
            for t in range(n + 1): u = t / n; w = math.sin(u * math.pi) * r * .30; P.append((x + math.cos(a) * r * 1.7 * u - math.sin(a) * w, y + math.sin(a) * r * 1.7 * u + math.cos(a) * w))
            for t in range(n, -1, -1): u = t / n; w = -math.sin(u * math.pi) * r * .30; P.append((x + math.cos(a) * r * 1.7 * u - math.sin(a) * w, y + math.sin(a) * r * 1.7 * u + math.cos(a) * w))
            d.polygon(P, fill=c)
        col = (238, 226, 204) if kind < .6 else (232, 150, 74) if kind < .85 else (222, 88, 74)
        for k in range(5):
            a = a0 + k * 1.2566; P = []
            for t in range(25): u = t / 24 * 2 * math.pi; rr = .62 + .05 * math.sin(6 * u); px, py = r * (.55 + rr * .62 * math.cos(u)), r * rr * .62 * math.sin(u); P.append((x + math.cos(a) * px - math.sin(a) * py, y + math.sin(a) * px + math.cos(a) * py))
            d.polygon(P, fill=col, outline=tuple(int(v * .82) for v in col))
        d.ellipse([x - r * .24, y - r * .24, x + r * .24, y + r * .24], fill=(150, 34, 40)); a = a0 + .5; d.line([x, y, x + math.cos(a) * r * .8, y + math.sin(a) * r * .8], fill=(240, 196, 84), width=max(2, int(r * .12)))
    return np.asarray(im).astype(np.float32)

BROWN = (.84, .745, .655)
def seven():
    a = 'Police_Male_06'; i = load(a, 'body_color'); s = i.shape[0]; i = clone(i, (1024 - 200, 0, 1024 - 158, 62), (158, 0, 200, 62), True)
    sk = skinmask(i, box(s, (0, 610, 310, 1024), (714, 610, 1024, 1024))); h, sa, v = hsv(i); L = lum(i)
    i = patch(i, (452, 596, 572, 634), 'SEVEN'); i = patch(i, (455, 327, 571, 361), 'ROOM WARS', turn=180); keep = soft(box(s, (450, 594, 574, 636), (453, 325, 573, 363)), 1)
    vest = box(s, (290, 120, 735, 790)) * ((L < 84) & (sa < .45)) * (1 - keep); shirt = box(s, (0, 60, 1024, 925)) * (L > 84) * (sa < .16) * (1 - keep) * (1 - sk)
    i = tint(i, vest, (142, 116, 82), 40, .30, .85); i = tint(i, shirt, (52, 58, 66), 200, .05); i = skin(i, sk, BROWN); save('seven', 'body', i, load(a, 'body_normal'), load(a, 'body_specular'), sk)
    head('seven', a, BROWN)
def kabir():
    a = 'Police_Male_07'; i = load(a, 'body_color'); s = i.shape[0]; i = clone(i, (1024 - 222, 0, 1024 - 182, 58), (182, 0, 222, 58), True); sk = skinmask(i, box(s, (0, 850, 260, 1024), (764, 850, 1024, 1024))); h, sa, v = hsv(i); L = lum(i)
    i = patch(i, (530, 583, 584, 607), 'KABIR'); i = patch(i, (458, 276, 572, 321), 'DOOR SEVEN', turn=180); keep = soft(box(s, (528, 581, 586, 609), (456, 274, 574, 323)), 1)
    shirt = box(s, (0, 60, 1024, 925)) * (L > 88) * (sa < .2) * (1 - keep) * (1 - sk); vest = box(s, (290, 118, 735, 805)) * (L < 88) * (1 - keep); legs = box(s, (0, 0, 312, 470), (712, 0, 1024, 470)) * (L < 80)
    i = tint(i, shirt, (122, 26, 34), 205, .04); i = tint(i, vest, (62, 63, 60), 34, .25, .8); i = tint(i, legs, (118, 104, 76), 27, .42, .8); i = skin(i, sk, BROWN); save('kabir', 'body', i, load(a, 'body_normal'), load(a, 'body_specular'), sk); head('kabir', a, BROWN)
def vix():
    a = 'Male_Adult_17'; i = load(a, 'body_color'); s = i.shape[0]; sk = skinmask(i, box(s, (0, 850, 240, 1024), (784, 850, 1024, 1024))); h, sa, v = hsv(i); L = lum(i)
    i[int(500 * s / 1024):int(535 * s / 1024), int(530 * s / 1024):int(582 * s / 1024)] = np.where((L[int(500 * s / 1024):int(535 * s / 1024), int(530 * s / 1024):int(582 * s / 1024)] > 46)[..., None] & (hsv(i)[1][int(500 * s / 1024):int(535 * s / 1024), int(530 * s / 1024):int(582 * s / 1024)] < .5)[..., None], (22, 22, 24), i[int(500 * s / 1024):int(535 * s / 1024), int(530 * s / 1024):int(582 * s / 1024)])
    blue = (h > 195) & (h < 240) & (sa > .55); body = box(s, (330, 0, 700, 830)) * (L > 92) * (sa < .14); zipm = box(s, (504, 428, 519, 815)); body = body * (1 - zipm)
    i = tint(i, blue * box(s, (0, 0, 1024, 1024)), (226, 150, 28), 62, .12, .9); i = tint(i, body, (58, 62, 70), 205, .05); i = skin(i, sk, (.93, .88, .84)); save('vix', 'body', i, load(a, 'body_normal'), load(a, 'body_specular'), sk); head('vix', a, (.94, .89, .85))
def arjun():
    a = 'Wood_Male_01'; i = load(a, 'body_color'); s = i.shape[0]; sk = skinmask(i, box(s, (0, 850, 240, 1024), (784, 850, 1024, 1024))); h, sa, v = hsv(i); L = lum(i)
    area = box(s, (330, 0, 700, 770), (0, 445, 318, 870), (706, 445, 1024, 870)) * (1 - sk); shirt = area * ((sa < .36) | (L > 60)) * (1 - box(s, (320, 730, 700, 860)) * (sa < .08)); f = flowers(s); sh = np.clip(L / 172, 0, 1.25); i = mix(i, f * sh[..., None], soft(shirt)); i = skin(i, sk, (.95, .9, .86)); save('arjun', 'body', i, load(a, 'body_normal'), load(a, 'body_specular'), sk); head('arjun', a, (.95, .9, .86))
def meera():
    a = 'Female_Adult_04'; i = load(a, 'body_color'); s = i.shape[0]; sk = skinmask(i, box(s, (0, 0, 215, 262), (815, 0, 1024, 262), (450, 480, 580, 640))) * (1 - box(s, (0, 240, 160, 330), (880, 240, 1024, 330))); h, sa, v = hsv(i); L = lum(i); sk = sk * (v > .45)
    i = skin(i, sk, (.80, .70, .62)); jacket = ((h < 24) | (h > 345)) * (sa > .3) * (L < 105) * (1 - sk) * (1 - soft(box(s, (0, 560, 330, 1024), (700, 560, 1024, 1024)), 1)); i = tint(i, jacket, (96, 42, 30), 58, .02, 1.05); save('meera', 'body', i, load(a, 'body_normal'), load(a, 'body_specular'), sk)
    c = load(a, 'head_color'); s = c.shape[0]; h, sa, v = hsv(G(c, (2, 2, 0))); L = lum(c); y, x = np.mgrid[0:s, 0:s] / s * 1024
    face = np.hypot((x - 512) / 215, (y - 300) / 205) < 1; low = y > 450; hair = (((h > 26) & (h < 60) & (sa > .20)) | (L < 70)) & ~low; hair = np.maximum(G((hair & ~(np.hypot((x - 512) / 165, (y - 330) / 215) < 1)).astype(np.float32), 5), box(s, (670, 640, 1024, 1024))); hair = np.clip((hair - .25) * 2.2, 0, 1); hair = hair * (1 - soft((np.hypot((x - 245) / 48, (y - 340) / 75) < 1) | (np.hypot((x - 780) / 48, (y - 340) / 75) < 1), 5)); hair = np.maximum(hair, box(s, (670, 640, 1024, 1024)))
    dark = np.array((60, 44, 36), np.float32)[None, None] * np.clip(L / 190, 0, 1.4)[..., None] ** 1.5; brow = np.clip(1 - np.abs(y - 256) / 34, 0, 1) * ((np.abs(x - 436) < 62) | (np.abs(x - 588) < 62)) * np.clip((168 - L) / 40, 0, 1)
    body = box(s, (0, 0, 1024, 880)) * (1 - hair); lips = np.exp(-(((x - 512) / 52) ** 2 + ((y - 414) / 20) ** 2) ** 2); sk = skinmask(c, body); c = skin(c, np.maximum(sk, body * .0), (.80, .70, .62)); c = mix(c, c * np.array((.94, .74, .74), np.float32), lips * .8); c = mix(c, c * .42, soft(brow, 1.5)); c = mix(c, dark, hair); c = eyes(c, (250, 936, 292, 978), (92, 58, 34)); save('meera', 'head', c, load(a, 'head_normal'), load(a, 'head_specular'), sk * (1 - hair))
    o = np.asarray(Image.open(glob.glob(f'{AV}/{a}/*_opacity_color.tga')[0]).convert('RGBA')).astype(np.float32); L = lum(o[..., :3]); o[..., :3] = np.array((60, 44, 36), np.float32)[None, None] * np.clip(L / 190, 0, 1.4)[..., None] ** 1.5; Image.fromarray(np.clip(o, 0, 255).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS).save(f'{OUT}/meera_opacity_c.png')
def ghost():
    a = 'Police_Male_02'; i = load(a, 'body_color'); s = i.shape[0]; k = 1024 / 900; sk = skinmask(i, box(s, (0, 820, 270, 1024), (750, 820, 1024, 1024))); L = lum(i)
    i = patch(i, (445, 262, 573, 313), 'GHOST', turn=180, bg=(20, 20, 22), fg=(170, 34, 34)); i = patch(i, (407, 438, 487, 473), 'GHOST', bg=(20, 20, 22), fg=(170, 34, 34)); i = np.clip(i * np.array((1.12, 1.14, 1.2)), 0, 255); i = skin(i, sk, BROWN); save('ghost', 'body', i, load(a, 'body_normal'), load(a, 'body_specular'), sk); head('ghost', a, BROWN)
    rest('ghost', a, {'equipment': ('equipment', 1024), 'helmet': ('helmet', 1024)})
CAMO = [(26, 28, 20), (58, 62, 42), (104, 102, 68), (158, 146, 104), (190, 178, 136)]
def major():
    a = 'Military_Male_04'
    def camo(i, extra=None): h, sa, v = hsv(i); L = lum(i); m = (sa < .30) * 1.; return ramp(i, m if extra is None else m * extra, CAMO, 22, 205)
    i = np.asarray(Image.open(glob.glob(f'{AV}/{a}/*_body_color_acu.tga')[0]).convert('RGB')).astype(np.float32); s = i.shape[0]; sk = np.zeros(i.shape[:2], np.float32); boots = soft(box(s, (215, 760, 420, 1024), (640, 760, 850, 1024)), 3); i2 = camo(i); i = mix(i2, i * np.array((.62, .5, .38), np.float32), boots * 1.)
    k = 1024 / 480; fl = (int(70 * k), int(253 * k), int(99 * k), int(302 * k)); i = clone(i, (int(100 * k), int(330 * k), 0, 0), (fl[0] - 2, fl[1] - 2, fl[2] + 2, fl[3] + 2)); fr = (int(383 * k), int(253 * k), int(412 * k), int(302 * k)); i = clone(i, (int(395 * k), int(335 * k), 0, 0), (fr[0] - 2, fr[1] - 2, fr[2] + 2, fr[3] + 2)); save('major', 'body', i, load(a, 'body_normal'), load(a, 'body_specular'), sk)
    for p in ('equipment', 'helmet'):
        i = np.asarray(Image.open(glob.glob(f'{AV}/{a}/*_{p}_color_acu.tga')[0]).convert('RGB')).astype(np.float32); s = i.shape[0]; e = None
        if i.shape[0] != i.shape[1]: i = np.asarray(Image.fromarray(i.astype(np.uint8)).resize((2048, 2048), Image.LANCZOS)).astype(np.float32); s = 2048
        if p == 'helmet': e = box(s, (0, 260, 1024, 640)); i = clone(i, (520, 560, 0, 0), (620, 545, 676, 590))
        save('major', p, camo(i, e), tex(a, p, 'normal'), tex(a, p, 'specular'), None, 1024)
    head('major', a, (.98, .96, .94))
def head(id, a, ratio):
    c = load(a, 'head_color'); s = c.shape[0]; h, sa, v = hsv(G(c, (2, 2, 0))); sk = skinmask(c, box(s, (0, 60, 1024, 700)) * (v > .30)); y, x = np.mgrid[0:s, 0:s] / s * 1024; c = skin(c, sk, ratio); save(id, 'head', c, load(a, 'head_normal'), load(a, 'head_specular'), sk)
if __name__ == '__main__':
    for n in sys.argv[1:] or ['seven', 'kabir', 'vix', 'arjun', 'meera', 'ghost', 'major']: globals()[n](); print(n, 'done')
