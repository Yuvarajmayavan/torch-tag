// Camera, flash beacon and aim-box brightness sampling.
import { chipOn } from './detect.js';
import { sleep, toast } from './ui.js';

export const video = document.getElementById('cam');
export const AIM = 0.12;                 // aim box = 12% of the short side of the camera frame
export const S = { track: null, stream: null, torchOK: false, zoomCap: null };
let torchState = null, torchWant = false, torchBusy = false, torchTimer = 0, wake = null, loopGen = 0;
let clock = () => performance.timeOrigin + performance.now();
export const setClock = f => { clock = f; };
let beacon = () => null;                 // returns {chip, shift, clock} or null
export const setBeacon = f => { beacon = f; torchTick(); };

// time (performance.now) the newest camera frame was captured, for motion prediction in track.js
export const frame = { t: 0 };
// scene light, measured 4 times a second from a small copy of the frame (after the camera's auto exposure):
// lum = mean brightness 0..255, clip = share of blown-out pixels, wb = grey-world colour gains,
// mode: 'dark' (flash is the main cue), 'bright' (strong sun: looks are the main cue), else 'mixed'.
export const scene = { lum: 110, clip: 0, wb: [1, 1, 1], mode: 'mixed', t: 0 };
// how far colours can be trusted (0 = too dark to see clothes, 1 = good light)
export const colourTrust = () => Math.max(0, Math.min(1, (scene.lum - 22) / 45)) * (scene.clip > .25 ? .7 : 1);
const scv = document.createElement('canvas'); scv.width = 32; scv.height = 18;
const scx = scv.getContext('2d', { willReadFrequently: true });
function measureScene(pn) {
  scene.t = pn; scx.drawImage(video, 0, 0, 32, 18);
  const d = scx.getImageData(0, 0, 32, 18).data; let r = 0, g = 0, b = 0, cl = 0;
  for (let i = 0; i < d.length; i += 4) { r += d[i]; g += d[i + 1]; b += d[i + 2]; if (d[i] > 248 && d[i + 1] > 248 && d[i + 2] > 248) cl++; }
  const n = d.length / 4, m = (r + g + b) / 3 / n, lum = (.3 * r + .59 * g + .11 * b) / n, k = v => Math.max(.7, Math.min(1.4, v));
  scene.lum = scene.lum * .6 + lum * .4; scene.clip = scene.clip * .6 + cl / n * .4;
  if (m >= 4) scene.wb = [k(m / (r / n + 1e-3)), k(m / (g / n + 1e-3)), k(m / (b / n + 1e-3))];
  const was = scene.mode;   // with hysteresis, so the mode doesn't flicker
  if (was === 'dark' ? scene.lum < 42 : scene.lum < 30) scene.mode = 'dark';
  else if (was === 'bright' ? scene.clip > .03 || scene.lum > 140 : scene.clip > .07 || scene.lum > 160) scene.mode = 'bright';
  else scene.mode = 'mixed';
}
// history: one time array, 9 brightness arrays (3x3 grid, cell 4 = aim box)
export const H = { t: [], v: Array.from({ length: 9 }, () => []) };

