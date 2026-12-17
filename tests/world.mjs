// Synthetic world for the tracking benches: people (pose, clothes, which way they face), a pose model with noise,
// camera pixels under different light, and the v6 / v7 appearance measurements taken from those pixels.
import { tileRects, newRects, features, NT } from '../js/appear.js';
import { unitOf as unitOfP } from './baseline_v6.mjs';
import { histRGBA, makeSig, partM } from './baseline_v6.mjs';

export const VW = 1280, VH = 720;
let seed = 1;
export const setSeed = s => { seed = s; };
export const rnd = () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
export const gauss = () => { let u = 0, v = 0; while (!u) u = rnd(); while (!v) v = rnd(); return Math.sqrt(-2 * Math.log(u)) * Math.cos(2 * Math.PI * v); };
export const U = (a, b) => a + (b - a) * rnd();
const pick = a => a[Math.floor(rnd() * a.length)];

/* ---------- clothes ---------- */
// shirts / trousers including look-alikes (black vs navy, red vs maroon, two greys, two blues)
export const SHIRT = [[200, 30, 40], [120, 25, 35], [30, 60, 170], [25, 35, 80], [40, 140, 60], [230, 230, 225], [25, 25, 30], [210, 170, 40], [120, 60, 150], [90, 90, 95], [150, 150, 155], [240, 120, 30], [40, 160, 170], [60, 110, 200], [200, 120, 150], [70, 50, 35]];
export const PANTS = [[25, 25, 30], [40, 55, 90], [90, 90, 95], [150, 130, 100], [30, 40, 60], [60, 80, 120]];
export const SKIN = [[224, 172, 140], [198, 134, 96], [160, 105, 70], [120, 80, 55], [90, 60, 40]];
export const HAIR = [[20, 15, 12], [60, 40, 25], [110, 80, 50], [30, 30, 30], [180, 150, 100]];
export const SHOES = [[240, 240, 240], [25, 25, 25], [120, 40, 40], [40, 60, 140], [150, 150, 150], [200, 160, 60]];
// random outfit; base: copy these fields (look-alike tests)
export function outfit(base = {}) {
  const shirt = pick(SHIRT);
  return Object.assign({
    skin: pick(SKIN), hair: pick(HAIR), shirtF: shirt, shirtB: rnd() < .25 ? pick(SHIRT) : shirt, print: rnd() < .3 ? pick(SHIRT) : null,
    long: rnd() < .4, pants: pick(PANTS), shorts: rnd() < .2, shoes: pick(SHOES), wk: U(.95, 1.2), leg: U(.92, 1.08)
  }, base);
}

