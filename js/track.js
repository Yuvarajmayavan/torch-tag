// Person tracking for multiplayer.
// 1) MediaPipe Pose finds every body in the camera (head / body / legs), on the phone, offline.
//    Battery saver uses the lite model; Balanced and High use the full model (more accurate joints).
// 2) Each body is followed frame to frame with motion prediction (js/trackcore.js). Hits are tested at the
//    moment the frame on screen was taken (what the player saw and aimed at), with the exact body outline.
// 3) Who is who: the room's looks from the lobby scan (js/appear.js: 7 body parts, colours, texture, leg length)
//    name a body in 1-3 frames in good light. The flash code blinking in the person's hands names it in the dark
//    and confirms looks. Light decides the mix (js/cam.js scene): dark = flash only, bright sun = looks first.
//    Any doubt = no name = no hit (never the wrong player).
// 4) Boxes on screen are smoothed separately (display only); hit tests use the unsmoothed prediction.
import { detect } from './detect.js';
import { video, setRegions, frame, AIM, scene, colourTrust } from './cam.js';
import { Tracker, unitOf, SIG_LEN as SL, mergeSig as merge } from './trackcore.js';
import * as A from './appear.js';

const VER = '0.10.14', CDN = `https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@${VER}`;
const MODEL = { lite: 'assets/models/pose_landmarker_lite.task', full: 'assets/models/pose_landmarker_full.task' };
// pose runs per second while someone is in view / while nobody is (battery). In the dark: dark/idleDark.
const Q = {
  saver: { model: 'lite', fps: 9, idle: 4, dark: 6, idleDark: 2, poses: 4 },
  balanced: { model: 'full', fps: 12, idle: 6, dark: 8, idleDark: 3, poses: 5 },
  high: { model: 'full', fps: 18, idle: 9, dark: 10, idleDark: 4, poses: 6 }
};
const T = new Tracker();
export const tracks = T.tracks;
export const core = T;            // for tests and ?debug
export const status = { ready: false, error: '', model: '', ms: 0, amb: false };
export const SIG_LEN = SL;
export const mergeSig = (old, s) => merge(old, s, .3);
// flash delay (torch + camera) learned per player: shared by the aim box and the body regions
export const lagMemo = new Map();
let vision = null, lm = null, gen = 0, timer = 0, lastTs = 0, ctx = null, q = Q.balanced, cost = 0, runs = 0, pokeT = 0, downgraded = false, learnT = 0, galV = -1;
let sigOf = () => null;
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

// c: { now(), chip, gfx, others() -> [{id, slot}], looks() -> {v, list: [{id, look}]} (room looks, not mine),
//      onLearn(id, F) (a flash-named body's look seen in play), scan: true (lobby scan: no flash regions) }
export function start(c) {
  ctx = c; stop(); T.tracks.length = 0; cost = 0; runs = 0; downgraded = false; galV = -1; learnT = 0;
  const gfx = c.gfx || (c.fps && c.fps <= 8 ? 'saver' : 'balanced'); q = Q[gfx] || Q.balanced;
  const g = gen; setRegions(c.scan ? null : regions);
  initPose(gfx).then(() => { if (g === gen) loop(g); }).catch(() => { });
}
export function stop() { gen++; clearTimeout(timer); timer = 0; setRegions(null); }
// call when the player fires: pose runs at full rate for a few seconds
export const poke = () => { pokeT = performance.now(); };
// the time of the camera frame on screen now (what the player sees and aims at)
export const shown = () => { const n = performance.now(); return frame.t && n - frame.t < 150 && frame.t <= n ? frame.t : n - 30; };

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
  const busy = T.tracks.some(t => t0 - t.tObs < 1500) || t0 - pokeT < 2500, dark = scene.mode === 'dark';
  // in the dark the pose model sees less and the flash does the naming: run it less often (battery, heat)
  const fps = dark ? (busy ? q.dark : q.idleDark) : (busy ? q.fps : q.idle);
  const iv = Math.max(1000 / fps, cost * 2.5);     // never more than ~40% of the main thread
  timer = setTimeout(() => loop(g), Math.max(4, iv - dt));
}

function step() {
  if (!lm || video.readyState < 2 || !video.videoWidth) return false;
  const now = performance.now(), ts = Math.max(lastTs + 1, now); lastTs = ts;
  const res = lm.detectForVideo(video, ts);
  const tF = frame.t && now - frame.t < 150 && frame.t <= now ? frame.t : now - 15;   // when the camera took this frame
  const vw = video.videoWidth, vh = video.videoHeight, L = res.landmarks || [];
  if (ctx.looks) { const g = ctx.looks(); if (g && g.v !== galV) { galV = g.v; T.setGallery(g.list); } }
  const rel = colourTrust(), useLook = rel > .1 && scene.mode !== 'dark';
  const memo = new Map();   // looks of each detection, computed at most once per frame and only when needed
  sigOf = i => { if (!useLook) return null; if (!memo.has(i)) memo.set(i, L[i] ? look(L[i], vw, vh, rel) : null); return memo.get(i); };
  T.update(L, tF, vw, vh, sigOf, { rel });
  if (!ctx.scan) {
    for (const t of T.tracks) if (t.tObs === tF) region(t, vw, vh);
    identify(performance.now());
    if (ctx.onLearn && now - learnT > 2000) { learnT = now; for (const x of T.learned(tF)) ctx.onLearn(x.id, x.F); }
  }
  return true;
}

