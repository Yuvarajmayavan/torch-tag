// Appearance signature: what a player looks like, so a body can be named the moment it appears.
// Pure logic, no DOM (tested in node). The browser glue (js/track.js) crops the camera image into small tiles.
//
// A look is measured on 7 body parts (hair, chest, belly, sleeves, thighs, shins, shoes). For each part:
//   - a 27-bin colour histogram (12 hues x soft/strong colour + 3 grey levels), after white balance and exposure are removed
//   - mean chroma (u, v) and mean lightness (in stops vs the scene), finer than the histogram (black vs navy)
//   - texture: edge strength (plain vs striped / printed)
// plus the leg/torso length ratio from the pose landmarks, and which way the body faces (front / back / side).
//
// A player's model ("look") is a few prototypes (front and back, scanned in the lobby, and some learned during play).
// Classification: per-part distances -> log-likelihood per player (nearest prototype) and an "unknown" class with a
// fixed distance, so a stranger or a look-alike is refused (open set). Posterior = softmax over players + unknown.

export const PARTS = ['head', 'chest', 'belly', 'arms', 'thighs', 'shins', 'shoes'];
export const NP = PARTS.length, HB = 27, PW = HB + 4, FLEN = NP * PW + 4;
export const F_LEG = NP * PW, F_VIEW = F_LEG + 1, F_REL = F_LEG + 2, F_LUM = F_LEG + 3;   // F_LUM: scene brightness, stops vs 110
// how much each part counts (torso is large and stable, shoes are small and often dark)
export const PWT = [.3, 1, .9, .55, .8, .6, .35];
// tiles cropped from the camera image (two per limb) and the part each one feeds
export const NT = 11, TILE_PART = [0, 1, 2, 3, 3, 4, 4, 5, 5, 6, 6];
export const TW = 12, TWD = TW;      // tile size in pixels (the crop is resampled to TW x TW)
const VIS = .5;

const smooth = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const ok = (P, i) => P[i] && P[i].c >= VIS;
const md = (a, b) => ({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 });

/* ---------- where each tile is: oriented rectangles {ax,ay,bx,by,hw} (segment + half width) in camera px ---------- */
function seg(R, k, a, b, f0, f1, hw) {
  const r = R[k]; r.ax = a.x + (b.x - a.x) * f0; r.ay = a.y + (b.y - a.y) * f0; r.bx = a.x + (b.x - a.x) * f1; r.by = a.y + (b.y - a.y) * f1; r.hw = hw; r.on = true;
  const pad = hw; r.x0 = Math.min(r.ax, r.bx) - pad; r.x1 = Math.max(r.ax, r.bx) + pad; r.y0 = Math.min(r.ay, r.by) - pad; r.y1 = Math.max(r.ay, r.by) + pad;
}
export const newRects = () => Array.from({ length: NT }, () => ({ on: false, ax: 0, ay: 0, bx: 0, by: 0, hw: 0, x0: 0, y0: 0, x1: 0, y1: 0 }));
// P: landmarks in camera px {x, y, c}; u: body unit (about one shoulder width). Fills R (from newRects()).
export function tileRects(P, u, R) {
  for (const r of R) r.on = false;
  if (!(u > 0)) return R;
  const sh = ok(P, 11) && ok(P, 12), hp = ok(P, 23) && ok(P, 24);
  // hair / head top: above the eyes or ears
  const ec = ok(P, 7) && ok(P, 8) ? md(P[7], P[8]) : ok(P, 2) && ok(P, 5) ? md(P[2], P[5]) : null;
  if (ec) seg(R, 0, { x: ec.x, y: ec.y - .44 * u }, { x: ec.x, y: ec.y - .14 * u }, 0, 1, .17 * u);
  if (sh) {
    const S = md(P[11], P[12]), Hm = hp ? md(P[23], P[24]) : { x: S.x, y: S.y + 1.35 * u }, sw = Math.hypot(P[11].x - P[12].x, P[11].y - P[12].y);
    seg(R, 1, S, Hm, .12, .48, Math.max(.2 * u, .3 * sw));
    if (hp) seg(R, 2, S, Hm, .55, .9, Math.max(.18 * u, .42 * Math.hypot(P[23].x - P[24].x, P[23].y - P[24].y)));
  }
  [[11, 13], [12, 14]].forEach(([s, e], j) => { if (ok(P, s) && ok(P, e)) seg(R, 3 + j, P[s], P[e], .25, .85, .07 * u); });
  [[23, 25], [24, 26]].forEach(([h, k], j) => { if (ok(P, h) && ok(P, k)) seg(R, 5 + j, P[h], P[k], .2, .85, .1 * u); });
  [[25, 27], [26, 28]].forEach(([k, a], j) => { if (ok(P, k) && ok(P, a)) seg(R, 7 + j, P[k], P[a], .2, .8, .07 * u); });
  [[27, 31], [28, 32]].forEach(([a, f], j) => {
    if (!ok(P, a)) return;
    const b = ok(P, f) ? P[f] : { x: P[a].x, y: P[a].y + .25 * u };
    seg(R, 9 + j, P[a], b, .15, 1.05, .07 * u);
  });
  return R;
}
// which way the body faces: 1 front (left shoulder on the image right: rear camera is not mirrored), -1 back, 0 side / unknown
export function viewOf(P, u) {
  if (!ok(P, 11) || !ok(P, 12) || !(u > 0)) return 0;
  const dx = P[11].x - P[12].x;
  if (Math.abs(dx) < .45 * u) return 0;
  return dx > 0 ? 1 : -1;
}
// leg length / torso length (both mostly vertical: does not depend much on which way the body faces)
export function legRatio(P) {
  if (![11, 12, 23, 24, 25, 26, 27, 28].every(i => ok(P, i))) return 0;
  const S = md(P[11], P[12]), H = md(P[23], P[24]), tl = Math.hypot(S.x - H.x, S.y - H.y); if (tl < 8) return 0;
  const leg = (Math.hypot(P[23].x - P[25].x, P[23].y - P[25].y) + Math.hypot(P[25].x - P[27].x, P[25].y - P[27].y) + Math.hypot(P[24].x - P[26].x, P[24].y - P[26].y) + Math.hypot(P[26].x - P[28].x, P[26].y - P[28].y)) / 2;
  return leg / tl;
}