/* ---------- body pose (state s: {x, H, face 0 front..1 side, ph walk phase, up phone up, back, hidden}) ---------- */
export function landmarks(s, o = {}) {
  const { x, H, face, ph, up } = s, d = s.back ? -1 : 1, top = 300 + .55 * H - H, k = 1 - .55 * face, P = new Array(33), lg = o.leg || 1;
  const at = (i, dx, fy) => P[i] = { x: x + d * dx * H, y: top + fy * H };
  const sym = (l, r, dx, fy) => { at(l, dx, fy); at(r, -dx, fy); };
  // legs longer/shorter: hips move up, the rest of the body with them (feet stay on the floor)
  const sh = (1 - lg) * .5;
  at(0, 0, .08 + sh); sym(1, 4, .012 * k, .065 + sh); sym(2, 5, .02 * k, .065 + sh); sym(3, 6, .028 * k, .065 + sh); sym(7, 8, .045 * (1 - .3 * face), .07 + sh); sym(9, 10, .012 * k, .1 + sh);
  const sw = .1 * (1 - .6 * face), hh = .055 * (1 - .5 * face); sym(11, 12, sw, .18 + sh); sym(23, 24, hh, .48 + sh);
  const sn = Math.sin(ph);
  if (up) { sym(13, 14, .12 * k, .33 + sh); sym(15, 16, .04, .27 + sh); sym(17, 18, .035, .29 + sh); sym(19, 20, .03, .255 + sh); sym(21, 22, .02, .265 + sh); }
  else { at(13, .15 * k, .34 + sh); at(14, -.15 * k, .34 + sh); at(15, .17 * k + .03 * sn, .49 + sh); at(16, -.17 * k - .03 * sn, .49 + sh); at(17, .175 * k + .03 * sn, .53 + sh); at(18, -.175 * k - .03 * sn, .53 + sh); at(19, .17 * k + .03 * sn, .535 + sh); at(20, -.17 * k - .03 * sn, .535 + sh); at(21, .16 * k + .03 * sn, .52 + sh); at(22, -.16 * k - .03 * sn, .52 + sh); }
  const ky = .72 + sh * .5;
  at(25, .055 * k + .04 * sn, ky); at(26, -.055 * k - .04 * sn, ky); at(27, .055 * k + .08 * sn, .955); at(28, -.055 * k - .08 * sn, .955);
  at(29, .055 * k + .08 * sn, .97); at(30, -.055 * k - .08 * sn, .97); at(31, .06 * k + .08 * sn, .985); at(32, -.06 * k - .08 * sn, .985);
  return P;
}
const capP = (a, b, r, z, c) => ({ k: 's', z, c, ax: a.x, ay: a.y, bx: b.x, by: b.y, r });
// true silhouette with zones (head / body / legs) and what each part shows (c)
export function truthShape(s, wk = 1, o = {}) {
  const P = landmarks(s, o), H = s.H, parts = [], hy = (P[7].y + P[8].y) / 2 - .0025 * H;
  parts.push({ k: 'e', z: 'head', c: 'head', x: s.x, y: hy, rx: .046 * H * wk, ry: .068 * H });
  parts.push(capP({ x: s.x, y: P[11].y - .06 * H }, { x: s.x, y: P[11].y }, .03 * H, 'body', 'skin'));
  const sw = Math.abs(P[11].x - s.x) + .035 * H * wk * (1 - .4 * s.face), hw = Math.abs(P[23].x - s.x) + .045 * H * wk;
  const ts = P[11].y - .015 * H, tb = P[23].y + .05 * H;
  for (const [a, b, c] of [[11, 13, 15], [12, 14, 16]]) { parts.push(capP(P[b], P[c], .025 * H * wk, 'body', 'farm')); parts.push({ k: 'e', z: 'body', c: 'skin', x: P[c].x, y: P[c].y + .015 * H, rx: .03 * H, ry: .035 * H }); parts.push(capP(P[a], P[b], .03 * H * wk, 'body', 'uarm')); }
  parts.push({ k: 'p', z: 'body', c: 'torso', pts: [[s.x + sw, ts], [s.x - sw, ts], [s.x - hw, tb], [s.x + hw, tb]], top: ts, bot: tb });
  for (const [a, b, c, d] of [[23, 25, 27, 31], [24, 26, 28, 32]]) { parts.push(capP(P[a], P[b], .05 * H * wk, 'legs', 'thigh')); parts.push(capP(P[b], P[c], .033 * H * wk, 'legs', 'shin')); parts.push(capP(P[c], P[d], .022 * H, 'legs', 'foot')); }
  let x0 = Infinity, x1 = -Infinity; for (const p of P) { x0 = Math.min(x0, p.x); x1 = Math.max(x1, p.x); }
  return { P, parts, H, bb: { x0: x0 - .08 * H, x1: x1 + .08 * H, y0: hy - .08 * H, y1: P[31].y + .03 * H } };
}
export const inside = (sh, x, y) => { let z = null; for (const p of sh.parts) if (partM(p, x, y) >= 0) { if (p.z === 'head' || (p.z === 'body' && z !== 'head') || !z) z = p.z; } return z; };
const inBB = (sh, x, y) => x >= sh.bb.x0 && x <= sh.bb.x1 && y >= sh.bb.y0 && y <= sh.bb.y1;
// front-most visible body at x, y (bigger = closer)
export function truthAt(world, x, y) {
  let best = null;
  for (const w of world) { if (w.hidden || !inBB(w.sh, x, y)) continue; const z = inside(w.sh, x, y); if (z && (!best || w.sh.H > best.H)) best = { id: w.p.id, zone: z, H: w.sh.H, w }; }
  return best;
}
export const phonePt = w => { const P = w.sh.P; return { x: (P[15].x + P[16].x) / 2, y: (P[15].y + P[16].y) / 2 - .02 * w.sh.H }; };