/* ---------- looks: 11 small tiles along the body (hair, chest, belly, arms, thighs, shins, shoes) ---------- */
const TW = A.TW, tc = document.createElement('canvas'); tc.width = A.NT * TW; tc.height = TW;
const tx = tc.getContext('2d', { willReadFrequently: true });
const R = A.newRects();
function look(lmk, vw, vh, rel) {
  const P = lmk.map(p => ({ x: p.x * vw, y: p.y * vh, c: Math.min(p.visibility ?? 1, p.presence ?? 1) })), u = unitOf(P);
  if (!u) return null;
  A.tileRects(P, u, R);
  tx.clearRect(0, 0, tc.width, TW); let any = false;
  for (let k = 0; k < A.NT; k++) {
    const r = R[k]; if (!r.on) continue;
    r.x0 = Math.max(0, r.x0); r.y0 = Math.max(0, r.y0); r.x1 = Math.min(vw, r.x1); r.y1 = Math.min(vh, r.y1);
    if (r.x1 - r.x0 < 3 || r.y1 - r.y0 < 3) { r.on = false; continue; }
    tx.drawImage(video, r.x0, r.y0, r.x1 - r.x0, r.y1 - r.y0, k * TW, 0, TW, TW); any = true;
  }
  if (!any) return null;
  return A.features(tx.getImageData(0, 0, tc.width, TW).data, R, scene.wb, Math.max(20, scene.lum), P, u, rel, null, TW);
}

/* ---------- flash region: hands, arms, chest and face (where a held phone is) ---------- */
function region(t, vw, vh) {
  const l = t.S, ids = [0, 11, 12, 13, 14, 15, 16, 23, 24];
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  for (const i of ids) if (l[i].c >= .5) { x0 = Math.min(x0, l[i].x); y0 = Math.min(y0, l[i].y); x1 = Math.max(x1, l[i].x); y1 = Math.max(y1, l[i].y); }
  if (!(x1 > x0)) { x0 = t.pb.x0; x1 = t.pb.x1; y0 = t.pb.y0; y1 = (t.pb.y0 + t.pb.y1) / 2; }
  const px = (x1 - x0) * .25 + .3 * t.u, py = (y1 - y0) * .2 + .3 * t.u;
  if (!t.reg) t.reg = { ht: [], cv: null, b: { x0: 0, y0: 0, x1: 0, y1: 0 } };
  const b = t.reg.b; b.x0 = Math.max(0, (x0 - px) / vw); b.y0 = Math.max(0, (y0 - py) / vh); b.x1 = Math.min(1, (x1 + px) / vw); b.y1 = Math.min(1, (y1 + py) / vh);
}
// called by the camera every frame: each region moves with its body's predicted motion
const regs = [];
function regions() {
  const now = performance.now(); regs.length = 0;
  for (const t of T.tracks) {
    const r = t.reg; if (!r || !r.b || now - t.tObs > 400) continue;
    const [dx, dy] = T.offset(t, now), vw = T.vw, vh = T.vh;
    r.x0 = r.b.x0 + dx / vw; r.x1 = r.b.x1 + dx / vw; r.y0 = r.b.y0 + dy / vh; r.y1 = r.b.y1 + dy / vh;
    regs.push(r);
  }
  return regs;
}

/* ---------- who is who: flash codes in the body regions ---------- */
const sdc = new Float32Array(24), ord = [0, 0, 0];
function identify(now) {
  const others = ctx.others(), t0 = ctx.now(), vw = video.videoWidth, vh = video.videoHeight;
  if (!others.length) return;
  const bright = scene.mode === 'bright';
  for (const t of T.tracks) {
    const r = t.reg;
    if (!r || !r.cv || r.ht.length < 10 || now - t.tObs > 300) continue;
    // the 3 cells that changed the most (a blinking phone)
    const win = ctx.chip * 12; let i0 = r.ht.length; while (i0 > 0 && r.ht[i0 - 1] >= t0 - win) i0--;
    const n = r.ht.length - i0; if (n < 10) continue;
    for (let c = 0; c < r.cv.length; c++) {
      const a = r.cv[c]; let m = 0, v = 0, d = 0;
      for (let k = i0; k < a.length; k++) m += a[k]; m /= n;
      for (let k = i0; k < a.length; k++) { v += (a[k] - m) ** 2; if (k > i0) d += Math.abs(a[k] - a[k - 1]); }
      // in strong light the flash adds little: rank by frame-to-frame change, which a steady bright patch lacks
      sdc[c] = bright ? d / n : Math.sqrt(v / n);
    }
    ord[0] = ord[1] = ord[2] = -1;
    for (let c = 0; c < r.cv.length; c++) for (let j = 0; j < 3; j++) if (ord[j] < 0 || sdc[c] > sdc[ord[j]]) { for (let k = 2; k > j; k--) ord[k] = ord[k - 1]; ord[j] = c; break; }
    let d = null, ci = -1;
    for (const c of ord) { if (c < 0) continue; const q = detect(r.ht, r.cv[c], t0, ctx.chip, others, { minSd: bright ? 3 : 5, memo: lagMemo }); if (q.id && (!d || q.score > d.score)) { d = q; ci = c; } }
    if (!d) continue;
    // where the flash is: it must be in the hands (or at the chest / face) of exactly one body
    const cx = r.x0 + ((ci % 6) + .5) / 6 * (r.x1 - r.x0), cy = r.y0 + (((ci / 6) | 0) + .5) / 4 * (r.y1 - r.y0);
    T.bindFlash(d.id, cx * vw, cy * vh, now, d.score);
  }
}