const hasTorch = t => { try { return !!(t.getCapabilities && t.getCapabilities().torch); } catch (e) { return false; } };
async function open(c) {
  const s = await navigator.mediaDevices.getUserMedia({ video: c, audio: false });
  video.srcObject = s; try { await video.play(); } catch (e) { }
  await sleep(350); return s;
}
let startGen = 0;   // bumped by stop(): a start still waiting (permission prompt) when the player leaves gives its camera back
export async function start(needTorch = true) {
  const g = ++startGen, gone = () => { if (g === startGen) return false; if (S.stream) S.stream.getTracks().forEach(t => t.stop()); S.stream = S.track = null; S.torchOK = false; return true; };
  if (S.track && S.track.readyState === 'live') return true;
  if (!navigator.mediaDevices?.getUserMedia) { toast('Camera not supported in this browser'); return false; }
  const base = { width: { ideal: 1280 }, height: { ideal: 720 }, frameRate: { ideal: 30 } };
  try { S.stream = await open({ ...base, facingMode: { ideal: 'environment' } }); }
  catch (e) { if (g === startGen) toast('Camera blocked. Allow camera access and try again.', 3500); return false; }
  if (gone()) return false;
  S.track = S.stream.getVideoTracks()[0]; S.torchOK = hasTorch(S.track);
  if (!S.torchOK && needTorch) {          // some phones only give the flash on one back camera
    const first = S.track.getSettings().deviceId;
    const devs = (await navigator.mediaDevices.enumerateDevices()).filter(d => d.kind === 'videoinput' && d.deviceId !== first);
    for (const d of devs) {
      S.stream.getTracks().forEach(t => t.stop());
      try { S.stream = await open({ ...base, deviceId: { exact: d.deviceId } }); S.track = S.stream.getVideoTracks()[0]; if (hasTorch(S.track)) { S.torchOK = true; break; } } catch (e) { }
    }
    if (!S.torchOK) { S.stream.getTracks().forEach(t => t.stop()); S.stream = await open({ ...base, facingMode: { ideal: 'environment' } }); S.track = S.stream.getVideoTracks()[0]; S.torchOK = hasTorch(S.track); }
  }
  try {
    const cap = S.track.getCapabilities();
    if (cap.exposureCompensation && needTorch) await S.track.applyConstraints({ advanced: [{ exposureCompensation: Math.max(cap.exposureCompensation.min, -1.3) }] });
    S.zoomCap = cap.zoom || null;
  } catch (e) { }
  if (gone()) return false;
  torchState = null; sizeAim(); loop(); torchTick(); awake();
  return true;
}
export function stop() {
  loopGen++; startGen++; clearTimeout(torchTimer); torchTimer = 0;
  if (S.stream) S.stream.getTracks().forEach(t => t.stop());
  S.stream = S.track = null; S.torchOK = false; torchState = null; video.srcObject = null;
  try { wake && wake.release(); } catch (e) { } wake = null; beacon = () => null;
}
export const live = () => !!(S.track && S.track.readyState === 'live');
async function awake() { try { if ('wakeLock' in navigator && document.visibilityState === 'visible') wake = await navigator.wakeLock.request('screen'); } catch (e) { } }
document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible' && S.track) awake(); });

async function setTorch(on) {
  torchWant = on; if (!S.torchOK || !S.track || torchBusy) return; torchBusy = true;
  try { while (torchState !== torchWant) { const w = torchWant; await S.track.applyConstraints({ advanced: [{ torch: w }] }); torchState = w; } } catch (e) { }
  torchBusy = false;
}
export const torchOff = () => setTorch(false);
function torchTick() {
  clearTimeout(torchTimer); if (!S.track) return;
  const b = beacon();
  if (!b) { setTorch(false); return; }          // idle until setBeacon() hands us a code (it restarts this)
  const t = b.clock(), k = Math.floor(t / b.chip);
  setTorch(chipOn(t, b.chip, b.shift) === 1);
  torchTimer = setTimeout(torchTick, Math.max(4, (k + 1) * b.chip - t + 2));
}
export async function setZoom(z) {
  if (!S.track || !S.zoomCap) return false;
  const v = Math.min(S.zoomCap.max, Math.max(S.zoomCap.min, z));
  try { await S.track.applyConstraints({ advanced: [{ zoom: v }] }); return true; } catch (e) { return false; }
}