/* ---------- pixels ---------- */
// colour (0..255) of the scene at camera pixel x, y (front-most person, else background)
export function colourAt(world, x, y) {
  let best = null, bc = null;
  for (const w of world) {
    if (w.hidden || !inBB(w.sh, x, y) || (best && w.sh.H <= best.sh.H)) continue;
    let c = null;
    for (const p of w.sh.parts) {
      if (partM(p, x, y) < 0) continue;
      const o = w.p.look, s = w.s;
      if (p.c === 'head') c = s.back || y < p.y - .25 * p.ry ? o.hair : o.skin;
      else if (p.c === 'skin') c = o.skin;
      else if (p.c === 'farm') c = o.long ? (s.back ? o.shirtB : o.shirtF) : o.skin;
      else if (p.c === 'uarm') c = s.back ? o.shirtB : o.shirtF;
      else if (p.c === 'torso') {
        c = s.back ? o.shirtB : o.shirtF;
        if (!s.back && o.print && Math.abs(x - s.x) < .045 * w.sh.H && y > p.top + .06 * w.sh.H && y < p.top + .17 * w.sh.H) c = o.print;
        if (c !== o.shirtF || !o.print) { /* plain */ }
      }
      else if (p.c === 'thigh') c = o.pants;
      else if (p.c === 'shin') c = o.shorts ? o.skin : o.pants;
      else if (p.c === 'foot') c = o.shoes;
      if (c) break;
    }
    if (c) { best = w; bc = c; }
  }
  if (bc) return bc;
  const bx = Math.floor(x / 48), by = Math.floor(y / 48), h = Math.sin(bx * 12.9898 + by * 78.233) * 43758.5453, f = h - Math.floor(h);
  const g = 70 + 90 * f; return [g * (.9 + .2 * Math.sin(bx)), g, g * (.9 + .2 * Math.cos(by))];
}
// light, as the camera outputs it after auto exposure: { b image gain, cast [r,g,b] left after the phone's own white balance,
// noise sd, sat colour kept 0..1, hard: share of pixels in hard shadow (sun) }
export const LIGHT = {
  indoor: () => ({ b: U(.8, 1.1), cast: [1 + U(-.12, .12), 1, 1 + U(-.12, .12)], noise: 4, sat: 1, hard: 0, name: 'indoor' }),
  day: () => ({ b: U(.9, 1.2), cast: [1 + U(-.08, .06), 1, 1 + U(-.04, .1)], noise: 3, sat: 1, hard: .1, name: 'day' }),
  sun: () => ({ b: U(.95, 1.25), cast: [1 + U(0, .12), 1, 1 + U(-.12, 0)], noise: 3, sat: .95, hard: .45, name: 'sun' }),
  dusk: () => ({ b: U(.45, .65), cast: [1 + U(-.15, .2), 1, 1 + U(-.2, .1)], noise: 10, sat: .7, hard: 0, name: 'dusk' }),
  dark: () => ({ b: U(.12, .22), cast: [1 + U(-.2, .2), 1, 1 + U(-.2, .2)], noise: 16, sat: .35, hard: 0, name: 'dark' })
};
// how much colour can be trusted, as the phone estimates it from the image brightness (js/track.js colourTrust)
export const relOf = L => { const lum = 110 * L.b; return Math.max(0, Math.min(1, (lum - 35) / 55)); };
function px(c, L, out, i) {
  const sh = L.hard && rnd() < L.hard ? U(.45, .7) : U(.86, 1.1) * (L.hard ? 1.12 : 1), g = (c[0] + c[1] + c[2]) / 3;
  for (let k = 0; k < 3; k++) { const v = (g + (c[k] - g) * L.sat) * sh * L.b * L.cast[k] + gauss() * L.noise; out[i + k] = v < 0 ? 0 : v > 255 ? 255 : v; }
  out[i + 3] = 255;
}
// camera tiles for the appearance features (same geometry as the real crop in js/track.js)
export function renderTiles(R, world, L, tw) {
  const d = new Uint8ClampedArray(NT * tw * tw * 4), W = NT * tw;
  for (let t = 0; t < NT; t++) {
    const r = R[t]; if (!r.on) continue;
    const sx = (r.x1 - r.x0) / tw, sy = (r.y1 - r.y0) / tw;
    for (let j = 0; j < tw; j++) for (let i = 0; i < tw; i++) {
      // the camera averages a small area: take the colour at a slightly jittered point
      const x = r.x0 + (i + .5 + U(-.3, .3)) * sx, y = r.y0 + (j + .5 + U(-.3, .3)) * sy;
      const c = rnd() < .05 ? [U(20, 230), U(20, 230), U(20, 230)] : colourAt(world, x, y);
      px(c, L, d, (j * W + t * tw + i) * 4);
    }
  }
  return d;
}
const R0 = newRects();
// v7 appearance features of a detection (noisy landmarks l, 0..1) as this camera sees it
// self: the body measured (its parts covered by a closer body are dropped, as the tracker does with its silhouettes)
export function featOf(l, world, L, tw = 8, self = null) {
  const P = l.map(p => ({ x: p.x * VW, y: p.y * VH, c: Math.min(p.visibility ?? 1, p.presence ?? 1) }));
  const u = unitOfP(P); if (!u) return null;
  tileRects(P, u, R0);
  if (self) for (const r of R0) if (r.on) for (let k = 0; k <= 4; k++) { const x = r.ax + (r.bx - r.ax) * k / 4, y = r.ay + (r.by - r.ay) * k / 4; if (world.some(o => o !== self && !o.hidden && o.sh.H > self.sh.H && inBB(o.sh, x, y) && inside(o.sh, x, y))) { r.on = false; break; } }
  const d = renderTiles(R0, world, L, tw), wb = L.cast.map(c => (1 / c) * (1 + gauss() * .03)), lref = Math.min(240, 110 * L.b);
  return features(d, R0, wb, lref, P, u, relOf(L), null, tw);
}
// v6 clothing signature (torso + upper legs patches) from the same world
export function sigV6(w, world, L) {
  const sh = w.sh, P = sh.P, mk = part => {
    const d = new Uint8ClampedArray(24 * 24 * 4); let occ = 0;
    for (let i = 0; i < 576; i++) {
      let x, y;
      if (part === 'torso') { x = U(Math.min(P[11].x, P[12].x), Math.max(P[11].x, P[12].x)); y = U(P[11].y + .03 * sh.H, P[23].y - .02 * sh.H); }
      else { const s = rnd() < .5 ? [23, 25] : [24, 26], k = U(.1, .9); x = P[s[0]].x + (P[s[1]].x - P[s[0]].x) * k + gauss() * .02 * sh.H; y = P[s[0]].y + (P[s[1]].y - P[s[0]].y) * k; }
      const tr = truthAt(world, x, y); if (tr && tr.w !== w) occ++;
      px(rnd() < .08 ? [U(20, 230), U(20, 230), U(20, 230)] : colourAt(world, x, y), L, d, i * 4);
    }
    return part === 'legs' && occ > 400 ? null : d;
  };
  const wb = L.cast.map(c => (1 / c) * (1 + gauss() * .03)), lref = Math.min(240, 110 * L.b), t = mk('torso'), lg = mk('legs');
  return makeSig(histRGBA(t, wb, lref), lg && histRGBA(lg, wb, lref));
}