/* ---------- features from the tiles ---------- */
// data: RGBA of NT tiles of TW x TW laid side by side (width NT*TW). R: tile rects. wb: white balance gains, lref: scene
// brightness (average grey level). rel: 0..1 how much colour can be trusted in this light. Returns a Float32Array(FLEN) or null.
const acc = new Float64Array(NP * 6), msk = new Float32Array(32 * 32), lum = new Float32Array(32 * 32);
// forearms and hands (with the phone) are often in front of the chest and legs: those pixels are left out of the other parts
const EX = Array.from({ length: 4 }, () => ({ on: false, ax: 0, ay: 0, bx: 0, by: 0, r: 0 }));
function excl(P, u) {
  let n = 0;
  for (const [e, w, f] of [[13, 15, 19], [14, 16, 20]]) {
    if (!P || !ok(P, w)) continue;
    const a = ok(P, e) ? P[e] : P[w], b = ok(P, f) ? P[f] : P[w], x = EX[n++];
    x.on = true; x.ax = a.x; x.ay = a.y; x.bx = b.x + (b.x - a.x) * .15; x.by = b.y + (b.y - a.y) * .15; x.r = .14 * u;
  }
  for (let i = n; i < EX.length; i++) EX[i].on = false;
}
function inEx(x, y) {
  for (const s of EX) {
    if (!s.on) return false;
    const dx = s.bx - s.ax, dy = s.by - s.ay, l2 = dx * dx + dy * dy, q = l2 ? Math.max(0, Math.min(1, ((x - s.ax) * dx + (y - s.ay) * dy) / l2)) : 0;
    if (Math.hypot(x - s.ax - q * dx, y - s.ay - q * dy) < s.r) return true;
  }
  return false;
}
export function features(data, R, wb, lref, P, u, rel = 1, out = null, TW = TWD) {
  const F = out || new Float32Array(FLEN); F.fill(0); acc.fill(0);
  const W = NT * TW;
  excl(P, u);
  for (let t = 0; t < NT; t++) {
    const r = R[t]; if (!r.on) continue;
    const k = TILE_PART[t], o = k * PW, a6 = k * 6, ex = k !== 3 && k !== 0;
    const dx = r.bx - r.ax, dy = r.by - r.ay, L2 = dx * dx + dy * dy || 1, sx = (r.x1 - r.x0) / TW, sy = (r.y1 - r.y0) / TW;
    for (let j = 0; j < TW; j++) for (let i = 0; i < TW; i++) {
      const x = r.x0 + (i + .5) * sx, y = r.y0 + (j + .5) * sy, q = ((x - r.ax) * dx + (y - r.ay) * dy) / L2;
      const px = x - r.ax - q * dx, py = y - r.ay - q * dy, d = Math.sqrt(px * px + py * py);
      const m = q < -.05 || q > 1.05 || (ex && inEx(x, y)) ? 0 : 1 - smooth(.75 * r.hw, 1.05 * r.hw, d);
      msk[j * TW + i] = m;
      const p = (j * W + t * TW + i) * 4;
      const R0 = data[p] * wb[0], G0 = data[p + 1] * wb[1], B0 = data[p + 2] * wb[2];
      lum[j * TW + i] = .3 * R0 + .59 * G0 + .11 * B0;
      if (m <= 0) continue;
      // histogram (same bins as v6: colour by hue / strength, grey by brightness vs the scene)
      const mx = Math.max(R0, G0, B0), mn = Math.min(R0, G0, B0), c = mx - mn, s = mx > 0 ? c / mx : 0;
      const w = smooth(.14, .3, s) * smooth(.05 * lref, .22 * lref, mx);
      if (w > 0) {
        let hu = mx === R0 ? ((G0 - B0) / c) % 6 : mx === G0 ? (B0 - R0) / c + 2 : (R0 - G0) / c + 4; hu = ((hu * 60) % 360 + 360) % 360;
        const f = hu / 30 - .5, b0 = Math.floor(f), kk = f - b0, i0 = (b0 + 12) % 12, i1 = (b0 + 1) % 12, st = smooth(.38, .62, s);
        F[o + i0 * 2] += m * w * (1 - kk) * (1 - st); F[o + i0 * 2 + 1] += m * w * (1 - kk) * st; F[o + i1 * 2] += m * w * kk * (1 - st); F[o + i1 * 2 + 1] += m * w * kk * st;
      }
      if (w < 1) {
        const v = Math.log2(Math.max(1, lum[j * TW + i]) / lref), qq = m * (1 - w), dk = 1 - smooth(-1.3, -.5, v), br = smooth(.3, 1.1, v);
        F[o + 24] += qq * dk; F[o + 26] += qq * br; F[o + 25] += qq * Math.max(0, 1 - dk - br);
      }
      const sum = R0 + G0 + B0 + 1;
      acc[a6] += m; acc[a6 + 1] += m * (R0 - G0) / sum; acc[a6 + 2] += m * (R0 + G0 - 2 * B0) / sum; acc[a6 + 3] += m * Math.log2(Math.max(2, lum[j * TW + i]) / lref);
    }
    // texture: brightness change between neighbouring pixels inside the part, relative to its brightness
    for (let j = 0; j < TW; j++) for (let i = 0; i < TW; i++) {
      const a = j * TW + i; if (msk[a] < .5) continue;
      if (i + 1 < TW && msk[a + 1] >= .5) { acc[a6 + 4] += Math.abs(lum[a] - lum[a + 1]) / (lum[a] + lum[a + 1] + 20); acc[a6 + 5]++; }
      if (j + 1 < TW && msk[a + TW] >= .5) { acc[a6 + 4] += Math.abs(lum[a] - lum[a + TW]) / (lum[a] + lum[a + TW] + 20); acc[a6 + 5]++; }
    }
  }
  let nParts = 0;
  for (let k = 0; k < NP; k++) {
    const o = k * PW, a6 = k * 6; let s = 0;
    for (let i = 0; i < HB; i++) s += F[o + i];
    if (s < 6 || acc[a6] < 6) { for (let i = 0; i < PW; i++) F[o + i] = 0; continue; }
    for (let i = 0; i < HB; i++) F[o + i] /= s;
    F[o + 27] = acc[a6 + 1] / acc[a6]; F[o + 28] = acc[a6 + 2] / acc[a6]; F[o + 29] = acc[a6 + 3] / acc[a6]; F[o + 30] = acc[a6 + 5] ? acc[a6 + 4] / acc[a6 + 5] : 0;
    nParts++;
  }
  if (!partSeen(F, 1) && !partSeen(F, 2)) return null;     // no torso: not enough to go on
  F[F_LEG] = P ? legRatio(P) : 0; F[F_VIEW] = P ? viewOf(P, u) : 0; F[F_REL] = rel; F[F_LUM] = Math.log2(Math.max(4, lref) / 110);
  return F;
}
export function partSeen(F, k) { const o = k * PW; let s = 0; for (let i = 0; i < HB; i++) s += F[o + i]; return s > .5; }
// drop parts that another body covers (mask: bit k set = part k hidden)
export function dropParts(F, mask) { if (!F || !mask) return F; for (let k = 0; k < NP; k++) if (mask & (1 << k)) F.fill(0, k * PW, k * PW + PW); return F; }

