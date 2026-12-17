// Body tracking core: pure logic, no DOM (so it can be tested in node).
// - builds a body silhouette (head / body / legs) from MediaPipe pose landmarks
// - follows each person from frame to frame (motion prediction + keypoint matching)
// - decides who and which zone is under a screen point, and refuses when it is not sure
// - binds a flash code to the body that holds the phone, keeps it while the phone is hidden
// - names a body the moment it appears from the room's appearance looks (lobby scan + learned in play, js/appear.js),
//   fused over frames, one name per body, refused when two players look alike or the light is too poor
// All positions here are in camera-frame pixels; times are in ms (performance.now()).
import * as A from './appear.js';

// appearance (lobby scan) naming: posterior needed for a name from one frame / from accumulated frames
export const ACC = .985, ACC3 = .985, MULTI = 1.4;   // MULTI: evidence of n frames counts as this many frames (they are not independent)
export const L = { nose: 0, lEye: 2, rEye: 5, lEar: 7, rEar: 8, lSh: 11, rSh: 12, lEl: 13, rEl: 14, lWr: 15, rWr: 16, lIdx: 19, rIdx: 20, lHip: 23, rHip: 24, lKn: 25, rKn: 26, lAn: 27, rAn: 28, lFt: 31, rFt: 32 };
export const CFG = {
  VIS: .5,          // landmark confidence needed to count a body part
  FRESH: 260,       // a body must have been seen within this many ms to be hit
  MISSED_OK: 0,     // ...and in the newest pose frame (ms of slack)
  KEEP: 1000,       // a lost body is forgotten after this many ms
  PRED_MAX: 220,    // never predict motion further ahead than this
  DEPTH: 1.15,      // bodies whose size differs less than this are "side by side"
  LEAD: .12, LEAD_IN: .35, BLOCK: 600,        // side by side: the aimed body must be this much deeper inside (in body units)
  FRONT_NEAR: .25,  // a closer body this near the aim point makes the shot unsafe
  NEAR: .2, EDGE: .1, LIMB_EDGE: .16, LIMB_MIN: .04, FAR: .5, STALE: 130,
  GATE: .3,         // min association score
  REACQ: 110,       // a body missed for more than ~1.5 frames must look the same to keep its name
  SAME: .8, DIFF: .66, SWAP: .1,
  FEET: .35, SIZE_GAP: 1.2, DARK_GAP: 700,        // similar size: feet this much lower (body units) = in front
  BEHIND: .14, BEHIND_LIMB: .26,  // ...and with a body right behind the aim point, stay this far inside the front body
  GHOST: 1300, GHOST_EDGE: .16,   // a body lost behind this one in the last 2.5 s may stick out at its edges: no edge shots there
  SMOOTH: true
};
const cf = p => p ? Math.min(p.visibility ?? 1, p.presence ?? 1) : 0;
const dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
const mid = (a, b) => ({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 });

/* ---------- One-Euro filter (less jitter when still, little lag when moving) ---------- */
const alpha = (fc, dt) => 1 / (1 + 1 / (2 * Math.PI * fc * dt));
class Euro {
  constructor(minCut = 1.8, beta = 1.4, dCut = 1.2) { this.mc = minCut; this.b = beta; this.dc = dCut; this.t = null; }
  f(x, t, unit) {
    if (this.t == null || t - this.t > 400) { this.t = t; this.x = x; this.dx = 0; return x; }
    const dt = Math.max(.001, (t - this.t) / 1000); this.t = t;
    this.dx += alpha(this.dc, dt) * ((x - this.x) / dt - this.dx);
    this.x += alpha(this.mc + this.b * Math.abs(this.dx) / unit, dt) * (x - this.x);
    return this.x;
  }
}

/* ---------- body size unit (about one shoulder width, stable when turning sideways) ---------- */
export function unitOf(P) {
  const ok = i => P[i].c >= CFG.VIS; let u = 0;
  if (ok(11) && ok(12)) u = Math.max(u, dist(P[11], P[12]));
  if (ok(11) && ok(12) && ok(23) && ok(24)) u = Math.max(u, .72 * dist(mid(P[11], P[12]), mid(P[23], P[24])));
  else { if (ok(11) && ok(23)) u = Math.max(u, .72 * dist(P[11], P[23])); if (ok(12) && ok(24)) u = Math.max(u, .72 * dist(P[12], P[24])); }
  if (!u && ok(7) && ok(8)) u = 2.6 * dist(P[7], P[8]);   // head only: rough
  return u;
}

/* ---------- silhouette parts ---------- */
// part kinds: e = ellipse {x,y,rx,ry}, s = capsule {ax,ay,bx,by,r}, p = polygon {pts}
function segD(px, py, s) {
  const dx = s.bx - s.ax, dy = s.by - s.ay, l2 = dx * dx + dy * dy;
  const k = l2 ? Math.max(0, Math.min(1, ((px - s.ax) * dx + (py - s.ay) * dy) / l2)) : 0;
  return Math.hypot(px - s.ax - k * dx, py - s.ay - k * dy);
}
function polyM(px, py, pts) {      // signed distance: + inside
  let inside = false, d = Infinity;
  for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) {
    const [xi, yi] = pts[i], [xj, yj] = pts[j];
    if ((yi > py) !== (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi + 1e-9) + xi) inside = !inside;
    d = Math.min(d, segD(px, py, { ax: xi, ay: yi, bx: xj, by: yj }));
  }
  return inside ? d : -d;
}
export function partM(p, x, y) {
  if (p.k === 'e') { const q = Math.hypot((x - p.x) / p.rx, (y - p.y) / p.ry); return (1 - q) * Math.min(p.rx, p.ry); }
  if (p.k === 's') return p.r - segD(x, y, p);
  return polyM(x, y, p.pts);
}
const cap = (a, b, r, z) => ({ k: 's', z, ax: a.x, ay: a.y, bx: b.x, by: b.y, r });