/* ---------- lobby scan: the look of one body (js/enrol.js) ---------- */
// id: take the body named `id` by its flash; else the only body in view (it must stand clear, mostly in frame).
// Returns { F, view, cx, size, trust } or null; F is a fresh copy.
export function scanGrab(id = null) {
  const tF = T.t; if (!tF) return null;
  const live = T.tracks.filter(t => t.tObs === tF);
  const t = id ? live.find(x => x.pid === id && x.conf === 'flash') : (live.length === 1 ? live[0] : null);
  if (!t || t.mix.size) return null;
  const F = sigOf(t.det); if (!F || !A.partSeen(F, 1)) return null;
  const b = t.box; if (b.x0 < .01 || b.x1 > .99) return null;    // cut off at the frame edge
  return { F: F.slice(), view: F[A.F_VIEW], cx: (b.x0 + b.x1) / 2, size: b.y1 - b.y0, trust: colourTrust() };
}
export const lightOK = () => colourTrust() > .5;

/* ---------- screen <-> camera mapping (video is object-fit: cover, not mirrored) ---------- */
function fit() { const vw = video.videoWidth || 1280, vh = video.videoHeight || 720, k = Math.max(innerWidth / vw, innerHeight / vh); return { vw, vh, k, ox: (innerWidth - vw * k) / 2, oy: (innerHeight - vh * k) / 2 }; }
export function toScreen(x, y) { const f = fit(); return [f.ox + x * f.vw * f.k, f.oy + y * f.vh * f.k]; }
export function toVideo(sx, sy) { const f = fit(); return [(sx - f.ox) / (f.vw * f.k), (sy - f.oy) / (f.vh * f.k)]; }

/* ---------- smoothed box for drawing (display only: hits use the exact prediction) ---------- */
// box (0..1) of track t at the shown frame, eased so it glides instead of jumping between pose frames
export function drawBox(t, now = performance.now()) {
  const ts = shown(), [dx, dy] = T.offset(t, ts), vw = T.vw, vh = T.vh;
  const x0 = t.box.x0 + dx / vw, y0 = t.box.y0 + dy / vh, x1 = t.box.x1 + dx / vw, y1 = t.box.y1 + dy / vh;
  let d = t.disp;
  if (!d || now - d.t > 300) { d = t.disp = { x0, y0, x1, y1, t: now }; return d; }
  const dt = Math.max(1, now - d.t), jump = Math.max(Math.abs(x0 - d.x0), Math.abs(x1 - d.x1), Math.abs(y0 - d.y0)) / Math.max(.02, y1 - y0);
  const a = 1 - Math.exp(-dt / (jump > .25 ? 25 : 70));          // far behind: catch up fast; small wobble: glide
  d.x0 += (x0 - d.x0) * a; d.y0 += (y0 - d.y0) * a; d.x1 += (x1 - d.x1) * a; d.y1 += (y1 - d.y1) * a; d.t = now;
  return d;
}

/* ---------- body zones under the crosshair ---------- */
// outline for drawing (head circle, body and legs polygons), moved to the shown frame
export function zones(t) {
  const vw = video.videoWidth || 1280, vh = video.videoHeight || 720, [dx, dy] = T.offset(t, shown()), sh = t.sh;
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
// which tracked person (and which zone) is under screen point sx, sy in the frame on screen. null if nobody, or if unsure.
export function under(sx, sy) {
  const [x, y] = toVideo(sx, sy), vw = video.videoWidth || 1280, vh = video.videoHeight || 720;
  const r = T.pick(x * vw, y * vh, shown());
  status.amb = !!(r && r.amb);
  return r && !r.amb ? { t: r.t, zone: r.zone } : null;
}
// may a flash lock on player `id` from the aim box be trusted? (no if that player's body is visible elsewhere,
// the crosshair is on someone else's named body, or the crosshair sits between two people)
export function flashOK(id, sx = innerWidth / 2, sy = innerHeight / 2) {
  const f = fit(), [x, y] = toVideo(sx, sy), half = Math.min(f.vw, f.vh) * AIM / 2;
  return T.flashOK(id, x * f.vw, y * f.vh, shown(), half);
}