// sample a 3x3 grid around the centre; each cell = one aim box
const G = 96, CELL = 32, NEED = 12;
const cv = document.createElement('canvas'); cv.width = cv.height = G;
const cx = cv.getContext('2d', { willReadFrequently: true });
const hist = new Uint16Array(256), s9 = new Float32Array(9), s24 = new Float32Array(24);
function sample() {
  const vw = video.videoWidth, vh = video.videoHeight; if (!vw) return null;
  const s = Math.min(vw, vh) * AIM * 3;
  cx.drawImage(video, (vw - s) / 2, (vh - s) / 2, s, s, 0, 0, G, G);
  const d = cx.getImageData(0, 0, G, G).data, out = s9;
  for (let cy = 0; cy < 3; cy++) for (let cxi = 0; cxi < 3; cxi++) {
    hist.fill(0);
    for (let y = cy * CELL; y < cy * CELL + CELL; y++) for (let x = cxi * CELL; x < cxi * CELL + CELL; x++) {
      const i = (y * G + x) * 4; hist[(d[i] * 54 + d[i + 1] * 183 + d[i + 2] * 19) >> 8]++;
    }
    let acc = 0, sum = 0; for (let y = 255; y >= 0 && acc < NEED; y--) { const c = Math.min(hist[y], NEED - acc); acc += c; sum += c * y; }
    out[cy * 3 + cxi] = sum / NEED;
  }
  return out;
}
let sampling = false, regionsFn = null;
export const setRegions = f => { regionsFn = f; };
// a person's hands/chest area split into 6x4 cells; the blinking phone shows up as one cell changing.
// Each cell reports its brightest few pixels (like the aim box): a small far-away flash changes the peak a lot
// but the cell average only a little.
const CX = 6, CY = 4, CW = 16, PEAK = 6, rcv = document.createElement('canvas'); rcv.width = CX * CW; rcv.height = CY * CW; const rcx = rcv.getContext('2d', { willReadFrequently: true });
const rh = new Uint16Array(CX * CY * 64);
function sampleRegion(r, vw, vh) {
  const x0 = r.x0 * vw, y0 = r.y0 * vh, w = (r.x1 - r.x0) * vw, h = (r.y1 - r.y0) * vh; if (w < 6 || h < 6) return null;
  rcx.drawImage(video, x0, y0, w, h, 0, 0, CX * CW, CY * CW);
  const d = rcx.getImageData(0, 0, CX * CW, CY * CW).data, out = s24, W = CX * CW;
  rh.fill(0);
  for (let y = 0; y < CY * CW; y++) for (let x = 0; x < W; x++) { const i = (y * W + x) * 4; rh[(((y / CW) | 0) * CX + ((x / CW) | 0)) * 64 + ((d[i] * 54 + d[i + 1] * 183 + d[i + 2] * 19) >> 10)]++; }
  for (let c = 0; c < out.length; c++) {
    let acc = 0, sum = 0;
    for (let b = 63; b >= 0 && acc < PEAK; b--) { const n = Math.min(rh[c * 64 + b], PEAK - acc); acc += n; sum += n * (b * 4 + 2); }
    out[c] = sum / PEAK;
  }
  return out;
}
export const setSampling = on => { sampling = on; if (!on) { H.t.length = 0; H.v.forEach(a => a.length = 0); } };
function loop() {
  const g = ++loopGen, rv = 'requestVideoFrameCallback' in HTMLVideoElement.prototype;
  const next = () => rv ? video.requestVideoFrameCallback(cb) : requestAnimationFrame(() => cb());
  const cb = (ts, meta) => {
    if (g !== loopGen || !S.track) return;
    const pn = performance.now();
    if (pn - scene.t > 250 && video.readyState >= 2 && video.videoWidth) measureScene(pn);
    frame.t = meta && meta.captureTime && Math.abs(meta.captureTime - pn) < 800 ? meta.captureTime : meta && meta.presentationTime && pn - meta.presentationTime < 300 ? meta.presentationTime - 20 : pn - 30;
    if (sampling && video.readyState >= 2) {
      const v = sample();
      if (v) {
        let t = clock();
        if (meta && meta.captureTime && Math.abs(meta.captureTime - performance.now()) < 800) t = t - (performance.now() - meta.captureTime);
        H.t.push(t); for (let i = 0; i < 9; i++) H.v[i].push(v[i]);
        while (H.t.length && H.t[0] < t - 4000) { H.t.shift(); H.v.forEach(a => a.shift()); }
        if (regionsFn) for (const r of regionsFn()) { if (r.x0 == null) continue; const c = sampleRegion(r, video.videoWidth, video.videoHeight); if (!c) continue; r.ht.push(t); if (!r.cv) r.cv = Array.from({ length: c.length }, () => []); for (let i = 0; i < c.length; i++) r.cv[i].push(c[i]); while (r.ht.length && r.ht[0] < t - 4000) { r.ht.shift(); r.cv.forEach(a => a.shift()); } }
      }
    }
    next();
  };
  next();
}
export function sizeAim() {
  const vw = video.videoWidth || 720, vh = video.videoHeight || 1280;
  const sc = Math.max(innerWidth / vw, innerHeight / vh);
  document.documentElement.style.setProperty('--aim', Math.round(Math.min(vw, vh) * AIM * sc) + 'px');
}
video.addEventListener('loadedmetadata', sizeAim); addEventListener('resize', sizeAim);