/* ---------- distance and classification ---------- */
// noise scales (same person, different frames / phones / light), from the synthetic bench (tests/appear.mjs)
const SC = { h: .085, u: .04, v: .06, l: .3, e: .1 }, CAP = 60;
// squared, normalised distance of one part (about 5 for the same person), or -1 when either side did not see it
export function partD2(a, b, k) {
  const o = k * PW; let sa = 0, sb = 0, bc = 0;
  for (let i = 0; i < HB; i++) { const x = a[o + i], y = b[o + i]; sa += x; sb += y; bc += Math.sqrt(x * y); }
  if (sa < .5 || sb < .5) return -1;
  const dh = Math.max(0, 1 - bc) / SC.h, du = (a[o + 27] - b[o + 27]) / SC.u, dv = (a[o + 28] - b[o + 28]) / SC.v, dl = (a[o + 29] - b[o + 29]) / SC.l, de = (a[o + 30] - b[o + 30]) / SC.e;
  return Math.min(CAP, dh * dh + du * du + dv * dv + dl * dl + de * de);
}
// summed weighted distance between an observation and one prototype: {d: sum w*d2, w: sum of weights}
const TAU = 2.2, D0 = 14, LEG_S = .15;
export function dist(a, b) {
  let d = 0, w = 0;
  for (let k = 0; k < NP; k++) { const v = partD2(a, b, k); if (v < 0) continue; d += PWT[k] * v; w += PWT[k]; }
  if (a[F_LEG] > 0 && b[F_LEG] > 0) { const z = (a[F_LEG] - b[F_LEG]) / LEG_S; d += .2 * Math.min(CAP, z * z * 3); w += .2; }   // weak: pose noise is close to the spread between people
  return { d, w };
}
// similarity 0..1 for the tracker's own look (same body over time): 1 = same, ~0.5 at the "unknown" distance
export function sim(a, b) {
  if (!a || !b) return 0;
  const r = dist(a, b); if (r.w < .9) return 0;
  return Math.exp(-.5 * (r.d / r.w) / D0 * Math.LN2 * 2);
}

