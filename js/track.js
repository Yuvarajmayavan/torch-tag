// Person tracking for multiplayer.
// 1) MediaPipe Pose finds every body in the camera (head / torso / legs), on the phone, offline.
// 2) Each body is identified by the flash code blinking near their hands/chest.
// 3) Once identified, the body stays identified frame to frame, even if the phone is hidden.
// 4) Clothing colours are learned and shared, so a player can be recognised without their flash.
import { detect } from './detect.js';
import { video, setRegions } from './cam.js';

const VER = '0.10.14', CDN = `https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@${VER}`;
let lm = null, loading = null, timer = 0, lastTs = 0, nextTid = 1, ctx = null;
export const tracks = [];
export const status = { ready: false, error: '' };

export function initPose() {
  return loading || (loading = (async () => {
    const { FilesetResolver, PoseLandmarker } = await import(`${CDN}/vision_bundle.mjs`);
    const fs = await FilesetResolver.forVisionTasks(`${CDN}/wasm`);
    const opts = d => ({ baseOptions: { modelAssetPath: 'assets/models/pose_landmarker_lite.task', delegate: d }, runningMode: 'VIDEO', numPoses: 4, minPoseDetectionConfidence: .45, minPosePresenceConfidence: .45, minTrackingConfidence: .45 });
    try { lm = await PoseLandmarker.createFromOptions(fs, opts('GPU')); } catch (e) { lm = await PoseLandmarker.createFromOptions(fs, opts('CPU')); }
    status.ready = true; return lm;
  })().catch(e => { status.error = String(e.message || e); loading = null; throw e; }));
}

// c: { now(), chip, others() -> [{id, slot, sig}], sendSig(id, sig), fps }
export function start(c) {
  ctx = c; stop(); tracks.length = 0;
  setRegions(() => tracks.filter(t => t.seen > performance.now() - 400).map(t => t.reg));
  const loop = () => { timer = setTimeout(loop, 1000 / (ctx.fps || 12)); try { step(); } catch (e) { console.warn(e); } };
  initPose().then(() => loop()).catch(() => { });
}
export function stop() { clearTimeout(timer); timer = 0; setRegions(null); }

const P = { nose: 0, lEar: 7, rEar: 8, lSh: 11, rSh: 12, lEl: 13, rEl: 14, lWr: 15, rWr: 16, lHip: 23, rHip: 24, lKn: 25, rKn: 26, lAn: 27, rAn: 28 };
const vis = (l, i) => l[i] && (l[i].visibility ?? 1) > .45;
function boxOf(l) {
  let x0 = 1, y0 = 1, x1 = 0, y1 = 0, n = 0;
  for (const p of l) { if ((p.visibility ?? 1) < .35) continue; n++; x0 = Math.min(x0, p.x); y0 = Math.min(y0, p.y); x1 = Math.max(x1, p.x); y1 = Math.max(y1, p.y); }
  if (n < 5) return null;
  const hh = (y1 - y0) * .08; return { x0: x0 - .02, y0: y0 - hh, x1: x1 + .02, y1: y1 + .01 };
}
const iou = (a, b) => { const ix = Math.max(0, Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0)), iy = Math.max(0, Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0)), i = ix * iy; return i / ((a.x1 - a.x0) * (a.y1 - a.y0) + (b.x1 - b.x0) * (b.y1 - b.y0) - i + 1e-9); };

function step() {
  if (!lm || video.readyState < 2 || !video.videoWidth) return;
  const ts = Math.max(lastTs + 1, performance.now()); lastTs = ts;
  const res = lm.detectForVideo(video, ts), now = performance.now();
  const people = (res.landmarks || []).map(l => ({ l, box: boxOf(l) })).filter(p => p.box);
  // match to existing tracks by overlap
  const used = new Set();
  for (const p of people) {
    let best = null, bv = .2;
    for (const t of tracks) { if (used.has(t)) continue; const v = iou(p.box, t.box); if (v > bv) { bv = v; best = t; } }
    if (!best) { best = { tid: nextTid++, pid: null, conf: '', score: 0, reg: { ht: [], cv: null }, sig: null, sigT: 0, born: now }; tracks.push(best); }
    used.add(best); best.l = p.l; best.box = p.box; best.seen = now; updateRegion(best);
  }
  for (let i = tracks.length - 1; i >= 0; i--) if (now - tracks[i].seen > 1200) tracks.splice(i, 1);
  identify(now);
}
// flash region: hands, arms, chest and face (where a held phone is)
function updateRegion(t) {
  const l = t.l, ids = [P.nose, P.lSh, P.rSh, P.lEl, P.rEl, P.lWr, P.rWr, P.lHip, P.rHip];
  let x0 = 1, y0 = 1, x1 = 0, y1 = 0;
  for (const i of ids) if (vis(l, i)) { x0 = Math.min(x0, l[i].x); y0 = Math.min(y0, l[i].y); x1 = Math.max(x1, l[i].x); y1 = Math.max(y1, l[i].y); }
  if (x1 <= x0) { x0 = t.box.x0; x1 = t.box.x1; y0 = t.box.y0; y1 = (t.box.y0 + t.box.y1) / 2; }
  const px = (x1 - x0) * .25 + .02, py = (y1 - y0) * .2 + .02;
  Object.assign(t.reg, { x0: Math.max(0, x0 - px), y0: Math.max(0, y0 - py), x1: Math.min(1, x1 + px), y1: Math.min(1, y1 + py) });
}

