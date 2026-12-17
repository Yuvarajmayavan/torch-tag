// The v5 tracking logic (js/track.js before this change), ported 1:1 without the DOM, for before/after tests.
const P = { nose: 0, lEar: 7, rEar: 8, lSh: 11, rSh: 12, lEl: 13, rEl: 14, lWr: 15, rWr: 16, lHip: 23, rHip: 24, lKn: 25, rKn: 26, lAn: 27, rAn: 28 };
const vis = (l, i) => l[i] && (l[i].visibility ?? 1) > .45;
function boxOf(l) {
  let x0 = 1, y0 = 1, x1 = 0, y1 = 0, n = 0;
  for (const p of l) { if ((p.visibility ?? 1) < .35) continue; n++; x0 = Math.min(x0, p.x); y0 = Math.min(y0, p.y); x1 = Math.max(x1, p.x); y1 = Math.max(y1, p.y); }
  if (n < 5) return null;
  const hh = (y1 - y0) * .08; return { x0: x0 - .02, y0: y0 - hh, x1: x1 + .02, y1: y1 + .01 };
}
const iou = (a, b) => { const ix = Math.max(0, Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0)), iy = Math.max(0, Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0)), i = ix * iy; return i / ((a.x1 - a.x0) * (a.y1 - a.y0) + (b.x1 - b.x0) * (b.y1 - b.y0) - i + 1e-9); };
function inPoly(x, y, poly) { let c = false; for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) { const [xi, yi] = poly[i], [xj, yj] = poly[j]; if ((yi > y) !== (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi + 1e-9) + xi) c = !c; } return c; }

export class OldTracker {
  constructor() { this.tracks = []; this.next = 1; this.vw = 1280; this.vh = 720; }
  update(dets, now, vw, vh) {
    this.vw = vw; this.vh = vh; const tracks = this.tracks;
    const people = dets.map(l => ({ l, box: boxOf(l) })).filter(p => p.box), used = new Set();
    for (const p of people) {
      let best = null, bv = .2;
      for (const t of tracks) { if (used.has(t)) continue; const v = iou(p.box, t.box); if (v > bv) { bv = v; best = t; } }
      if (!best) { best = { tid: this.next++, pid: null, conf: '', score: 0, reg: {} }; tracks.push(best); }
      used.add(best); best.l = p.l; best.box = p.box; best.seen = now; this.region(best);
    }
    for (let i = tracks.length - 1; i >= 0; i--) if (now - tracks[i].seen > 1200) tracks.splice(i, 1);
  }
  region(t) {
    const l = t.l, ids = [P.nose, P.lSh, P.rSh, P.lEl, P.rEl, P.lWr, P.rWr, P.lHip, P.rHip];
    let x0 = 1, y0 = 1, x1 = 0, y1 = 0;
    for (const i of ids) if (vis(l, i)) { x0 = Math.min(x0, l[i].x); y0 = Math.min(y0, l[i].y); x1 = Math.max(x1, l[i].x); y1 = Math.max(y1, l[i].y); }
    if (x1 <= x0) { x0 = t.box.x0; x1 = t.box.x1; y0 = t.box.y0; y1 = (t.box.y0 + t.box.y1) / 2; }
    const px = (x1 - x0) * .25 + .02, py = (y1 - y0) * .2 + .02;
    Object.assign(t.reg, { x0: Math.max(0, x0 - px), y0: Math.max(0, y0 - py), x1: Math.min(1, x1 + px), y1: Math.min(1, y1 + py) });
  }
  // v5 identify(): every track whose flash region holds the blinking phone decodes it; the last one in the list keeps it
  flash(id, xn, yn) {
    for (const t of this.tracks) {
      const r = t.reg; if (!(xn >= r.x0 && xn <= r.x1 && yn >= r.y0 && yn <= r.y1)) continue;
      for (const o of this.tracks) if (o !== t && o.pid === id) { o.pid = null; o.conf = ''; }
      t.pid = id; t.conf = 'flash';
    }
  }
  zones(t) {
    const l = t.l, vw = this.vw, vh = this.vh, a = l[P.lSh], b = l[P.rSh];
    const swPx = Math.max(12, Math.hypot((a.x - b.x) * vw, (a.y - b.y) * vh));
    const hip = vis(l, P.lHip) && vis(l, P.rHip);
    const hl = hip ? l[P.lHip] : { x: a.x, y: a.y + 1.5 * swPx / vh }, hr = hip ? l[P.rHip] : { x: b.x, y: b.y + 1.5 * swPx / vh };
    const wide = (p, q, k) => [p.x + (p.x - q.x) * k, p.y];
    const body = [wide(a, b, .18), wide(b, a, .18), wide(hr, hl, .15), wide(hl, hr, .15)];
    const ears = vis(l, P.lEar) && vis(l, P.rEar);
    const hx = ears ? (l[P.lEar].x + l[P.rEar].x) / 2 : l[P.nose].x, hy = ears ? (l[P.lEar].y + l[P.rEar].y) / 2 : l[P.nose].y;
    const head = [hx, hy - .05 * swPx / vh, swPx * .42];
    let legs = null;
    if (hip) {
      const low = (an, kn, h) => vis(l, an) ? l[an] : vis(l, kn) ? l[kn] : { x: h.x, y: h.y + 2.2 * swPx / vh };
      const lk = low(P.lAn, P.lKn, hl), rk = low(P.rAn, P.rKn, hr), w = .35 * swPx / vw;
      const top = Math.min(hl.y, hr.y), bot = Math.max(lk.y, rk.y);
      legs = [[Math.min(hl.x, hr.x) - w, top], [Math.max(hl.x, hr.x) + w, top], [Math.max(lk.x, rk.x) + w, bot], [Math.min(lk.x, rk.x) - w, bot]];
    }
    return { head, body, legs };
  }
  under(x, y, now) {   // x,y normalised video coords
    const vw = this.vw, vh = this.vh; let best = null;
    for (const t of this.tracks) {
      if (now - t.seen > 300) continue;
      const z = this.zones(t), [hx, hy, hr] = z.head; let zone = null;
      if (Math.hypot((x - hx) * vw, (y - hy) * vh) <= hr) zone = 'head';
      else if (inPoly(x, y, z.body)) zone = 'body';
      else if (z.legs && inPoly(x, y, z.legs)) zone = 'legs';
      if (zone && (!best || (t.box.y1 - t.box.y0) > (best.t.box.y1 - best.t.box.y0))) best = { t, zone };
    }
    return best;
  }
}
// v5 clothing signature + matcher
export function oldHist(d) {
  const h = new Float32Array(27);
  for (let i = 0; i < d.length; i += 4) {
    const r = d[i] / 255, g = d[i + 1] / 255, b = d[i + 2] / 255, mx = Math.max(r, g, b), mn = Math.min(r, g, b), c = mx - mn, s = mx ? c / mx : 0;
    if (s < .22 || mx < .12) { h[24 + Math.min(2, Math.floor(mx * 3))]++; continue; }
    let hu = c === 0 ? 0 : mx === r ? ((g - b) / c) % 6 : mx === g ? (b - r) / c + 2 : (r - g) / c + 4; hu = (hu * 60 + 360) % 360;
    h[Math.floor(hu / 30) * 2 + (s > .55 ? 1 : 0)]++;
  }
  let sum = 0; for (const v of h) sum += v; return Array.from(h, v => v / sum);
}
export const oldSim = (a, b) => { let s = 0; for (let i = 0; i < a.length; i++) s += Math.sqrt(a[i] * b[i]); return s; };
export const oldMerge = (old, s) => old ? old.map((v, i) => v * .7 + s[i] * .3) : s;
