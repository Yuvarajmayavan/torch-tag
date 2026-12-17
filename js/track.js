// Person tracking for multiplayer.
// 1) MediaPipe Pose finds every body in the camera (head / body / legs), on the phone, offline.
//    Battery saver uses the lite model; Balanced and High use the full model (more accurate joints).
// 2) Each body is followed frame to frame with motion prediction (js/trackcore.js), so a shot lands where
//    the person is at the moment of firing, not where they were when the camera frame was taken.
// 3) A body gets its player name from the flash code blinking in that person's hands, and keeps it while
//    the phone is hidden. If two people overlap, the name is only trusted again once clothing confirms it.
// 4) Clothing colours (torso + legs, corrected for light) are learned and shared, so a player can be
//    recognised without their flash. Any doubt = no name = no hit (never the wrong player).
import { detect } from './detect.js';
import { video, setRegions, frame, AIM } from './cam.js';
import { Tracker, histRGBA, makeSig, SIG_LEN as SL, mergeSig as merge } from './trackcore.js';

const VER = '0.10.14', CDN = `https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@${VER}`;
const MODEL = { lite: 'assets/models/pose_landmarker_lite.task', full: 'assets/models/pose_landmarker_full.task' };
// pose runs per second while someone is in view / while nobody is (battery)
const Q = { saver: { model: 'lite', fps: 9, idle: 4, poses: 4 }, balanced: { model: 'full', fps: 12, idle: 6, poses: 5 }, high: { model: 'full', fps: 18, idle: 9, poses: 6 } };
const T = new Tracker();
export const tracks = T.tracks;
export const core = T;            // for tests and ?debug
export const status = { ready: false, error: '', model: '', ms: 0, amb: false };
export const SIG_LEN = SL;
export const mergeSig = (old, s) => merge(old, s, .3);
let vision = null, lm = null, gen = 0, timer = 0, lastTs = 0, ctx = null, q = Q.balanced, cost = 0, runs = 0, pokeT = 0, lookT = 0, downgraded = false;
let wb = [1, 1, 1], lref = 110, wbT = 0, sigOf = () => null;
const lms = {};

async function load(model, poses) {
  if (!vision) {
    const m = await import(`${CDN}/vision_bundle.mjs`);
    vision = { PL: m.PoseLandmarker, fs: await m.FilesetResolver.forVisionTasks(`${CDN}/wasm`) };
  }
  if (!lms[model]) lms[model] = (async () => {
    const o = d => ({ baseOptions: { modelAssetPath: MODEL[model], delegate: d }, runningMode: 'VIDEO', numPoses: poses, minPoseDetectionConfidence: .5, minPosePresenceConfidence: .5, minTrackingConfidence: .5 });
    try { return await vision.PL.createFromOptions(vision.fs, o('GPU')); } catch (e) { return await vision.PL.createFromOptions(vision.fs, o('CPU')); }
  })().catch(e => { delete lms[model]; throw e; });
  const l = await lms[model];
  try { await l.setOptions({ numPoses: poses }); } catch (e) { }
  return l;
}
export async function initPose(gfx = 'balanced') {
  const want = Q[gfx] || Q.balanced;
  try { lm = await load(want.model, want.poses); status.model = want.model; }
  catch (e) {
    if (want.model === 'lite') { status.error = String(e.message || e); throw e; }
    try { lm = await load('lite', want.poses); status.model = 'lite'; }        // full model failed (memory / download): use lite
    catch (e2) { status.error = String(e2.message || e2); throw e2; }
  }
  status.ready = true; return lm;
}

// c: { now(), chip, gfx, others() -> [{id, slot, sig}], sendSig(id, sig) }   (older callers may pass fps instead of gfx)
export function start(c) {
  ctx = c; stop(); T.tracks.length = 0; cost = 0; runs = 0; downgraded = false;
  const gfx = c.gfx || (c.fps && c.fps <= 8 ? 'saver' : 'balanced'); q = Q[gfx] || Q.balanced;
  const g = gen; setRegions(regions);
  initPose(gfx).then(() => { if (g === gen) loop(g); }).catch(() => { });
}
export function stop() { gen++; clearTimeout(timer); timer = 0; setRegions(null); }
// call when the player fires: pose runs at full rate for a few seconds
export const poke = () => { pokeT = performance.now(); };