// P: [{x,y,c}] in px. Returns { u, parts (hit test), fparts (where a phone can be), box, anchor }
export function shapeOf(P, u) {
  const ok = i => P[i].c >= CFG.VIS, parts = [], fparts = [];
  // head
  const hv = [0, 2, 5, 7, 8].filter(ok);
  let head = null;
  if (hv.length >= 2) {
    const cx = ok(7) && ok(8) ? (P[7].x + P[8].x) / 2 : hv.reduce((s, i) => s + P[i].x, 0) / hv.length;
    const ey = [2, 5, 7, 8].filter(ok), cy = (ey.length ? ey.reduce((s, i) => s + P[i].y, 0) / ey.length : P[0].y - .07 * u) - .03 * u;
    head = { k: 'e', z: 'head', x: cx, y: cy, rx: .24 * u, ry: .32 * u };
    parts.push(head); fparts.push({ ...head, rx: .34 * u, ry: .42 * u });
  }
  // torso
  const sh = ok(11) && ok(12), hp = ok(23) && ok(24);
  let top = null, bot = null, wt = 0, wb = 0;
  if (sh) { top = mid(P[11], P[12]); wt = dist(P[11], P[12]) / 2 + .19 * u; }
  else if (ok(11) && ok(23)) top = P[11]; else if (ok(12) && ok(24)) top = P[12];
  if (top) {
    if (hp) { bot = mid(P[23], P[24]); wb = dist(P[23], P[24]) / 2 + .2 * u; }
    else if (ok(23) && (ok(11) || !ok(24))) bot = P[23]; else if (ok(24)) bot = P[24];
    else { bot = { x: top.x, y: top.y + .6 * u }; wb = wt; }
    wt = Math.max(wt, .3 * u); wb = Math.max(wb, .28 * u);
    let dx = bot.x - top.x, dy = bot.y - top.y, len = Math.hypot(dx, dy) || 1; dx /= len; dy /= len;
    const nx = -dy, ny = dx, T = { x: top.x - dx * .06 * u, y: top.y - dy * .06 * u }, B = { x: bot.x + dx * .06 * u, y: bot.y + dy * .06 * u };
    const torso = { k: 'p', z: 'body', pts: [[T.x + nx * wt, T.y + ny * wt], [T.x - nx * wt, T.y - ny * wt], [B.x - nx * wb, B.y - ny * wb], [B.x + nx * wb, B.y + ny * wb]] };
    parts.push(torso); fparts.push(torso);
    if (head) { const n = cap(top, head, .13 * u, 'body'); parts.push(n); fparts.push(n); }
  }
  // arms + hands (count as body)
  for (const [s, e, w] of [[11, 13, 15], [12, 14, 16]]) {
    if (ok(s) && ok(e)) parts.push({ ...cap(P[s], P[e], .15 * u, 'body'), limb: 1 });
    if (ok(e) && ok(w)) { const f = { ...cap(P[e], P[w], .13 * u, 'body'), limb: 1 }; parts.push(f); fparts.push({ ...f, r: .14 * u }); }
    if (ok(w)) {
      const h = ok(e) ? { x: P[w].x + (P[w].x - P[e].x) * .25, y: P[w].y + (P[w].y - P[e].y) * .25 } : P[w];
      parts.push({ k: 'e', z: 'body', x: h.x, y: h.y, rx: .15 * u, ry: .16 * u, limb: 1 });
      fparts.push({ k: 'e', z: 'body', x: h.x, y: h.y, rx: .45 * u, ry: .45 * u });
    }
  }
  // legs
  for (const [h, k, a, f] of [[23, 25, 27, 31], [24, 26, 28, 32]]) {
    if (ok(h) && ok(k)) parts.push(cap(P[h], P[k], .25 * u, 'legs'));
    if (ok(k) && ok(a)) parts.push(cap(P[k], P[a], .17 * u, 'legs'));
    if (ok(a) && ok(f)) parts.push(cap(P[a], P[f], .1 * u, 'legs'));
  }
  // box
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity, n = 0;
  for (const p of P) { if (p.c < CFG.VIS) continue; n++; x0 = Math.min(x0, p.x); y0 = Math.min(y0, p.y); x1 = Math.max(x1, p.x); y1 = Math.max(y1, p.y); }
  if (n < 4 || !parts.length) return null;
  const box = { x0: x0 - .15 * u, y0: y0 - (head ? .4 : .15) * u, x1: x1 + .15 * u, y1: y1 + .08 * u };
  return { u, parts, fparts, box };
}
const ZR = { head: 3, body: 2, legs: 1 };
// how deep (body units, + = inside) a point is in this silhouette, and which zone
export function hitShape(sh, x, y, flash) {
  let m = -Infinity, zone = null, zm = -Infinity, limb = false;
  for (const p of flash ? sh.fparts : sh.parts) {
    const v = partM(p, x, y) / sh.u; if (v > m) m = v;
    if (v >= 0 && (!zone || ZR[p.z] > ZR[zone] || (p.z === zone && v > zm))) { zone = p.z; zm = v; limb = !!p.limb; }
  }
  return { m, zone, limb };
}
// box around the torso polygon, and how much of it another body's silhouette covers (sampled)
export function torsoBox(sh) {
  const p = sh && sh.parts.find(q => q.k === 'p'); if (!p) return null;
  const xs = p.pts.map(q => q[0]), ys = p.pts.map(q => q[1]);
  return { x0: Math.min(...xs), y0: Math.min(...ys), x1: Math.max(...xs), y1: Math.max(...ys) };
}
export function overlapFrac(b, sh) {
  let n = 0;
  for (let i = 0; i < 5; i++) for (let j = 0; j < 5; j++) { const x = b.x0 + (b.x1 - b.x0) * (i + .5) / 5, y = b.y0 + (b.y1 - b.y0) * (j + .5) / 5; if (hitShape(sh, x, y).m >= 0) n++; }
  return n / 25;
}
export const iou = (a, b) => { const ix = Math.max(0, Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0)), iy = Math.max(0, Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0)), i = ix * iy; return i / ((a.x1 - a.x0) * (a.y1 - a.y0) + (b.x1 - b.x0) * (b.y1 - b.y0) - i + 1e-9); };
const shiftBox = (b, dx, dy) => ({ x0: b.x0 + dx, y0: b.y0 + dy, x1: b.x1 + dx, y1: b.y1 + dy });

