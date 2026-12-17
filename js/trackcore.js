// Body tracking core: pure logic, no DOM (so it can be tested in node).
// - builds a body silhouette (head / body / legs) from MediaPipe pose landmarks
// - follows each person from frame to frame (motion prediction + keypoint matching)
// - decides who and which zone is under a screen point, and refuses when it is not sure
// - binds a flash code to the body that holds the phone, keeps it while the phone is hidden
// - clothing colour signatures (white-balance and brightness normalised), torso + legs
// All positions here are in camera-frame pixels; times are in ms (performance.now()).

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
  NEAR: .2, EDGE: .06, LIMB_EDGE: .16, LIMB_MIN: .04, FAR: .5, STALE: 130,
  GATE: .3,         // min association score
  REACQ: 110,       // a body missed for more than ~1.5 frames must look the same to keep its name
  SAME: .8, DIFF: .66, SWAP: .1,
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

/* ---------- clothing colour signature ---------- */
// 27 bins per part: 12 hues x (soft, strong colour) + 3 grey levels (dark / mid / bright, relative to the scene).
// Two parts: torso then upper legs (all zero = not seen). White balance (grey world) and exposure are removed first.
export const PART = 27, SIG_LEN = PART * 2;
const smooth = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
export function histRGBA(d, wb = [1, 1, 1], lref = 110) {
  const h = new Float32Array(PART);
  for (let i = 0; i < d.length; i += 4) {
    if (d[i + 3] === 0) continue;
    const r = d[i] * wb[0], g = d[i + 1] * wb[1], b = d[i + 2] * wb[2], mx = Math.max(r, g, b), mn = Math.min(r, g, b), c = mx - mn, s = mx > 0 ? c / mx : 0;
    const w = smooth(.14, .3, s) * smooth(.05 * lref, .22 * lref, mx);
    if (w > 0) {
      let hu = mx === r ? ((g - b) / c) % 6 : mx === g ? (b - r) / c + 2 : (r - g) / c + 4; hu = ((hu * 60) % 360 + 360) % 360;
      const f = hu / 30 - .5, b0 = Math.floor(f), k = f - b0, i0 = (b0 + 12) % 12, i1 = (b0 + 1) % 12, st = smooth(.38, .62, s);
      h[i0 * 2] += w * (1 - k) * (1 - st); h[i0 * 2 + 1] += w * (1 - k) * st; h[i1 * 2] += w * k * (1 - st); h[i1 * 2 + 1] += w * k * st;
    }
    if (w < 1) {
      const v = Math.log2(Math.max(1, .3 * r + .59 * g + .11 * b) / lref), q = 1 - w;   // brightness in stops vs scene average
      const dk = 1 - smooth(-1.3, -.5, v), br = smooth(.3, 1.1, v);
      h[24] += q * dk; h[26] += q * br; h[25] += q * Math.max(0, 1 - dk - br);
    }
  }
  let s = 0; for (const v of h) s += v; if (s < 8) return null;
  return Array.from(h, v => v / s);
}
export function makeSig(torso, legs) { if (!torso) return null; const out = new Array(SIG_LEN).fill(0); torso.forEach((v, i) => out[i] = v); if (legs) legs.forEach((v, i) => out[PART + i] = v); return out; }
const has = (s, o) => { let t = 0; for (let i = o; i < o + PART; i++) t += s[i]; return t > .5; };
const bh = (a, b, o) => { let s = 0; for (let i = o; i < o + PART; i++) s += Math.sqrt(Math.max(0, a[i]) * Math.max(0, b[i])); return s; };
// similarity 0..1 (Bhattacharyya). Legs count when both sides saw them.
export function simSig(a, b) {
  if (!a || !b || a.length !== SIG_LEN || b.length !== SIG_LEN || !has(a, 0) || !has(b, 0)) return 0;
  const t = bh(a, b, 0); if (!has(a, PART) || !has(b, PART)) return t;
  return .62 * t + .38 * bh(a, b, PART);
}
export function mergeSig(old, s, k = .3) {
  if (!s || s.length !== SIG_LEN) return old;
  if (!old || old.length !== SIG_LEN) return s.slice();
  const out = old.slice();
  for (const o of [0, PART]) {
    if (!has(s, o)) continue;
    const ho = has(old, o);
    for (let i = o; i < o + PART; i++) out[i] = ho ? old[i] * (1 - k) + s[i] * k : s[i];
  }
  return out.map(v => +v.toFixed(4));
}