function loop(g) {
  if (g !== gen) return;
  const t0 = performance.now(); let ran = false;
  try { ran = step(); } catch (e) { console.warn(e); }
  const dt = performance.now() - t0;
  if (ran) {
    cost = cost ? cost * .85 + dt * .15 : dt; runs++; status.ms = Math.round(cost);
    // the full model is too slow on this phone: switch to lite once
    if (!downgraded && status.model === 'full' && runs > 40 && cost > 65) { downgraded = true; load('lite', q.poses).then(l => { lm = l; status.model = 'lite'; }).catch(() => { }); }
  }
  const busy = T.tracks.some(t => t0 - t.tObs < 1500) || t0 - pokeT < 2500;
  const iv = Math.max(1000 / (busy ? q.fps : q.idle), cost * 2.5);     // never more than ~40% of the main thread
  timer = setTimeout(() => loop(g), Math.max(4, iv - dt));
}

function step() {
  if (!lm || video.readyState < 2 || !video.videoWidth) return false;
  const now = performance.now(), ts = Math.max(lastTs + 1, now); lastTs = ts;
  const res = lm.detectForVideo(video, ts);
  const tF = frame.t && now - frame.t < 150 && frame.t <= now ? frame.t : now - 15;   // when the camera took this frame
  const vw = video.videoWidth, vh = video.videoHeight, L = res.landmarks || [];
  if (now - wbT > 1000) whiteBalance(now);
  const memo = new Map();   // clothing of each detection, computed at most once per frame and only when needed
  sigOf = i => { if (!memo.has(i)) memo.set(i, L[i] ? clothes(L[i].map(p => ({ x: p.x * vw, y: p.y * vh, c: Math.min(p.visibility ?? 1, p.presence ?? 1) }))) : null); return memo.get(i); };
  T.update(L, tF, vw, vh, sigOf);
  for (const t of T.tracks) if (t.tObs === tF) region(t, vw, vh);
  identify(performance.now());
  return true;
}

/* ---------- flash region: hands, arms, chest and face (where a held phone is) ---------- */
function region(t, vw, vh) {
  const l = t.S, ids = [0, 11, 12, 13, 14, 15, 16, 23, 24];
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  for (const i of ids) if (l[i].c >= .5) { x0 = Math.min(x0, l[i].x); y0 = Math.min(y0, l[i].y); x1 = Math.max(x1, l[i].x); y1 = Math.max(y1, l[i].y); }
  if (!(x1 > x0)) { x0 = t.pb.x0; x1 = t.pb.x1; y0 = t.pb.y0; y1 = (t.pb.y0 + t.pb.y1) / 2; }
  const px = (x1 - x0) * .25 + .3 * t.u, py = (y1 - y0) * .2 + .3 * t.u;
  if (!t.reg) t.reg = { ht: [], cv: null };
  t.reg.b = { x0: Math.max(0, (x0 - px) / vw), y0: Math.max(0, (y0 - py) / vh), x1: Math.min(1, (x1 + px) / vw), y1: Math.min(1, (y1 + py) / vh) };
}
// called by the camera every frame: each region moves with its body's predicted motion
function regions() {
  const now = performance.now(), vw = video.videoWidth || 1280, vh = video.videoHeight || 720, out = [];
  for (const t of T.tracks) {
    const r = t.reg; if (!r || !r.b || now - t.tObs > 400) continue;
    const [dx, dy] = T.offset(t, now);
    r.x0 = r.b.x0 + dx / vw; r.x1 = r.b.x1 + dx / vw; r.y0 = r.b.y0 + dy / vh; r.y1 = r.b.y1 + dy / vh;
    out.push(r);
  }
  return out;
}