/* ---------- appearance (v7 features from js/appear.js) ---------- */
export const SIG_LEN = A.FLEN;
// similarity 0..1 of two observations of a body (1 same, 0.5 at the "unknown" distance)
export const simSig = (a, b) => A.sim(a, b);
// running look of a body: per part, blend in the new observation where it was seen
export function mergeSig(old, F, k = .3) {
  if (!F || F.length !== A.FLEN) return old;
  if (!old || old.length !== A.FLEN) return F.slice();
  const out = old.slice();
  for (let p = 0; p < A.NP; p++) {
    if (!A.partSeen(F, p)) continue;
    const o = p * A.PW, ho = A.partSeen(old, p);
    for (let i = o; i < o + A.PW; i++) out[i] = ho ? old[i] * (1 - k) + F[i] * k : F[i];
  }
  if (F[A.F_LEG] > 0) out[A.F_LEG] = old[A.F_LEG] > 0 ? old[A.F_LEG] * (1 - k) + F[A.F_LEG] * k : F[A.F_LEG];
  out[A.F_VIEW] = 0; out[A.F_REL] = F[A.F_REL]; out[A.F_LUM] = old[A.F_LUM] * (1 - k) + F[A.F_LUM] * k;
  return out;
}
// lowest point of the feet (camera px), or null
function feetY(P) { let y = -Infinity; for (const i of [27, 28, 31, 32]) if (P[i].c >= CFG.VIS) y = Math.max(y, P[i].y); return y > -Infinity ? y : null; }
// depth order of two bodies: 1 = a is in front of b, -1 = behind, 0 = unknown (side by side).
// Bigger body = closer; for similar sizes, feet lower in the image = closer (people stand on the same floor).
export function order(a, b) {
  if (a.u > b.u * CFG.DEPTH) return 1; if (b.u > a.u * CFG.DEPTH) return -1;
  const fa = a.feet, fb = b.feet; if (fa == null || fb == null) return 0;
  const d = (fa - fb) / ((a.u + b.u) / 2);
  return d > CFG.FEET ? 1 : d < -CFG.FEET ? -1 : 0;
}