/* ---------- tracker ---------- */
let NEXT = 1;
export class Tracker {
  constructor(opt = {}) { this.tracks = []; this.vw = 1280; this.vh = 720; this.opt = opt; this.t = 0; }
  // dets: MediaPipe landmark lists (normalised 0..1); tF: frame time; sigOf(i): clothing signature of detection i (or null)
  update(dets, tF, vw, vh, sigOf = () => null) {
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
        const s = p.t.app ? simSig(sig(p.d.i), p.t.app) : 0;
        if (p.t.app && sig(p.d.i) && s < CFG.DIFF) continue;             // someone else: do not join
        if (s < CFG.SAME) keepId = false;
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
      for (const t of live) if (iou(pb, t.pb) > .2) this.contest(t, o, tF);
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
      if (t.app && simSig(s, t.app) < CFG.DIFF) { this.clear(t); t.app = s; t.appT = tF; continue; }   // not the same person any more
      t.app = mergeSig(t.app, s, .25); t.appT = tF;
    }
    for (let i = T.length - 1; i >= 0; i--) if (tF - T[i].tObs > CFG.KEEP) T.splice(i, 1);
    return T;
  }
  oks(A, B, u) {
    let s = 0, n = 0; const k2 = 2 * (.45 * u) ** 2;
    for (let i = 0; i < A.length; i++) { if (A[i].c < CFG.VIS || B[i].c < CFG.VIS) continue; const d2 = (A[i].x - B[i].x) ** 2 + (A[i].y - B[i].y) ** 2; s += Math.exp(-d2 / k2); n++; }
    return n >= 3 ? s / n : 0;
  }
  newTrack(d, tF) {
    const t = { tid: NEXT++, pid: null, conf: '', score: 0, born: tF, tObs: tF, vx: 0, vy: 0, u: d.u, S: null, R: null, f: d.P.map(() => [new Euro(), new Euro()]), mix: new Map(), app: null, appT: -1e9, flashT: 0, pend: null, votes: null, n: 0 };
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
    t.sh = sh; t.pb = sh.box; t.tObs = t.seen = tF;
    t.box = { x0: sh.box.x0 / this.vw, y0: sh.box.y0 / this.vh, x1: sh.box.x1 / this.vw, y1: sh.box.y1 / this.vh };   // 0..1, for drawing
  }
  contest(a, b, tF) {
    if (a === b) return;
    for (const [x, y] of [[a, b], [b, a]]) { const e = x.mix.get(y.tid); if (e) e.l = tF; else x.mix.set(y.tid, { f: tF, l: tF }); }
  }
  // the flash re-confirmed this name after the overlap began
  pinned(t, e) { return t.conf === 'flash' && t.flashT >= e.f; }
  // does this body still look like itself, and not like the other one?
  looksOwn(t, s, other) {
    if (!t.app || !s) return false;
    const own = simSig(s, t.app);
    return own >= CFG.SAME && own - (other && other.app ? simSig(s, other.app) : 0) >= CFG.SWAP;
  }
  clear(t) { t.pid = null; t.conf = ''; t.score = 0; t.votes = null; t.pend = null; }
  swapId(a, b) { a.how = b.how = 'swap@' + Math.round(this.t); for (const k of ['pid', 'conf', 'score', 'flashT', 'votes']) { const v = a[k]; a[k] = b[k]; b[k] = v; } }
  resolve(a, b, sig, e) {
    if (!a.pid && !b.pid) return;
    const sa = sig(a.det), sb = sig(b.det), pa = this.pinned(a, e), pb = this.pinned(b, e);
    if (pa || pb) { for (const [t, s, o, p] of [[a, sa, b, pa], [b, sb, a, pb]]) if (!p && t.pid && !this.looksOwn(t, s, o)) this.clear(t); return; }
    if (!sa || !sb) { this.clear(a); this.clear(b); return; }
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
    if (!this.looksOwn(t, sig(t.det), gone)) this.clear(t);
  }
  // can be shot: seen in the newest processed frame (a body the model just lost may have walked off or been swapped)
  fresh(t, now) { return now - t.tObs <= CFG.FRESH && t.tObs >= this.t - (CFG.MISSED_OK || 0); }
  // the silhouette moved to time "now" (camera-to-trigger delay compensation)
  offset(t, now) { const dt = Math.max(0, Math.min(CFG.PRED_MAX, now - t.tObs)); return [t.vx * dt, t.vy * dt]; }
  // who is at camera pixel x,y at time now. Returns {t, zone, m}, {amb: true} or null.
  pick(x, y, now, flash = false) {
    const C = [];
    for (const t of this.tracks) {
      // bodies lost a moment ago may still be standing in front: they can block a shot but not take one
      if (!t.sh || now - t.tObs > CFG.BLOCK) continue;
      const [dx, dy] = this.offset(t, now), h = hitShape(t.sh, x - dx, y - dy, flash), ok = this.fresh(t, now);
      C.push({ t, u: t.u, m: h.m, zone: h.zone, limb: h.limb, ok });
    }
    const inside = C.filter(c => c.m >= 0 && c.ok); if (!inside.length) return null;
    const front = Math.max(...inside.map(c => c.u));
    const best = inside.filter(c => c.u * CFG.DEPTH >= front).sort((a, b) => b.m - a.m)[0];
    const stale = now - best.t.tObs > CFG.STALE;
    if (best.m < ((best.zone === 'legs' || best.limb) ? CFG.LIMB_MIN : 0)) return { amb: true };   // arms and legs move fast: stay off their edges
    for (const c of C) {
      if (c === best || c.m < -CFG.FAR) continue;
      if (best.m < (best.zone === 'legs' || best.limb ? CFG.LIMB_EDGE : CFG.EDGE)) return { amb: true }; // edge of a body with someone else close by
      if (c.m < -CFG.NEAR) continue;
      if (stale) return { amb: true };                                                         // not seen in the last frame: maybe hidden by this one
      if (c.u > best.u * CFG.DEPTH) { if (c.m >= -CFG.FRONT_NEAR) return { amb: true }; }   // a closer body right there
      else if (c.u * CFG.DEPTH >= best.u) return { amb: true };                               // side by side: who is in front is unknown
    }
    // overlapping bodies: the name must have been re-checked by clothing just now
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
  // clothing look-up for a body with no flash name. others: [{id, sig}] from the room.
  look(t, s, others, now) {
    if (t.conf === 'flash' || !s) return;
    let best = null, bv = 0, sec = 0;
    for (const o of others) { if (!o.sig) continue; const v = simSig(s, o.sig); if (v > bv) { sec = bv; bv = v; best = o.id; } else if (v > sec) sec = v; }
    const taken = this.tracks.some(x => x !== t && x.pid === best && now - x.tObs < CFG.KEEP);
    if (best && bv >= .89 && bv - sec >= .08 && !taken && !t.mix.size) {
      t.votes = t.votes && t.votes.id === best ? { id: best, n: t.votes.n + 1 } : { id: best, n: 1 };
      if (t.votes.n >= 3) { if (t.pid !== best) t.how = 'look@' + Math.round(now); t.pid = best; t.conf = 'look'; t.score = bv; }
    } else {
      t.votes = null;
      if (t.conf === 'look' && (bv < .8 || best !== t.pid || taken)) this.clear(t);
    }
  }
  // is there a reason not to trust a flash lock on `id` from the aim box around (x,y)?
  flashOK(id, x, y, now, halfBox) {
    const r = this.pick(x, y, now); if (r && r.amb) return false;
    if (r && r.t.pid && r.t.pid !== id) return false;
    for (const t of this.tracks) {
      if (t.pid !== id || !this.fresh(t, now)) continue;
      const [dx, dy] = this.offset(t, now), h = hitShape(t.sh, x - dx, y - dy);
      if (h.m * t.u < -halfBox) return false;            // that player is visible somewhere else
    }
    return true;
  }
}