// who is who
function identify(now) {
  const others = ctx.others(), t0 = ctx.now();
  for (const t of tracks) {
    const r = t.reg;
    if (r.cv && r.ht.length > 14) {
      // check the 3 cells that changed the most (the phone flash), keep the best code match
      const win = ctx.chip * 12, from = r.ht.findIndex(x => x >= t0 - win), i0 = Math.max(0, from);
      const sd = r.cv.map((a, i) => { let m = 0, n = a.length - i0; for (let k = i0; k < a.length; k++) m += a[k]; m /= n || 1; let v = 0; for (let k = i0; k < a.length; k++) v += (a[k] - m) ** 2; return [Math.sqrt(v / (n || 1)), i]; }).sort((x, y) => y[0] - x[0]).slice(0, 3);
      let d = { id: null, score: 0 };
      for (const [, ci] of sd) { const q = detect(r.ht, r.cv[ci], t0, ctx.chip, others, { minSd: 3 }); if (q.id && q.score > d.score) d = q; }
      if (d.id && d.score >= .62) {
        for (const o of tracks) if (o !== t && o.pid === d.id) { o.pid = null; o.conf = ''; }
        t.pid = d.id; t.conf = 'flash'; t.score = d.score; t.flashT = now;
        if (d.score > .7 && now - t.sigT > 3000) { const s = signature(t); if (s) { t.sigT = now; ctx.sendSig(d.id, s); } }
      }
    }
    // not seen by flash: try clothing colours (only if nobody else in view already holds that id)
    if (t.conf !== 'flash' && now - (t.lookT || 0) > 500) {
      t.lookT = now; const s = signature(t); if (!s) continue;
      let best = null, bv = 0, second = 0;
      for (const o of others) { if (!o.sig) continue; const v = bhatta(s, o.sig); if (v > bv) { second = bv; bv = v; best = o.id; } else if (v > second) second = v; }
      const taken = tracks.some(x => x !== t && x.pid === best && x.conf === 'flash');
      if (best && bv >= .86 && bv - second >= .05 && !taken) { t.pid = best; t.conf = 'look'; t.score = bv; }
      else if (t.conf === 'look' && bv < .8) { t.pid = null; t.conf = ''; }
    }
  }
}

// clothing colour signature: hue/saturation histogram of the torso
const sc = document.createElement('canvas'); sc.width = sc.height = 24; const sx = sc.getContext('2d', { willReadFrequently: true });
function signature(t) {
  const l = t.l; if (!vis(l, P.lSh) || !vis(l, P.rSh)) return null;
  const hipY = vis(l, P.lHip) && vis(l, P.rHip) ? (l[P.lHip].y + l[P.rHip].y) / 2 : Math.min(1, (l[P.lSh].y + l[P.rSh].y) / 2 + (t.box.y1 - t.box.y0) * .3);
  const xa = Math.min(l[P.lSh].x, l[P.rSh].x), xb = Math.max(l[P.lSh].x, l[P.rSh].x), w = xb - xa;
  const x0 = xa + w * .15, x1 = xb - w * .15, y0 = (l[P.lSh].y + l[P.rSh].y) / 2 + (hipY - l[P.lSh].y) * .12, y1 = hipY - (hipY - y0) * .1;
  const vw = video.videoWidth, vh = video.videoHeight, W = (x1 - x0) * vw, H = (y1 - y0) * vh;
  if (W < 8 || H < 8) return null;
  sx.drawImage(video, x0 * vw, y0 * vh, W, H, 0, 0, 24, 24);
  const d = sx.getImageData(0, 0, 24, 24).data, h = new Float32Array(27);
  for (let i = 0; i < d.length; i += 4) {
    const r = d[i] / 255, g = d[i + 1] / 255, b = d[i + 2] / 255, mx = Math.max(r, g, b), mn = Math.min(r, g, b), c = mx - mn, s = mx ? c / mx : 0;
    if (s < .22 || mx < .12) { h[24 + Math.min(2, Math.floor(mx * 3))]++; continue; }
    let hu = c === 0 ? 0 : mx === r ? ((g - b) / c) % 6 : mx === g ? (b - r) / c + 2 : (r - g) / c + 4; hu = (hu * 60 + 360) % 360;
    h[Math.floor(hu / 30) * 2 + (s > .55 ? 1 : 0)]++;
  }
  let sum = 0; for (const v of h) sum += v; return Array.from(h, v => +(v / sum).toFixed(4));
}
const bhatta = (a, b) => { let s = 0; for (let i = 0; i < a.length; i++) s += Math.sqrt(a[i] * b[i]); return s; };
export function mergeSig(old, s) { if (!old) return s; return old.map((v, i) => +(v * .7 + s[i] * .3).toFixed(4)); }