// A player's look: { p: [prototype Float32Array], s: noise scale (1 = typical) }
// Gallery: [{ id, look }]. Returns { id, post, ll: Map id -> log-lik, second } for observation F.
// rel scales how much the light lets colours count (dark scenes: everything moves toward "unknown").
export function classify(F, gallery, opt = {}) {
  const rel = Math.max(0, Math.min(1, opt.rel ?? F[F_REL] ?? 1));
  const res = { id: null, post: 0, second: null, p2: 0, w: 0, ll: opt.ll || new Map(), pu: 1 };
  res.ll.clear();
  if (!F || !gallery.length || rel <= .05) return res;
  const view = F[F_VIEW];
  let wSeen = 0;
  for (const g of gallery) {
    const L = g.look; if (!L || !L.p || !L.p.length) continue;
    let best = Infinity, bw = 0, sameView = false;
    for (const p of L.p) { const pv = p[F_VIEW]; if (view && pv && pv !== view) continue; sameView = true; }
    for (const p of L.p) {
      const pv = p[F_VIEW]; if (sameView && view && pv && pv !== view) continue;
      const r = dist(F, p); if (r.w < .9) continue;
      // average distance per unit weight, judged on the parts both saw; colours drift when the light is very different
      const dl = F[F_LUM] - p[F_LUM], v = r.d / r.w / (1 + .6 * dl * dl); if (v < best) { best = v; bw = r.w; }
    }
    if (!(best < Infinity)) continue;
    const s = Math.max(.8, Math.min(1.6, L.s || 1));
    res.ll.set(g.id, { m: best / (s * s), w: bw }); wSeen = Math.max(wSeen, bw);
  }
  if (!res.ll.size) return res;
  // log-likelihoods on the same evidence weight: ll = -0.5 * w * m / TAU (unknown: m = D0)
  const W = wSeen * rel;
  let lu = -.5 * W * D0 / TAU, mx = lu;
  const lls = [];
  for (const [id, v] of res.ll) { const l = -.5 * W * v.m / TAU; lls.push([id, l]); if (l > mx) mx = l; }
  let z = Math.exp(lu - mx); for (const [, l] of lls) z += Math.exp(l - mx);
  lls.sort((a, b) => b[1] - a[1]);
  res.id = lls[0][0]; res.post = Math.exp(lls[0][1] - mx) / z; res.pu = Math.exp(lu - mx) / z; res.w = W;
  if (lls[1]) { res.second = lls[1][0]; res.p2 = Math.exp(lls[1][1] - mx) / z; }
  for (const [id, l] of lls) res.ll.set(id, l);
  res.ll.set('', lu);
  return res;
}