/* ---------- pose model output (noise, misses, occlusion); miss: chance a body is not found in a frame ---------- */
export function poseDetect(world, o = {}) {
  const out = [], miss = o.miss ?? .03, nz = o.noise ?? 1;
  for (const w of world) {
    if (w.hidden || rnd() < miss) continue;
    const front = world.filter(q => q !== w && !q.hidden && q.sh.H > w.sh.H);
    const occ = w.sh.P.map(p => p.x < 0 || p.x > VW || p.y < 0 || p.y > VH || front.some(q => inBB(q.sh, p.x, p.y) && inside(q.sh, p.x, p.y)));
    const key = [0, 7, 8, 11, 12, 13, 14, 15, 16, 23, 24, 25, 26], fr = key.filter(i => occ[i]).length / key.length;
    if (fr > .85 || (fr > .6 && rnd() < .7)) continue;
    const H = w.sh.H, l = w.sh.P.map((p, i) => {
      if (!occ[i]) return { x: (p.x + gauss() * .012 * nz * H) / VW, y: (p.y + gauss() * .012 * nz * H) / VH, visibility: U(.8, 1), presence: U(.85, 1) };
      if (rnd() < .75) return { x: (p.x + gauss() * .04 * H) / VW, y: (p.y + gauss() * .04 * H) / VH, visibility: U(.05, .45), presence: U(.3, .9) };
      return { x: (p.x + gauss() * .025 * H) / VW, y: (p.y + gauss() * .025 * H) / VH, visibility: U(.55, .85), presence: U(.6, .95) };   // wrongly "visible"
    });
    out.push({ l, w });
  }
  for (let i = out.length - 1; i > 0; i--) { const j = Math.floor(rnd() * (i + 1)); [out[i], out[j]] = [out[j], out[i]]; }
  return out;
}
export const worldOf = (people, t) => people.map(p => { const s = p.path(t); return { p, s, hidden: !!s.hidden, sh: truthShape(s, p.look.wk, p.look) }; });