/* ---------- screen <-> camera mapping (video is object-fit: cover) ---------- */
function fit() { const vw = video.videoWidth || 1280, vh = video.videoHeight || 720, k = Math.max(innerWidth / vw, innerHeight / vh); return { vw, vh, k, ox: (innerWidth - vw * k) / 2, oy: (innerHeight - vh * k) / 2 }; }
export function toScreen(x, y) { const f = fit(); return [f.ox + x * f.vw * f.k, f.oy + y * f.vh * f.k]; }
export function toVideo(sx, sy) { const f = fit(); return [(sx - f.ox) / (f.vw * f.k), (sy - f.oy) / (f.vh * f.k)]; }

/* ---------- body zones under the crosshair ---------- */
function inPoly(x, y, poly) { let c = false; for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) { const [xi, yi] = poly[i], [xj, yj] = poly[j]; if ((yi > y) !== (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi + 1e-9) + xi) c = !c; } return c; }
export function zones(t) {
  const l = t.l, vw = video.videoWidth || 1280, vh = video.videoHeight || 720, a = l[P.lSh], b = l[P.rSh];
  const swPx = Math.max(12, Math.hypot((a.x - b.x) * vw, (a.y - b.y) * vh));          // shoulder width in pixels
  const hip = vis(l, P.lHip) && vis(l, P.rHip);
  const hl = hip ? l[P.lHip] : { x: a.x, y: a.y + 1.5 * swPx / vh }, hr = hip ? l[P.rHip] : { x: b.x, y: b.y + 1.5 * swPx / vh };
  const wide = (p, q, k) => [p.x + (p.x - q.x) * k, p.y];
  const body = [wide(a, b, .18), wide(b, a, .18), wide(hr, hl, .15), wide(hl, hr, .15)];
  const ears = vis(l, P.lEar) && vis(l, P.rEar);
  const hx = ears ? (l[P.lEar].x + l[P.rEar].x) / 2 : l[P.nose].x, hy = ears ? (l[P.lEar].y + l[P.rEar].y) / 2 : l[P.nose].y;
  const head = [hx, hy - .05 * swPx / vh, swPx * .42];                                     // centre x, y (0..1), radius px
  let legs = null;
  if (hip) {
    const low = (an, kn, h) => vis(l, an) ? l[an] : vis(l, kn) ? l[kn] : { x: h.x, y: h.y + 2.2 * swPx / vh };
    const lk = low(P.lAn, P.lKn, hl), rk = low(P.rAn, P.rKn, hr), w = .35 * swPx / vw;
    const top = Math.min(hl.y, hr.y), bot = Math.max(lk.y, rk.y);
    legs = [[Math.min(hl.x, hr.x) - w, top], [Math.max(hl.x, hr.x) + w, top], [Math.max(lk.x, rk.x) + w, bot], [Math.min(lk.x, rk.x) - w, bot]];
  }
  return { head, body, legs };
}
// which tracked person (and which zone) is under screen point sx, sy
export function under(sx, sy) {
  const [x, y] = toVideo(sx, sy), vw = video.videoWidth || 1280, vh = video.videoHeight || 720;
  let best = null;
  for (const t of tracks) {
    if (performance.now() - t.seen > 300) continue;
    const z = zones(t), [hx, hy, hr] = z.head;
    let zone = null;
    if (Math.hypot((x - hx) * vw, (y - hy) * vh) <= hr) zone = 'head';
    else if (inPoly(x, y, z.body)) zone = 'body';
    else if (z.legs && inPoly(x, y, z.legs)) zone = 'legs';
    if (zone && (!best || (t.box.y1 - t.box.y0) > (best.t.box.y1 - best.t.box.y0))) best = { t, zone };
  }
  return best;
}