/* ---------- tracker ---------- */
let NEXT = 1;
export class Tracker {
  constructor(opt = {}) { this.tracks = []; this.vw = 1280; this.vh = 720; this.opt = opt; this.t = 0; this.gallery = []; this.twin = new Set(); this.env = { rel: 1 }; this.R = A.newRects(); }
  // room looks: [{id, look}] (js/appear.js). Everyone but this phone's own player.
  // Players whose looks are too alike (same team shirt, same clothes) are "twins": only their flash names them.
  setGallery(list) {
    this.gallery = (list || []).filter(g => g && g.id && g.look && g.look.p && g.look.p.length);
    this.twin = new Set();
    const G = this.gallery;
    for (let i = 0; i < G.length; i++) for (let j = i + 1; j < G.length; j++) if (A.lookGap(G[i].look, G[j].look) < A.TWIN) { this.twin.add(G[i].id); this.twin.add(G[j].id); }
  }
  // dets: MediaPipe landmark lists (normalised 0..1); tF: frame time; sigOf(i): appearance features of detection i (or null)
  // env: { rel } how much colours can be trusted in this light (0 dark .. 1 good)
  update(dets, tF, vw, vh, sigOf = () => null, env = null) {
    if (env) this.env = env;
    if (this.env.rel < .3) sigOf = () => null;     // too dark: colours are noise, don't judge bodies by them
    if (this.t && tF > this.t) this.dtF = this.dtF ? this.dtF * .8 + (tF - this.t) * .2 : tF - this.t;
    this.vw = vw; this.vh = vh; this.t = tF;
    const reacq = Math.max(CFG.REACQ, 1.5 * (this.dtF || 83));
    const memo = new Map(), sig = i => { if (!memo.has(i)) memo.set(i, sigOf(i)); return memo.get(i); };
    let D = [];
    dets.forEach((l, i) => {
      const P = l.map(p => ({ x: p.x * vw, y: p.y * vh, c: cf(p) })), u = unitOf(P); if (!u) return;
      const sh = shapeOf(P, u); if (!sh) return;
      D.push({ i, P, u, box: sh.box, q: P.reduce((s, p) => s + p.c, 0) });
    });
    // the model sometimes puts two skeletons on one person: keep the stronger
    D.sort((a, b) => b.q - a.q); D = D.filter((d, k) => !D.slice(0, k).some(e => iou(e.box, d.box) > .6 && this.oks(e.P, d.P, d.u) > .6));
    const T = this.tracks, pairs = [];
    for (const t of T) {
      const dt = Math.min(CFG.PRED_MAX * 2, tF - t.tObs), dx = t.vx * dt, dy = t.vy * dt, pb = shiftBox(t.pb, dx, dy);
      const PP = t.S.map(p => ({ x: p.x + dx, y: p.y + dy, c: p.c }));
      for (const d of D) {
        const r = d.u / t.u; if (r < .65 || r > 1.55) continue;
        // predicted position, or where it was last seen (people stop and turn suddenly)
        const o1 = this.oks(PP, d.P, t.u), o2 = this.oks(t.S, d.P, t.u), s1 = .5 * iou(pb, d.box) + .5 * o1, s2 = .5 * iou(t.pb, d.box) + .5 * o2;
        const s = Math.max(s1, s2), o = s1 >= s2 ? o1 : o2;
        if (s < CFG.GATE || o < .15) continue;
        pairs.push({ t, d, s });
      }
    }
    pairs.sort((a, b) => b.s - a.s);
    const usedT = new Set(), usedD = new Set(), got = [];
    for (const p of pairs) {
      if (usedT.has(p.t) || usedD.has(p.d)) continue;
      // a body lost for a while must still look like itself
      let keepId = true;
      if (tF - p.t.tObs > reacq && (p.t.pid || p.t.app)) {
        // the room's looks decide first: still this player -> keep the name; clearly another player -> not this body
        const g = p.t.pid && this.gallery.length && sig(p.d.i) ? A.classify(sig(p.d.i), this.gallery, { rel: this.env.rel }) : null;
        if (g && g.id && g.id !== p.t.pid && g.post >= ACC) continue;
        const own = g && g.id === p.t.pid && g.post >= .9;
        const s = own ? 1 : p.t.app ? simSig(sig(p.d.i), p.t.app) : 0;
        if (!own && p.t.app && sig(p.d.i) && s < CFG.DIFF) continue;             // someone else: do not join
        if (s < CFG.SAME) keepId = false;
        // no looks to check (dark): a short gap, same size, nobody else near and no overlap since = the same body
        if (!keepId && !sig(p.d.i) && tF - p.t.tObs < CFG.DARK_GAP && !p.t.mix.size && Math.abs(Math.log(p.d.u / p.t.u)) < .15 &&
          !T.some(o => o !== p.t && tF - o.tObs < 1000 && iou(shiftBox(o.pb, ...this.offset(o, tF)), p.d.box) > .02)) keepId = true;
      }
      usedT.add(p.t); usedD.add(p.d); got.push(p);
      if (!keepId) this.clear(p.t);
      // another body almost as good a match: these two could have swapped
      for (const q of pairs) if (q.d === p.d && q.t !== p.t && q.s >= p.s - .15 && tF - q.t.tObs < 400) this.contest(p.t, q.t, tF);
    }
    // second chance for a lone body and a lone detection close together (sudden stop or turn)
    for (const t of T) {
      if (usedT.has(t) || tF - t.tObs > reacq) continue;
      const near = D.filter(d => !usedD.has(d) && d.u / t.u > .65 && d.u / t.u < 1.55 && iou(t.pb, d.box) > .05);
      if (near.length !== 1 || T.some(o => o !== t && !usedT.has(o) && iou(o.pb, near[0].box) > .05)) continue;
      usedT.add(t); usedD.add(near[0]); got.push({ t, d: near[0], s: 0 });
    }
    for (const { t, d } of got) this.observe(t, d, tF);
    for (const d of D) if (!usedD.has(d)) { const t = this.newTrack(d, tF); T.push(t); got.push({ t, d }); }
    // overlapping bodies can swap identity inside the pose model: mark them
    const live = got.map(g => g.t);
    for (let a = 0; a < live.length; a++) for (let b = a + 1; b < live.length; b++) if (iou(live[a].pb, live[b].pb) > .2) this.contest(live[a], live[b], tF);
    // a body that just vanished where another one stands was probably hidden by it, or became it
    for (const o of T) {
      if (live.includes(o) || tF - o.tObs > 400) continue;
      const [dx, dy] = this.offset(o, tF), pb = shiftBox(o.pb, dx, dy);
      for (const t of live) if (iou(pb, t.pb) > .2) {
        this.contest(t, o, tF);
        if (order(t, o) >= 0) {        // remember where it went behind this body (and how fast it was moving relative to it)
          if (!t.ghost || t.ghost.tid !== o.tid) t.ghost = { tid: o.tid, t0: tF, rel: (pb.x0 + pb.x1 - t.pb.x0 - t.pb.x1) / 2, dv: o.vx - t.vx, t: tF };
          else t.ghost.t = tF;
        }
      }
    }
    for (const g of got) g.t.det = g.d.i;
    // while bodies overlap, a name is only trusted if this frame's clothing still matches it (not the other one)
    for (const t of live) {
      if (!t.mix.size || !t.pid || !t.app) continue;
      // the clothing crop must not be covered by another body (it would show that body's clothes)
      const tb = torsoBox(t.sh); if (!tb || live.some(o => o !== t && o.sh && overlapFrac(tb, o.sh) > .12)) continue;
      const s = sig(t.det); if (!s) continue;
      const own = simSig(s, t.app); let other = 0;
      for (const tid of t.mix.keys()) { const o = T.find(x => x.tid === tid); if (o && o.app) other = Math.max(other, simSig(s, o.app)); }
      if (own >= CFG.SAME && own - other >= .08) t.okT = tF;
    }
    // resolve swaps once bodies have separated, using each body's own clothing
    for (const t of live) for (const [tid, e] of t.mix) {
      if (tF - e.l < 150) continue;
      const o = T.find(x => x.tid === tid);
      if (o && live.includes(o)) {
        if (iou(t.pb, o.pb) > 0 && tF - e.l < 600) continue;          // wait until they stand clear (clean clothing view)
        this.resolve(t, o, sig, e); t.mix.delete(tid); o.mix.delete(t.tid);
      }
      else if (!o || tF - o.tObs > 400) { this.resolveSolo(t, o, sig, e); t.mix.delete(tid); }
    }
    // learn each body's own look while it stands clear of everyone
    for (const t of live) {
      if (tF - t.appT < 350 || t.mix.size) continue;
      const pad = shiftBox(t.pb, 0, 0); pad.x0 -= .2 * t.u; pad.x1 += .2 * t.u;
      if (live.some(o => o !== t && iou(pad, o.pb) > 0)) continue;
      const s = sig(t.det); if (!s) continue;
      if (t.app && simSig(s, t.app) < CFG.DIFF) { this.clear(t); t.app = s; t.appT = tF; t.appN = 1; continue; }   // not the same person any more
      t.app = mergeSig(t.app, s, .25); t.appT = tF; t.appN = (t.appN || 0) + 1;
    }
    if (this.gallery.length) this.name(live, tF, sig);
    for (let i = T.length - 1; i >= 0; i--) if (tF - T[i].tObs > CFG.KEEP) T.splice(i, 1);
    return T;
  }
  // parts of t's look that a closer body covers this frame (bit k = part k hidden)
  hidden(t, live) {
    const R = A.tileRects(t.R, t.u, this.R); let mask = 0;
    const fr = live.filter(o => o !== t && o.sh && order(o, t) >= 0 && iou(o.pb, t.pb) > 0);
    if (!fr.length) return 0;
    for (let k = 0; k < A.NT; k++) {
      const r = R[k], bit = 1 << A.TILE_PART[k]; if (!r.on || mask & bit) continue;
      for (let j = 0; j <= 4 && !(mask & bit); j++) {
        const x = r.ax + (r.bx - r.ax) * j / 4, y = r.ay + (r.by - r.ay) * j / 4;
        for (const o of fr) if (hitShape(o.sh, x, y).m >= -.05) { mask |= bit; break; }
      }
    }
    return mask;
  }
  // names from the room's looks: one frame when sure, else a few frames together; one name per body
  name(live, tF, sig) {
    const G = this.gallery, rel = this.env.rel, cand = [];
    for (const t of live) {
      if (!t.ev) { t.ev = new Map(); t.evn = 0; }
      for (const [k, v] of t.ev) t.ev.set(k, v * .5); t.evn *= .5;
      t.inst = null;
      const F0 = sig(t.det); if (!F0) continue;
      const mask = this.hidden(t, live), F = mask ? A.dropParts(F0.slice(), mask) : F0;
      if (!A.partSeen(F, 1) && !A.partSeen(F, 2)) continue;                     // torso hidden: no look this frame
      const r = A.classify(F, G, { rel }); if (!r.id) continue;
      t.inst = { id: r.id, post: r.post, t: tF };
      if (t.mix.size) { t.ev.clear(); t.evn = 0; }                              // overlapping: only this frame's look counts
      const lu = r.ll.get('');
      for (const k of new Set([...t.ev.keys(), ...r.ll.keys()])) t.ev.set(k, (t.ev.get(k) ?? 0) + (r.ll.has(k) ? r.ll.get(k) : lu));
      t.evn += 1;
      if (t.inst.id === t.pid && r.post >= .9) t.okT = tF;                    // name re-checked by its look this frame
    }
    // accumulated posterior per body
    for (const t of live) {
      t.acc = null; if (!t.ev || !t.evn || !t.ev.size) continue;
      const k = Math.min(t.evn, MULTI) / t.evn; let mx = -Infinity, best = null, bl = -Infinity, z = 0;
      for (const [id, l] of t.ev) mx = Math.max(mx, l * k);
      for (const [id, l] of t.ev) { z += Math.exp(l * k - mx); if (id && l * k > bl) { bl = l * k; best = id; } }
      t.acc = best ? { id: best, post: Math.exp(bl - mx) / z, own: t.pid ? Math.exp((t.ev.get(t.pid) ?? -1e9) * k - mx) / z : 0 } : null;
      const i = t.inst, a = t.acc;
      const c = i && i.post >= ACC && (!a || a.id === i.id) ? { id: i.id, post: i.post } : a && a.post >= ACC3 && (!i || i.id === a.id) ? a : null;
      if (c && (!t.mix.size || (i && i.id === c.id && i.post >= ACC))) cand.push({ t, id: c.id, post: c.post });
    }
    // a flash name holds its player; otherwise best first, and two bodies wanting the same player get neither
    const held = new Set(this.tracks.filter(x => x.conf === 'flash' && tF - x.tObs < CFG.KEEP).map(x => x.pid));
    cand.sort((a, b) => b.post - a.post);
    const given = new Map();
    for (const c of cand) {
      if (c.t.conf === 'flash' || held.has(c.id) || this.twin.has(c.id)) continue;
      if (cand.some(o => o !== c && o.id === c.id && o.t.conf !== 'flash')) continue;
      if (live.some(o => o !== c.t && o.acc && o.acc.id === c.id && o.acc.post >= .5)) continue;
      given.set(c.t, c);
    }
    for (const t of live) {
      const g = given.get(t);
      if (t.conf === 'flash') {
        // the flash said one player, the look clearly says another for a while: trust neither
        if (t.inst && t.inst.id !== t.pid && t.inst.post >= .995 && t.acc && t.acc.own < .01) { if (++t.bad >= 3) this.clear(t); } else t.bad = 0;
        continue;
      }
      if (g) { if (t.pid !== g.id) { t.how = 'look@' + Math.round(tF); t.okT = tF; } t.pid = g.id; t.conf = 'look'; t.score = g.post; continue; }
      if (t.conf === 'look' && (held.has(t.pid) || (t.acc && t.acc.own < .5 && t.inst) || (t.inst && t.inst.id !== t.pid && t.inst.post >= .9))) this.clear(t);
    }
    for (const t of this.tracks) if (t.conf === 'look' && !live.includes(t) && held.has(t.pid)) this.clear(t);
  }
  // looks learned during play for players named by their flash and standing clear: [{id, F}] (the room shares them)
  learned(now, minN = 8) {
    const out = [];
    for (const t of this.tracks) {
      if (t.conf !== 'flash' || !t.app || t.appN < minN || now - t.flashT > 4000 || t.mix.size || now - t.tObs > 200) continue;
      // only when the room's looks already tell this player apart (two players dressed alike: learning one would bias it)
      if (this.gallery.length > 1) { const r = A.classify(t.app, this.gallery, { rel: 1 }); if (r.id !== t.pid || r.post < .9 || r.p2 > .02) continue; }
      out.push({ id: t.pid, F: t.app });
    }
    return out;
  }
  oks(A, B, u) {
    let s = 0, n = 0; const k2 = 2 * (.45 * u) ** 2;
    for (let i = 0; i < A.length; i++) { if (A[i].c < CFG.VIS || B[i].c < CFG.VIS) continue; const d2 = (A[i].x - B[i].x) ** 2 + (A[i].y - B[i].y) ** 2; s += Math.exp(-d2 / k2); n++; }
    return n >= 3 ? s / n : 0;
  }
  newTrack(d, tF) {
    const t = { tid: NEXT++, pid: null, conf: '', score: 0, born: tF, tObs: tF, vx: 0, vy: 0, u: d.u, S: null, R: null, f: d.P.map(() => [new Euro(), new Euro()]), mix: new Map(), app: null, appT: -1e9, flashT: 0, pend: null, votes: null, n: 0, ev: null, evn: 0, inst: null, acc: null, bad: 0, feet: null, appN: 0 };
    this.observe(t, d, tF); return t;
  }
  observe(t, d, tF) {
    const dt = tF - t.tObs;
    if (t.R && dt > 0) {   // velocity: median movement of points seen in both frames (robust to parts appearing)
      const mx = [], my = [];
      for (let i = 0; i < d.P.length; i++) if (d.P[i].c >= CFG.VIS && t.R[i].c >= CFG.VIS) { mx.push(d.P[i].x - t.R[i].x); my.push(d.P[i].y - t.R[i].y); }
      if (mx.length >= 3) {
        const med = a => a.sort((x, y) => x - y)[a.length >> 1], vx = med(mx) / dt, vy = med(my) / dt, k = dt > 300 ? 1 : .8;
        const lim = 10 * d.u / 1000; t.vx += k * (Math.max(-lim, Math.min(lim, vx)) - t.vx); t.vy += k * (Math.max(-lim, Math.min(lim, vy)) - t.vy);
      }
    }
    t.R = d.P; t.u = t.n ? t.u * .6 + d.u * .4 : d.u; t.n++;
    t.S = d.P.map((p, i) => CFG.SMOOTH ? { x: t.f[i][0].f(p.x, tF, t.u), y: t.f[i][1].f(p.y, tF, t.u), c: t.S ? t.S[i].c * .4 + p.c * .6 : p.c } : { ...p });
    const sh = shapeOf(t.S, t.u) || shapeOf(d.P, d.u);
    t.sh = sh; t.pb = sh.box; t.tObs = t.seen = tF; t.feet = feetY(t.S);
    t.box = { x0: sh.box.x0 / this.vw, y0: sh.box.y0 / this.vh, x1: sh.box.x1 / this.vw, y1: sh.box.y1 / this.vh };   // 0..1, for drawing
  }
  contest(a, b, tF) {
    if (a === b) return;
    for (const [x, y] of [[a, b], [b, a]]) { const e = x.mix.get(y.tid); if (e) e.l = tF; else x.mix.set(y.tid, { f: tF, l: tF, u: x.u, uo: y.u }); }
  }
  // body size before the overlap vs now: 1 = same order (keep), -1 = swapped, 0 = can't tell (sizes too close).
  // Used when looks can't decide (dark): people at different distances rarely trade sizes during one crossing.
  sizeSays(a, b, e) {
    const ua = e.u, ub = e.uo; if (!ua || !ub || !a.u || !b.u || Math.max(ua, ub) / Math.min(ua, ub) < CFG.SIZE_GAP) return 0;
    const L = Math.log, keep = Math.abs(L(a.u / ua)) + Math.abs(L(b.u / ub)), swap = Math.abs(L(a.u / ub)) + Math.abs(L(b.u / ua));
    return swap - keep > .14 && keep < .12 ? 1 : keep - swap > .14 && swap < .12 ? -1 : 0;
  }
  // the flash re-confirmed this name after the overlap began
  pinned(t, e) { return t.conf === 'flash' && t.flashT >= e.f; }
  // does this body still look like itself, and not like the other one?
  looksOwn(t, s, other) {
    if (!t.app || !s) return false;
    const own = simSig(s, t.app);
    return own >= CFG.SAME && own - (other && other.app ? simSig(s, other.app) : 0) >= CFG.SWAP;
  }
  clear(t) { t.pid = null; t.conf = ''; t.score = 0; t.votes = null; t.pend = null; if (t.ev) { t.ev.clear(); t.evn = 0; } }
  swapId(a, b) { a.how = b.how = 'swap@' + Math.round(this.t); for (const k of ['pid', 'conf', 'score', 'flashT', 'votes']) { const v = a[k]; a[k] = b[k]; b[k] = v; } }
  resolve(a, b, sig, e) {
    if (!a.pid && !b.pid) return;
    const sa = sig(a.det), sb = sig(b.det), pa = this.pinned(a, e), pb = this.pinned(b, e);
    if (pa || pb) { for (const [t, s, o, p] of [[a, sa, b, pa], [b, sb, a, pb]]) if (!p && t.pid && !this.looksOwn(t, s, o)) this.clear(t); return; }
    if (!sa || !sb || !a.app || !b.app) {
      const z = this.sizeSays(a, b, e);
      if (z === 1) return;
      if (z === -1) { this.swapId(a, b); const x = a.app; a.app = b.app; b.app = x; return; }
      if (!sa || !sb) { this.clear(a); this.clear(b); return; }
    }
    if (a.app && b.app) {
      if (simSig(a.app, b.app) > .93) { this.clear(a); this.clear(b); return; }   // they look the same: cannot tell
      const keep = simSig(sa, a.app) + simSig(sb, b.app), swap = simSig(sa, b.app) + simSig(sb, a.app);
      if (keep - swap >= CFG.SWAP) return;
      if (swap - keep >= 2 * CFG.SWAP && simSig(sa, b.app) >= CFG.SAME && simSig(sb, a.app) >= CFG.SAME) { this.swapId(a, b); const x = a.app; a.app = b.app; b.app = x; return; }
      this.clear(a); this.clear(b); return;
    }
    // only one of them has a known look
    const [k, o, sk, so] = a.app ? [a, b, sa, sb] : [b, a, sb, sa];
    if (!k.app) { this.clear(a); this.clear(b); return; }
    const own = simSig(sk, k.app), other = simSig(so, k.app);
    if (own - other >= CFG.SWAP && own >= CFG.SAME) { if (o.pid) this.clear(o); return; }
    if (other - own >= CFG.SWAP && other >= CFG.SAME) { this.swapId(k, o); k.app = null; return; }
    this.clear(a); this.clear(b);
  }
  resolveSolo(t, gone, sig, e) {
    if (!t.pid || this.pinned(t, e)) return;
    const s = sig(t.det);
    if (!s && gone && Math.max(e.u, e.uo) / Math.min(e.u, e.uo) >= CFG.SIZE_GAP && Math.abs(Math.log(t.u / e.u)) < .1) return;   // dark: same size as before, the other was clearly not
    if (!this.looksOwn(t, s, gone)) this.clear(t);
  }
  // can be shot: seen in the newest processed frame (a body the model just lost may have walked off or been swapped)
  fresh(t, now) { return now - t.tObs <= CFG.FRESH && t.tObs >= this.t - (CFG.MISSED_OK || 0); }
  // the silhouette moved to time "now" (camera-to-trigger delay compensation)
  offset(t, now) { const dt = Math.max(0, Math.min(CFG.PRED_MAX, now - t.tObs)); return [t.vx * dt, t.vy * dt]; }
  // who is at camera pixel x,y at time now. Returns {t, zone, m}, {amb: true} or null.
  pick(x, y, now, flash = false) {
    const C = this.C || (this.C = []); C.length = 0;
    for (const t of this.tracks) {
      // bodies lost a moment ago may still be standing in front: they can block a shot but not take one
      if (!t.sh || now - t.tObs > CFG.BLOCK) continue;
      const [dx, dy] = this.offset(t, now), h = hitShape(t.sh, x - dx, y - dy, flash), ok = this.fresh(t, now);
      C.push({ t, u: t.u, feet: t.feet == null ? null : t.feet + dy, m: h.m, zone: h.zone, limb: h.limb, ok });
    }
    let best = null;
    for (const c of C) {
      if (c.m < 0 || !c.ok) continue;
      // the aimed body: the one in front of every other body that also contains the point; side by side: the deeper hit
      if (!best) { best = c; continue; }
      const o = order(c, best);
      if (o > 0 || (o === 0 && c.m > best.m)) best = c;
    }
    if (!best) return null;
    const stale = now - best.t.tObs > CFG.STALE, lm = best.zone === 'legs' || best.limb, k = this.env.rel < .3 ? 1.6 : 1;   // dark: joints are noisier
    if (best.m < (lm ? CFG.LIMB_MIN : 0)) return { amb: true };   // arms and legs move fast: stay off their edges
    for (const c of C) {
      if (c === best || c.m < -CFG.FAR) continue;
      if (best.m < k * (lm ? CFG.LIMB_EDGE : CFG.EDGE)) return { amb: true }; // edge of a body with someone else close by
      const ag = Math.max(0, now - c.t.tObs - 100) * .0015;            // a body not seen for a while may be further off its prediction
      if (c.m < -(CFG.NEAR + ag)) continue;
      if (stale) return { amb: true };                                   // not seen in the last frame: maybe hidden by this one
      const o = order(c, best);
      if (o > 0) { if (c.m >= -(CFG.FRONT_NEAR + ag)) return { amb: true }; }   // a closer body right there
      else if (o === 0) return { amb: true };                            // side by side: who is in front is unknown
      else if (best.m < k * (lm ? CFG.BEHIND_LIMB : CFG.BEHIND)) return { amb: true };   // near our edge, someone behind right there
    }
    // someone vanished behind this body in the last seconds and may still be there: its edges may be that person
    const gh = best.t.ghost;
    if (gh && best.m < CFG.GHOST_EDGE && now - gh.t < CFG.GHOST) {
      const [bx] = this.offset(best.t, now), cx = (best.t.pb.x0 + best.t.pb.x1) / 2 + bx, u = best.t.u;
      const gx = gh.rel + Math.max(-1.2 * u, Math.min(1.2 * u, gh.dv * (now - gh.t0)));   // where it would be now, relative to this body
      if (lm || Math.abs(gx) < .3 * u || Math.sign(gx) === Math.sign(x - cx)) return { amb: true };
    }
    // overlapping bodies: the name must have been re-checked (flash or look) just now
    if (!flash && best.t.mix.size && best.t.pid && !((best.t.okT || -1e9) >= best.t.tObs)) return { amb: true, t: best.t };
    return { t: best.t, zone: best.zone || 'body', m: best.m };
  }
  // a flash code `id` was seen at camera pixel x,y. Gives that name to the body holding it.
  bindFlash(id, x, y, now, score) {
    const r = this.pick(x, y, now, true); if (!r || r.amb) return null;
    const t = r.t;
    if (t.pid && t.pid !== id) {          // it had another name: drop it now, take the new one after a second look
      if (!t.pend || t.pend.id !== id || now - t.pend.t > 2500) { this.clear(t); t.pend = { id, t: now }; return null; }
    }
    if (t.pend && t.pend.id === id && now - t.pend.t < 300) return null;
    for (const o of this.tracks) if (o !== t && o.pid === id) this.clear(o);
    if (t.pid !== id) t.how = 'flash@' + Math.round(now);
    t.okT = now; t.pid = id; t.conf = 'flash'; t.flashT = now; t.score = score; t.pend = null; t.votes = null;
    return t;
  }
  // is there a reason not to trust a flash lock on `id` from the aim box around (x,y)?
  flashOK(id, x, y, now, halfBox) {
    const r = this.pick(x, y, now); if (r && r.amb) return false;
    if (r && r.t.pid && r.t.pid !== id) return false;
    // the box touches a body that is not the one under the crosshair: the flash may be that body's phone
    for (const t of this.tracks) {
      if ((r && t === r.t) || (!r && t.pid === id) || !this.fresh(t, now)) continue;   // crosshair just off the named body itself: fine
      const [dx, dy] = this.offset(t, now), h = hitShape(t.sh, x - dx, y - dy, true);
      if (h.m * t.u > -halfBox) return false;
    }
    for (const t of this.tracks) {
      if (t.pid !== id || !this.fresh(t, now)) continue;
      const [dx, dy] = this.offset(t, now), h = hitShape(t.sh, x - dx, y - dy);
      if (h.m * t.u < -halfBox) return false;            // that player is visible somewhere else
    }
    return true;
  }
}