/* ---------- who is who ---------- */
function identify(now) {
  const others = ctx.others(), t0 = ctx.now(), vw = video.videoWidth, vh = video.videoHeight;
  for (const t of T.tracks) {
    const r = t.reg;
    if (!r || !r.cv || r.ht.length < 15 || now - t.tObs > 300) continue;
    // the 3 cells that changed the most (a blinking phone), keep the best code match
    const win = ctx.chip * 12, from = r.ht.findIndex(x => x >= t0 - win), i0 = Math.max(0, from);
    const sd = r.cv.map((a, i) => { let m = 0, n = a.length - i0; for (let k = i0; k < a.length; k++) m += a[k]; m /= n || 1; let v = 0; for (let k = i0; k < a.length; k++) v += (a[k] - m) ** 2; return [Math.sqrt(v / (n || 1)), i]; }).sort((x, y) => y[0] - x[0]).slice(0, 3);
    let d = { id: null, score: 0 }, ci = -1;
    for (const [, c] of sd) { const q = detect(r.ht, r.cv[c], t0, ctx.chip, others, { minSd: 5 }); if (q.id && q.score > d.score) { d = q; ci = c; } }
    if (!d.id || d.score < .64) continue;
    // where the flash is: it must be in the hands (or at the chest / face) of exactly one body
    const cx = r.x0 + ((ci % 6) + .5) / 6 * (r.x1 - r.x0), cy = r.y0 + (((ci / 6) | 0) + .5) / 4 * (r.y1 - r.y0);
    const b = T.bindFlash(d.id, cx * vw, cy * vh, now, d.score);
    if (b && d.score > .7 && now - (b.sigT || 0) > 3000) { const s = b.app || clothes(b.S); if (s) { b.sigT = now; ctx.sendSig(d.id, s); } }
  }
  // no flash name: try clothing colours twice a second (3 agreeing looks needed, never a name someone in view already has)
  if (now - lookT > 500) {
    lookT = now;
    for (const t of T.tracks) if (t.tObs === T.t && t.conf !== 'flash') T.look(t, sigOf(t.det), others, now);
  }
}

/* ---------- clothing colour signature ---------- */
const sc = document.createElement('canvas'); sc.width = sc.height = 24; const sx = sc.getContext('2d', { willReadFrequently: true });
const wc = document.createElement('canvas'); wc.width = 32; wc.height = 18; const wx = wc.getContext('2d', { willReadFrequently: true });
// grey-world white balance + scene brightness, once a second (makes colours comparable between phones and lights)
function whiteBalance(now) {
  wbT = now; if (!video.videoWidth) return;
  wx.drawImage(video, 0, 0, 32, 18); const d = wx.getImageData(0, 0, 32, 18).data; let r = 0, g = 0, b = 0;
  for (let i = 0; i < d.length; i += 4) { r += d[i]; g += d[i + 1]; b += d[i + 2]; }
  const n = d.length / 4, m = (r + g + b) / 3 / n, cl = v => Math.max(.7, Math.min(1.4, v));
  if (m < 4) return;
  wb = [cl(m / (r / n + 1e-3)), cl(m / (g / n + 1e-3)), cl(m / (b / n + 1e-3))]; lref = Math.max(20, (.3 * r + .59 * g + .11 * b) / n);
}
function crop(x0, y0, x1, y1) {
  const vw = video.videoWidth, vh = video.videoHeight;
  x0 = Math.max(0, x0); y0 = Math.max(0, y0); x1 = Math.min(vw, x1); y1 = Math.min(vh, y1);
  if (x1 - x0 < 8 || y1 - y0 < 8) return null;
  sx.drawImage(video, x0, y0, x1 - x0, y1 - y0, 0, 0, 24, 24);
  return histRGBA(sx.getImageData(0, 0, 24, 24).data, wb, lref);
}
// P: landmarks in camera pixels {x, y, c}. Torso (inside shoulders-hips) and upper legs (hips-knees).
function clothes(P) {
  if (!P || !video.videoWidth) return null;
  const ok = i => P[i] && P[i].c >= .5; if (!ok(11) || !ok(12)) return null;
  const sw = Math.abs(P[11].x - P[12].x), shy = (P[11].y + P[12].y) / 2, hips = ok(23) && ok(24);
  const hy = hips ? (P[23].y + P[24].y) / 2 : shy + Math.max(sw, 20) * 1.3;
  const xa = Math.min(P[11].x, P[12].x), xb = Math.max(P[11].x, P[12].x);
  const torso = crop(xa + sw * .15, shy + (hy - shy) * .12, xb - sw * .15, hy - (hy - shy) * .1);
  let legs = null;
  if (hips && ok(25) && ok(26)) {
    const ky = (P[25].y + P[26].y) / 2, lx0 = Math.min(P[23].x, P[24].x, P[25].x, P[26].x), lx1 = Math.max(P[23].x, P[24].x, P[25].x, P[26].x);
    legs = crop(lx0, hy + (ky - hy) * .15, lx1, ky - (ky - hy) * .1);
  }
  return makeSig(torso, legs);
}