// closest distance (per weight) between two players' looks, same view only. Same clothes measure < .5 on the
// bench, different clothes > 2: below TWIN the looks cannot tell the two apart and only the flash may name them.
export const TWIN = 3;
export function lookGap(a, b) {
  let m = Infinity;
  for (const p of a.p) for (const q of b.p) {
    if (p[F_VIEW] && q[F_VIEW] && p[F_VIEW] !== q[F_VIEW]) continue;
    const r = dist(p, q); if (r.w >= .9) m = Math.min(m, r.d / r.w);
  }
  return m;
}

/* ---------- building a look from scan samples ---------- */
// average of several observations (parts averaged where seen; histogram renormalised)
export function average(list) {
  const out = new Float32Array(FLEN), n = new Float32Array(NP); let leg = 0, nl = 0, view = 0, rel = 0, lum = 0;
  for (const F of list) {
    for (let k = 0; k < NP; k++) { if (!partSeen(F, k)) continue; n[k]++; for (let i = 0; i < PW; i++) out[k * PW + i] += F[k * PW + i]; }
    if (F[F_LEG] > 0) { leg += F[F_LEG]; nl++; } view += F[F_VIEW]; rel += F[F_REL]; lum += F[F_LUM];
  }
  for (let k = 0; k < NP; k++) {
    if (n[k] < Math.max(1, list.length * .4)) { out.fill(0, k * PW, k * PW + PW); continue; }
    for (let i = 0; i < PW; i++) out[k * PW + i] /= n[k];
  }
  out[F_LEG] = nl ? leg / nl : 0; out[F_VIEW] = Math.sign(Math.round(view / Math.max(1, list.length))); out[F_REL] = list.length ? rel / list.length : 0; out[F_LUM] = list.length ? lum / list.length : 0;
  return out;
}
// samples: [Float32Array] from the lobby scan (front and back). Groups by view, makes up to 2 prototypes per view
// (consecutive groups averaged) and measures how much this player's look varies (noise scale s).
export function buildLook(samples, maxPer = 2) {
  const by = { 1: [], '-1': [], 0: [] };
  for (const F of samples) if (F) by[F[F_VIEW]].push(F);
  const protos = [];
  for (const v of [1, -1, 0]) {
    const L = by[v]; if (L.length < 3 || (v === 0 && protos.length >= 2)) continue;
    const g = Math.min(maxPer, Math.max(1, Math.floor(L.length / 3)));
    for (let i = 0; i < g; i++) protos.push(average(L.slice(Math.floor(i * L.length / g), Math.floor((i + 1) * L.length / g))));
  }
  if (!protos.length) return null;
  // spread: average distance of each sample to the nearest prototype of its view
  let s = 0, n = 0;
  for (const F of samples) { let b = Infinity; for (const p of protos) { if (F[F_VIEW] && p[F_VIEW] && F[F_VIEW] !== p[F_VIEW]) continue; const r = dist(F, p); if (r.w >= .9) b = Math.min(b, r.d / r.w); } if (b < Infinity) { s += b; n++; } }
  const typ = 4.2;                       // typical same-person distance per weight on the bench
  return { p: protos, s: n ? Math.max(.85, Math.min(1.5, Math.sqrt(Math.max(typ, s / n) / typ))) : 1 };
}
// add a prototype learned during play (replaces the oldest live one; keeps scanned ones)
export function addLive(look, F, maxLive = 2) {
  if (!F) return look;
  const L = look ? { p: look.p.slice(), s: look.s || 1, live: (look.live || 0) } : { p: [], s: 1, live: 0 };
  const nScan = L.p.length - L.live;
  if (L.live >= maxLive) { L.p.splice(nScan, 1); L.live--; }
  L.p.push(F); L.live++;
  return L;
}

