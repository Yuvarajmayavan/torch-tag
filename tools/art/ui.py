# Draws the interface art: rw_icons.png (8 x 4 icons), rw_faces.png (radio portraits cut from the home poster), rw_panel.png
# (cut-corner panels). python3 ui.py
import cairocffi as C, numpy as np, cv2, math, os
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/Assets/Resources'); P = math.pi; S = 128
sf = C.ImageSurface(C.FORMAT_ARGB32, S * 8, S * 4); c = C.Context(sf); c.set_line_join(C.LINE_JOIN_ROUND); c.set_line_cap(C.LINE_CAP_ROUND)
def poly(*p, close=True): c.move_to(*p[0]); [c.line_to(*q) for q in p[1:]]; close and c.close_path()
def circ(x, y, r, a=0, b=2 * P): c.new_sub_path(); c.arc(x, y, r, a, b)
def L(w=8): c.set_line_width(w); c.stroke()
F = lambda: c.fill()
def rr(x, y, w, h, r): c.new_sub_path(); c.arc(x + w - r, y + r, r, -P / 2, 0); c.arc(x + w - r, y + h - r, r, 0, P / 2); c.arc(x + r, y + h - r, r, P / 2, P); c.arc(x + r, y + r, r, P, 1.5 * P); c.close_path()
def hole(): c.set_operator(C.OPERATOR_CLEAR); F(); c.set_operator(C.OPERATOR_OVER)
def star(x, y, R, r=.42, n=5, a0=-P / 2): poly(*[(x + math.cos(a0 + i * P / n) * (R if i % 2 == 0 else R * r), y + math.sin(a0 + i * P / n) * (R if i % 2 == 0 else R * r)) for i in range(2 * n)])
def fire(): 
    for i, x in enumerate((38, 64, 90)): c.move_to(x - 9, 58); c.curve_to(x - 9, 40, x - 4, 28, x, 22); c.curve_to(x + 4, 28, x + 9, 40, x + 9, 58); c.close_path(); F(); c.rectangle(x - 10, 62, 20, 34); F(); c.rectangle(x - 11.5, 99, 23, 7); F()
def aim(): circ(64, 64, 34); L(8); [(poly(a, b, close=False), L(8)) for a, b in (((64, 12), (64, 42)), ((64, 86), (64, 116)), ((12, 64), (42, 64)), ((86, 64), (116, 64)))]; circ(64, 64, 6); F()
def reload():
    poly((46, 40), (80, 40), (90, 104), (52, 110)); F(); 
    for i in range(3): poly((54 + i * 2, 56 + i * 15), (76 + i * 2, 53 + i * 15), close=False); c.set_operator(C.OPERATOR_CLEAR); L(5); c.set_operator(C.OPERATOR_OVER)
    poly((63, 32), (63, 14), close=False); L(8); poly((48, 24), (63, 8), (78, 24), close=False); L(8)