/* ---------- screen <-> camera mapping (video is object-fit: cover, not mirrored) ---------- */
function fit() { const vw = video.videoWidth || 1280, vh = video.videoHeight || 720, k = Math.max(innerWidth / vw, innerHeight / vh); return { vw, vh, k, ox: (innerWidth - vw * k) / 2, oy: (innerHeight - vh * k) / 2 }; }
export function toScreen(x, y) { const f = fit(); return [f.ox + x * f.vw * f.k, f.oy + y * f.vh * f.k]; }
export function toVideo(sx, sy) { const f = fit(); return [(sx - f.ox) / (f.vw * f.k), (sy - f.oy) / (f.vh * f.k)]; }

/* ---------- body zones under the crosshair ---------- */
// outline for drawing (same shape as before: head circle, body and legs polygons), moved to "now"
export function zones(t) {
  const vw = video.videoWidth || 1280, vh = video.videoHeight || 720, [dx, dy] = T.offset(t, performance.now()), sh = t.sh;
  const hp = sh.parts.find(p => p.z === 'head');
  const head = hp ? [(hp.x + dx) / vw, (hp.y + dy) / vh, Math.max(hp.rx, hp.ry)] : [0, 0, 0];
  const hull = z => {
    const ps = sh.parts.filter(p => p.z === z); if (!ps.length) return null;
    const tp = ps.find(p => p.k === 'p'); if (tp) return tp.pts.map(([x, y]) => [(x + dx) / vw, (y + dy) / vh]);
    let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
    for (const p of ps) {
      const r = p.r || p.rx || 0, xs = p.k === 's' ? [p.ax, p.bx] : [p.x], ys = p.k === 's' ? [p.ay, p.by] : [p.y];
      x0 = Math.min(x0, ...xs.map(v => v - r)); x1 = Math.max(x1, ...xs.map(v => v + r)); y0 = Math.min(y0, ...ys.map(v => v - r)); y1 = Math.max(y1, ...ys.map(v => v + r));
    }
    return [[x0, y0], [x1, y0], [x1, y1], [x0, y1]].map(([x, y]) => [(x + dx) / vw, (y + dy) / vh]);
  };
  return { head, body: hull('body') || [[0, 0], [0, 0], [0, 0]], legs: hull('legs'), parts: sh.parts, dx, dy };
}
// which tracked person (and which zone) is under screen point sx, sy, right now. null if nobody, or if unsure.
export function under(sx, sy) {
  const [x, y] = toVideo(sx, sy), vw = video.videoWidth || 1280, vh = video.videoHeight || 720;
  const r = T.pick(x * vw, y * vh, performance.now());
  status.amb = !!(r && r.amb);
  return r && !r.amb ? { t: r.t, zone: r.zone } : null;
}
// may a flash lock on player `id` from the aim box be trusted? (no if that player's body is visible elsewhere,
// the crosshair is on someone else's named body, or the crosshair sits between two people)
export function flashOK(id, sx = innerWidth / 2, sy = innerHeight / 2) {
  const f = fit(), [x, y] = toVideo(sx, sy), half = Math.min(f.vw, f.vh) * AIM / 2;
  return T.flashOK(id, x * f.vw, y * f.vh, performance.now(), half);
}