/* ---------- network format (compact, checked on receive) ---------- */
// prototype -> ints: per part 27 hist bytes (0..255) + u, v (x1000), l (x100), e (x1000); then leg (x1000), view, rel (x100)
export const ENC_LEN = NP * PW + 4, MAXP = 6;
export function encode(look) {
  if (!look || !look.p) return null;
  return { v: 1, s: Math.round((look.s || 1) * 100), n: look.live || 0, p: look.p.slice(-MAXP).map(F => {
    const a = new Array(ENC_LEN);
    for (let k = 0; k < NP; k++) {
      const o = k * PW;
      for (let i = 0; i < HB; i++) a[o + i] = Math.round(F[o + i] * 255);
      a[o + 27] = Math.round(F[o + 27] * 1000); a[o + 28] = Math.round(F[o + 28] * 1000); a[o + 29] = Math.round(F[o + 29] * 100); a[o + 30] = Math.round(F[o + 30] * 1000);
    }
    a[F_LEG] = Math.round(F[F_LEG] * 1000); a[F_VIEW] = F[F_VIEW]; a[F_REL] = Math.round(F[F_REL] * 100); a[F_LUM] = Math.round(F[F_LUM] * 100);
    return a;
  }) };
}
const I = (v, lo, hi) => Number.isInteger(v) && v >= lo && v <= hi;
// returns a look or null if the message is malformed (sizes, ranges)
export function decode(m) {
  if (!m || m.v !== 1 || !Array.isArray(m.p) || !m.p.length || m.p.length > MAXP || !I(m.s, 50, 300) || !I(m.n ?? 0, 0, MAXP)) return null;
  const p = [];
  for (const a of m.p) {
    if (!Array.isArray(a) || a.length !== ENC_LEN) return null;
    const F = new Float32Array(FLEN);
    for (let k = 0; k < NP; k++) {
      const o = k * PW; let s = 0;
      for (let i = 0; i < HB; i++) { if (!I(a[o + i], 0, 255)) return null; s += a[o + i]; }
      if (!I(a[o + 27], -1000, 1000) || !I(a[o + 28], -2000, 1000) || !I(a[o + 29], -1000, 1000) || !I(a[o + 30], 0, 1000)) return null;
      if (s < 64) continue;                                  // part not seen
      for (let i = 0; i < HB; i++) F[o + i] = a[o + i] / s;
      F[o + 27] = a[o + 27] / 1000; F[o + 28] = a[o + 28] / 1000; F[o + 29] = a[o + 29] / 100; F[o + 30] = a[o + 30] / 1000;
    }
    if (!I(a[F_LEG], 0, 5000) || !I(a[F_VIEW], -1, 1) || !I(a[F_REL], 0, 100) || !I(a[F_LUM], -800, 800)) return null;
    F[F_LEG] = a[F_LEG] / 1000; F[F_VIEW] = a[F_VIEW]; F[F_REL] = a[F_REL] / 100; F[F_LUM] = a[F_LUM] / 100;
    if (!partSeen(F, 1) && !partSeen(F, 2)) return null;
    p.push(F);
  }
  return { p, s: m.s / 100, live: Math.min(m.n || 0, p.length) };
}