def swap(): poly((20, 46), (98, 46), close=False); L(10); poly((78, 24), (102, 46), (78, 68), close=False); L(10); poly((108, 84), (30, 84), close=False); L(10); poly((50, 62), (26, 84), (50, 106), close=False); L(10)
def pause(): c.rectangle(36, 28, 20, 72); F(); c.rectangle(72, 28, 20, 72); F()
def gear():
    poly(*[(64 + math.cos(i * P / 16 + P / 32) * (50 if (i // 2) % 2 == 0 else 38), 64 + math.sin(i * P / 16 + P / 32) * (50 if (i // 2) % 2 == 0 else 38)) for i in range(32)]); F(); circ(64, 64, 17); hole()
def missions():
    rr(28, 22, 72, 88, 8); F(); rr(46, 12, 36, 20, 6); F()
    for y in (50, 70, 90): poly((62, y), (88, y), close=False); c.set_operator(C.OPERATOR_CLEAR); L(7); poly((40, y - 1), (45, y + 5), (53, y - 7), close=False); L(6); c.set_operator(C.OPERATOR_OVER)
def coin(): circ(64, 64, 46); F(); circ(64, 64, 34); c.set_operator(C.OPERATOR_CLEAR); L(6); c.set_operator(C.OPERATOR_OVER); star(64, 64, 24); hole()
def lock(): rr(30, 56, 68, 54, 8); F(); c.new_sub_path(); c.arc(64, 54, 22, P, 0); L(11); circ(64, 78, 8); hole(); c.rectangle(60, 80, 8, 16); hole()
def bot():
    rr(26, 34, 76, 62, 14); F(); circ(64, 62, 17); hole(); circ(64, 62, 8); F(); c.rectangle(40, 100, 14, 12); F(); c.rectangle(74, 100, 14, 12); F(); poly((64, 34), (64, 18), close=False); L(6); circ(64, 15, 7); F()
def health(): poly((48, 20), (80, 20), (80, 48), (108, 48), (108, 80), (80, 80), (80, 108), (48, 108), (48, 80), (20, 80), (20, 48), (48, 48)); F()
def story():
    rr(40, 44, 48, 70, 8); F(); poly((52, 44), (52, 14), close=False); L(8); rr(50, 54, 28, 16, 3); hole()
    for y in (82, 94): poly((52, y), (76, y), close=False); c.set_operator(C.OPERATOR_CLEAR); L(5); c.set_operator(C.OPERATOR_OVER)
    for r in (14, 26): c.new_sub_path(); c.arc(74, 30, r, -P * .42, P * .1); L(6)
def waves():
    for i, y in enumerate((36, 62, 88)): poly((24, y + 14), (64, y - 10), (104, y + 14), close=False); L(12)
def duo():
    for x, k in ((44, 1), (86, .86)): circ(x, 40, 17 * k); F(); c.move_to(x - 30 * k, 106); c.curve_to(x - 30 * k, 66, x + 30 * k, 66, x + 30 * k, 106); c.close_path(); F()
def shield(): c.move_to(64, 12); c.line_to(106, 28); c.curve_to(106, 74, 90, 100, 64, 116); c.curve_to(38, 100, 22, 74, 22, 28); c.close_path(); F(); poly((44, 62), (59, 78), (86, 46), close=False); c.set_operator(C.OPERATOR_CLEAR); L(11); c.set_operator(C.OPERATOR_OVER)
def target():
    for r in (48, 30): circ(64, 64, r); L(8)
    circ(64, 64, 12); F()
def play(): poly((40, 22), (104, 64), (40, 106)); F()
def back(): poly((78, 24), (38, 64), (78, 104), close=False); L(14)
def person(): circ(64, 40, 22); F(); c.move_to(22, 112); c.curve_to(22, 62, 106, 62, 106, 112); c.close_path(); F()
def gate():
    c.save(); c.translate(64, 60); c.scale(.8, 1); circ(0, 0, 46); c.restore(); L(11); c.save(); c.translate(64, 60); c.scale(.8, 1); circ(0, 0, 24, .6, 5.2); c.restore(); L(7); c.rectangle(28, 108, 72, 10); F()
def core(): poly((64, 10), (102, 52), (64, 118), (26, 52)); F(); poly((26, 52), (102, 52), close=False); c.set_operator(C.OPERATOR_CLEAR); L(5); poly((64, 10), (48, 52), (64, 118), (80, 52)); L(4); c.set_operator(C.OPERATOR_OVER)
def uplink():
    poly((64, 60), (42, 114), close=False); L(8); poly((64, 60), (86, 114), close=False); L(8); poly((50, 94), (78, 94), close=False); L(6); circ(64, 50, 10); F()
    for r in (24, 40): c.new_sub_path(); c.arc(64, 50, r, -P * .28, P * .28); L(7); c.new_sub_path(); c.arc(64, 50, r, P * .72, P * 1.28); L(7)
def boss(): c.move_to(24, 58); c.curve_to(24, 14, 104, 14, 104, 58); c.curve_to(104, 76, 92, 82, 90, 92); c.line_to(90, 110); c.line_to(38, 110); c.line_to(38, 92); c.curve_to(36, 82, 24, 76, 24, 58); c.close_path(); F(); circ(47, 60, 12); hole(); circ(81, 60, 12); hole(); poly((64, 74), (56, 88), (72, 88)); hole(); [(poly((x, 98), (x, 112), close=False), c.set_operator(C.OPERATOR_CLEAR), L(5), c.set_operator(C.OPERATOR_OVER)) for x in (52, 64, 76)]
def home(): poly((64, 16), (114, 62), (98, 62), (98, 110), (76, 110), (76, 78), (52, 78), (52, 110), (30, 110), (30, 62), (14, 62)); F()
def plus(): c.rectangle(54, 24, 20, 80); F(); c.rectangle(24, 54, 80, 20); F()
def trash(): poly((34, 42), (94, 42), (88, 112), (40, 112)); F(); c.rectangle(26, 26, 76, 10); F(); c.rectangle(50, 14, 28, 12); F(); [(poly((x, 54), (x, 98), close=False), c.set_operator(C.OPERATOR_CLEAR), L(6), c.set_operator(C.OPERATOR_OVER)) for x in (54, 74)]
def edit(): poly((26, 84), (82, 28), (102, 48), (46, 104), (20, 110)); F(); poly((88, 22), (96, 14), (114, 32), (106, 40)); F()
def brush(): poly((58, 62), (100, 14), (116, 28), (72, 76)); F(); c.move_to(50, 68); c.curve_to(26, 74, 40, 100, 14, 108); c.curve_to(44, 122, 72, 110, 66, 84); c.close_path(); F()
def wrench(): c.new_sub_path(); c.arc(88, 40, 28, -P * .02, P * 1.52); c.line_to(86, 34); c.line_to(96, 44); c.close_path(); F(); poly((74, 40), (90, 56), (38, 112), (18, 92)); F()
def trophy(): poly((38, 16), (90, 16), (86, 58), (72, 76), (56, 76), (42, 58)); F(); c.rectangle(58, 72, 12, 24); F(); c.rectangle(38, 96, 52, 14); F(); c.new_sub_path(); c.arc(36, 36, 16, P * .4, P * 1.6); L(7); c.new_sub_path(); c.arc(92, 36, 16, -P * .6, P * .6); L(7)
def check(): poly((22, 68), (52, 98), (108, 32), close=False); L(16)
def st(): star(64, 68, 54); F()
I = [fire, aim, reload, swap, pause, gear, missions, coin, st, lock, bot, health, story, waves, duo, shield, target, play, back, person, gate, core, uplink, boss, home, plus, trash, edit, brush, wrench, trophy, check]
for i, f in enumerate(I):
    c.save(); c.rectangle(i % 8 * S, i // 8 * S, S, S); c.clip(); c.translate(i % 8 * S + 10, i // 8 * S + 10); c.scale(108 / 128, 108 / 128); c.set_source_rgba(1, 1, 1, 1); c.new_path(); f(); c.restore()
a = np.frombuffer(sf.get_data(), np.uint8).reshape(sf.get_height(), sf.get_stride() // 4, 4)[:, :S * 8].copy(); im = np.full_like(a, 255); im[..., 3] = a[..., 3]; cv2.imwrite(OUT + '/rw_icons.png', im)
# cut-corner panel: fill (white, soft light at the top) and a separate thin edge, 9-sliced at 40
N = 128; y, x = np.mgrid[0:N * 4, 0:N * 4] / 4 + .125
def cut(x, y, k1, k2, m): d = np.maximum(np.maximum(m - x, x - (N - m)), np.maximum(m - y, y - (N - m))); return np.maximum(d, np.maximum((k1 + m * 1.414 - (x + y)) * .7071 + m * .0, ((x + y) - (2 * N - k2 - m * 1.414)) * .7071))
down = lambda a: cv2.resize(a.astype(np.float32), (N, N), interpolation=cv2.INTER_AREA)
d = cut(x, y, 26, 26, 1); fill = np.clip(.5 - d * 4, 0, 1); edge = np.clip(1.6 - np.abs(d + 1.5) * 1.3, 0, 1) * (d < 0)
for n, v in (('rw_panel', fill * (.78 + .22 * (1 - y / N))), ('rw_edge', edge)): o = np.full((N, N, 4), 255, np.uint8); o[..., 3] = (np.clip(down(v), 0, 1) * 255).astype(np.uint8); cv2.imwrite(f'{OUT}/{n}.png', o)
# faces
po = cv2.imread(OUT + '/rw_studio.jpg'); print(po.shape); cv2.imwrite('/tmp/po.jpg', po); prev = np.zeros((S * 4, S * 8, 3), np.uint8) + 30; al = im[..., 3:] / 255; prev = (prev * (1 - al) + 255 * al).astype(np.uint8); cv2.imwrite('/tmp/icons.png', prev)
Fc = [(165, 8, 250), (398, 168, 222), (1522, 108, 232), (1756, 142, 222)]; tiles = []
for fx, fy, s in Fc: t = cv2.resize(po[fy:fy + s, fx:fx + s], (256, 256), interpolation=cv2.INTER_LANCZOS4).astype(float); g = np.linspace(1.12, .72, 256)[:, None, None]; tiles.append(np.clip(t * g, 0, 255))
yy, xx = np.mgrid[0:256, 0:256] / 127.5 - 1; r = np.hypot(xx, yy); a = np.arctan2(yy, xx); eye = np.zeros((256, 256, 3)); eye += np.array([28, 10, 8]); gl = np.exp(-(r / .55) ** 2) * 130
for k, v in ((0, .12), (1, .22), (2, 1.0)): eye[..., k] += gl * v
for R0, w, al in ((.72, .018, 200), (.55, .012, 160), (.34, .03, 255)): q = np.exp(-((r - R0) / w) ** 2) * al * (.45 + .55 * (np.sin(a * (6 if R0 > .6 else 3) + R0 * 9) > -.3)); eye += q[..., None] * np.array([.22, .32, 1.0])
eye += (np.exp(-(r / .13) ** 2) * 255)[..., None] * np.array([.75, .85, 1.0]); eye *= (.86 + .14 * (np.arange(256) // 3 % 2))[:, None, None]; tiles.append(np.clip(eye, 0, 255))
cv2.imwrite(OUT + '/rw_faces.jpg', np.hstack(tiles).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90]); cv2.imwrite('/tmp/faces.jpg', np.hstack(tiles).astype(np.uint8))
