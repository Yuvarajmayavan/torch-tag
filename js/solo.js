// Solo AR: waves of animated robots and drones around you, drawn over the camera. Aim by turning the phone.
import * as THREE from 'three';
import { clone as skClone } from 'three/addons/utils/SkeletonUtils.js';
import * as cam from './cam.js';
import * as hud from './hud.js';
import { W, NADE, arsenal } from './hud.js';
import { loadModel, envFor, quality } from './assets.js';
import { $, settings, store, show, toast, loadingOn } from './ui.js';
import { sfx, vib, humLevel, music } from './audio.js';
import { createFX, makeTextures, TX } from './fx.js';
import { createDecals } from './decals.js';
import { createPacer, createXrClock } from './pace.js';
import { createOrient } from './orient.js';
import { prewarm } from './warm.js';

let R, scene, camera, rig, raf = 0, G = null, F = null, paused = false, grid = null, Q = quality('balanced'), PC = null, warmed = false, hiddenStop = false;
const ORI = createOrient();
let D = null;   // bullet marks on robots, shields and the floor (decals.js)
// WebXR room tracking (ARCore): the phone's position and the real floor come from the AR session, so robots, holes
// and scorch marks stay fixed in the room when you walk. Without it the view turns with the gyro only (player at 0,0,0).
let pausedDrawn = false;   // paused (gyro view): one frame is drawn, then nothing until resume (battery)
let xrRef = 'local';
let XR = null, xrHit = null, xrFloorN = 0, runId = 0, onXrEnd = null;
// AR frame clock + adaptive share of the AR view drawn (WebXR viewport scaling, where the phone supports it): pace.js
let XC = null, vps = '';
const EYEP = new THREE.Vector3(), PP = new THREE.Vector3(), XM = new THREE.Matrix4(), XS = new THREE.Matrix4(), XQ = new THREE.Quaternion(), XU = new THREE.Vector3(), REL = new THREE.Vector3();
export const xrOn = () => !!XR;
export function setXrEndHandler(fn) { onXrEnd = fn; }
const V = THREE.Vector3, tmp = new V(), tmp2 = new V(), tmp3 = new V(), FWD = new V(0, 0, -1), WHITE = new THREE.Color(1, 1, 1), GOLD = new THREE.Color(1, .78, .3), CYAN = new THREE.Color(0x4fd0ff), HOT = new THREE.Color(0xff5a14);
const EYE = 1.5, FLOOR = -EYE;
const MODELS = {}, BOX = {}, POOL = {}, BSPH = {};
const rnd = () => Math.random() - .5;

/* ---------- enemy types (models face +Z, feet at y = 0; numbers measured from the models' meshes and bones) ---------- */
// hits: [x, y, z, radius, zone]  zone 1 = weak spot (high damage), 0 = body, -1 = legs (low damage)
// walk/run: ground speed (m/s at scale 1) at which the walk/run clip's feet don't slide
const QUAD_HITS = [[0, 1.0, .45, .26, 1], [0, 1.02, 0, .62, 0], [.72, .42, .72, .3, -1], [-.72, .42, .72, .3, -1], [.72, .42, -.72, .3, -1], [-.72, .42, -.72, .3, -1]];
const TRILO_HITS = [[0, 2.2, .8, .34, 1], [0, 2.25, .3, .62, 0], [0, 2.25, -.75, .75, 0], [.95, 2.25, -.4, .42, 0], [-.95, 2.25, -.4, .42, 0], [.85, 1.5, -.3, .42, -1], [-.85, 1.5, -.3, .42, -1], [.85, .6, -.1, .38, -1], [-.85, .6, -.1, .38, -1]];
const TYPES = {
  drone:  { model: 'Enemy_EyeDrone', scale: .95, hp: 45, speed: 3.6, range: [5, 9], fire: 2.6, dmg: 5, score: 100, fly: true, eye: 0xff2a40,
            hits: [[0, -.03, .36, .17, 1], [0, 0, -.02, .5, 0]], muzzle: [0, -.03, .46], anim: { idle: 'Idle', move: 'Idle', attack: 'Attack', hit: 'Hit', die: 'BackFlip' } },
  wasp:   { model: 'Enemy_EyeDrone', scale: .55, tint: 0xff5a00, hp: 25, speed: 6.5, kamikaze: true, dmg: 22, score: 150, fly: true, eye: 0xff9a20,
            hits: [[0, 0, 0, .5, 0]], anim: { idle: 'Charging', move: 'Charging' } },
  walker: { model: 'Enemy_QuadShell', scale: 1.05, hp: 110, speed: 1.7, range: [5, 8], fire: 2.4, dmg: 6, score: 150, walk: 1.2, run: 2.4,
            guns: ['GunL', 'GunR'], gunLen: .59, hits: QUAD_HITS, muzzle: [0, 1.1, .8], anim: { idle: 'Idle', move: 'Walk', run: 'Run', charge: 'Charge', attack: 'Attack', hit: 'Hit', die: 'TurnOff' } },
  brute:  { model: 'Enemy_Trilobite', scale: 1.25, hp: 340, speed: 1.1, range: [6.5, 10], fire: 3.2, dmg: 18, score: 400, big: true, walk: 1.0, run: 2.4,
            guns: ['GunL', 'GunR'], gunLen: .68, feet: ['FootL', 'FootR'], hits: TRILO_HITS, muzzle: [0, 2.2, 1.05], anim: { idle: 'Idle', move: 'Walk', run: 'Run', attack: 'AttackAuto', hit: 'Hit', die: 'TurnOff' } },
  titan:  { model: 'Enemy_Trilobite', scale: 3, tint: 0x8a0018, hp: 1800, speed: .75, range: [10, 14], fire: 1.5, dmg: 12, score: 3000, boss: true, big: true, walk: 1.0,
            guns: ['GunL', 'GunR'], gunLen: .68, feet: ['FootL', 'FootR'], hits: TRILO_HITS, muzzle: [0, 2.2, 1.05], anim: { idle: 'Idle', move: 'Walk', attack: 'AttackAuto', hit: 'Hit', die: 'TurnOff' } }
};
// every type gets the same fields in the same order: one object shape, so the per-frame code stays fast (monomorphic)
const TDEF = { model: '', scale: 1, tint: 0, hp: 1, speed: 1, range: null, fire: 0, dmg: 0, score: 0, fly: false, kamikaze: false, big: false, boss: false, eye: 0, walk: 1, run: 0,
  guns: null, gunLen: 0, feet: null, hits: null, muzzle: null, anim: null, top: 0, cy: 0, cz: 0, foot: 0 };
for (const k in TYPES) { const t = {}; for (const f in TDEF) t[f] = f in TYPES[k] ? TYPES[k][f] : TDEF[f]; TYPES[k] = t; }
const ZONE = { 1: 2.2, 0: 1, '-1': .6 };
// match the phone camera: ~66 degrees across the screen in landscape
function baseFov() { const a = innerWidth / innerHeight; return a >= 1 ? 2 * Math.atan(Math.tan(33 * Math.PI / 180) / a) * 180 / Math.PI : 62; }
const zoomFov = z => 2 * Math.atan(Math.tan(baseFov() * Math.PI / 360) / z) * 180 / Math.PI;
const dummy = new THREE.Object3D();

/* ---------- shared materials and geometry ---------- */
const M = {}, GEO = {};
function makeMats() {
  if (M.core) return;
  const add = c => new THREE.SpriteMaterial({ map: TX.glow, color: c, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, toneMapped: false });
  M.glowR = add(0xff3355); M.glowO = add(0xffa020); M.eyeR = add(0xff2a40); M.eyeO = add(0xff9a20); M.nadeL = add(0xff3030);
  M.core = new THREE.MeshBasicMaterial({ color: 0xffffff, toneMapped: false });
  M.trailR = new THREE.MeshBasicMaterial({ color: 0xff2a50, transparent: true, opacity: .75, blending: THREE.AdditiveBlending, depthWrite: false, toneMapped: false });
  M.trailO = new THREE.MeshBasicMaterial({ color: 0xff9020, transparent: true, opacity: .75, blending: THREE.AdditiveBlending, depthWrite: false, toneMapped: false });
  M.shadow = new THREE.MeshBasicMaterial({ map: TX.shadow, transparent: true, depthWrite: false, toneMapped: false });
  M.nade = new THREE.MeshStandardMaterial({ color: 0x3d4a2c, metalness: .4, roughness: .6 });
}
function makeGeo() {
  if (GEO.core) return;
  GEO.core = new THREE.SphereGeometry(.07, 10, 8); GEO.trail = new THREE.CylinderGeometry(.035, 0, 1, 8, 1, true); GEO.trail.rotateX(Math.PI / 2); GEO.trail.translate(0, 0, .5);
  GEO.plane = new THREE.PlaneGeometry(1, 1); GEO.plane.rotateX(-Math.PI / 2); GEO.sph = new THREE.SphereGeometry(1, 28, 18); GEO.nade = new THREE.SphereGeometry(1, 12, 10);
}

/* ---------- enemy plasma bolts (pooled) ---------- */
const BOLTS = [];
function makeBolts() {
  if (BOLTS.length) return;
  for (let i = 0; i < 28; i++) {
    const m = new THREE.Group(), core = new THREE.Mesh(GEO.core, M.core), gl = new THREE.Sprite(M.glowR), tr = new THREE.Mesh(GEO.trail, M.trailR);
    m.add(core, gl, tr);            // in the scene only while flying (fewer objects to update every frame)
    BOLTS.push({ m, core, gl, tr, v: new V(), from: new V(), on: false, big: false, life: 0, dmg: 0 });
  }
}
function takeBolt(big) {
  let b = null; for (const x of BOLTS) if (!x.on) { b = x; break; } if (!b) b = BOLTS[0];
  if (!b.m.parent) scene.add(b.m);
  b.on = true; b.big = big; b.m.visible = true;
  b.core.scale.setScalar(big ? 1.8 : 1); b.gl.material = big ? M.glowO : M.glowR; b.gl.scale.setScalar(big ? 1.1 : .6);
  b.tr.material = big ? M.trailO : M.trailR; b.tr.scale.set(big ? 1.8 : 1, big ? 1.8 : 1, big ? 2.4 : 1.7);
  return b;
}
const dropBolt = b => { b.on = false; if (b.m.parent) scene.remove(b.m); };

/* ---------- light estimation: robots take on the brightness and colour cast of the room the camera sees ---------- */
const LE = { c: null, x: null, t: 0, busy: false, bm: null, k: 1, tint: new THREE.Color(1, 1, 1), sky: new THREE.Color(0xe6efff), hemi: null, key: null, ok: false };
// reading the video back to the CPU is a stall on many phones: shrink it off the main thread (createImageBitmap) and
// only read an 8x8 picture, twice a second
function sampleLight(now) {
  if (now - LE.t < 600 || LE.busy) return; LE.t = now;
  const v = cam.video; if (document.body.classList.contains('nocam') || !v || !(v.readyState >= 2) || !v.videoWidth) { LE.ok = false; return; }
  try {
    if (!LE.c) { LE.c = document.createElement('canvas'); LE.c.width = LE.c.height = 8; LE.x = LE.c.getContext('2d', { willReadFrequently: true }); }
    if (typeof createImageBitmap === 'function' && LE.bm !== false) {
      LE.busy = true;
      createImageBitmap(v, { resizeWidth: 8, resizeHeight: 8, resizeQuality: 'low' }).then(bm => { LE.busy = false; LE.x.drawImage(bm, 0, 0); bm.close && bm.close(); readLight(); }, () => { LE.busy = false; LE.bm = false; });
    } else { LE.x.drawImage(v, 0, 0, 8, 8); readLight(); }
  } catch (e) { LE.ok = false; LE.busy = false; }
}
function readLight() {
  try {
    const d = LE.x.getImageData(0, 0, 8, 8).data; if (!d || d.length < 256) return;
    let r = 0, g = 0, b = 0; for (let i = 0; i < 256; i += 4) { r += d[i]; g += d[i + 1]; b += d[i + 2]; }
    r /= 16320; g /= 16320; b /= 16320; const lum = .2126 * r + .7152 * g + .0722 * b, mx = Math.max(r, g, b, .01);
    if (!(lum >= 0)) return;
    LE.k = Math.max(.6, Math.min(1.4, .45 + lum * 1.1));            // mid-grey picture = 1; dim room -> darker robots, bright -> brighter
    LE.tint.setRGB(.6 + .4 * r / mx, .6 + .4 * g / mx, .6 + .4 * b / mx); LE.ok = true;   // gentle colour cast (warm indoor light, daylight...)
  } catch (e) { LE.ok = false; }
}
function applyLight(dt) {
  if (!LE.hemi) return;
  const k = LE.ok ? LE.k : 1, a = Math.min(1, dt * 1.5);
  LE.hemi.intensity += (.85 * k - LE.hemi.intensity) * a; LE.key.intensity += (1.9 * k - LE.key.intensity) * a;
  tmpC.copy(LE.sky); if (LE.ok) tmpC.multiply(LE.tint); LE.hemi.color.lerp(tmpC, a);
}
const tmpC = new THREE.Color();

/* ---------- setup ---------- */
const EL = {};
async function init3d() {
  makeTextures(); makeGeo(); Q = tuneQ(quality(settings.gfx));
  if (R) { R.setPixelRatio(Q.dpr); F.fx = Q.fx; marksLevel(); resize(); newPacer(); return; }
  for (const id of ['tLeft', 'tWave', 'tScore', 'combo', 'cam', 'dmgdir', 'boss', 'bossf']) EL[id] = $('#' + id);
  GPU = probeGpu(); Q = tuneQ(Q);   // before the context: a small GPU gets no MSAA (it would also be used by the AR layer)
  R = new THREE.WebGLRenderer({ canvas: $('#three'), alpha: true, antialias: Q.aa, powerPreference: 'default' });
  GPU = gpuName(R) || GPU; Q = tuneQ(Q);
  R.setPixelRatio(Q.dpr); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.1; R.autoClear = false;
  R.xr.addEventListener('sessionend', () => { R.setPixelRatio(Q.dpr); resize(); });   // three restores the size from before AR; the phone may have rotated since
  scene = new THREE.Scene(); scene.environment = envFor(R);
  camera = new THREE.PerspectiveCamera(baseFov(), 1, .05, 300); rig = new THREE.Group(); rig.add(camera); scene.add(rig);
  // lighting: sky/ground ambient, a warm key from above and a cool rim light that always comes from behind the robots
  // (fixed to the camera), so their silhouettes pop out of a busy camera picture instead of looking flat
  LE.hemi = new THREE.HemisphereLight(0xe6efff, 0x3a3530, .85); scene.add(LE.hemi);
  const key = LE.key = new THREE.DirectionalLight(0xfff4e6, 1.9); key.position.set(4, 10, 6); scene.add(key);
  const rim = new THREE.DirectionalLight(0x9fd4ff, 1.5); rim.position.set(-2, 5, -12); camera.add(rim); camera.add(rim.target);
  makeMats(); makeBolts();
  F = createFX(scene, FLOOR, { lite: !!Q.weak }); F.fx = Q.fx;   // light mode: smaller pools, less smoke, cheaper debris
  D = createDecals(scene, F, settings.gfx); marksLevel();   // updated, cleared and warmed with F; drawn from scene.onBeforeRender
  G = { flashL: new THREE.PointLight(0xffb060, 0, 40, 1.6) }; if (!Q.weak) scene.add(G.flashL);   // a point light costs every lit pixel, even when off
  if (Q.weak) LE.hemi.intensity *= 1.25;   // Lambert paint has no reflections: a little more fill light
  grid = new THREE.GridHelper(120, 60, 0x2ef2ff, 0x1d3550); grid.position.y = FLOOR; grid.material.transparent = true; grid.material.opacity = .3; scene.add(grid);
  addEventListener('resize', resize); resize(); newPacer();
  document.addEventListener('visibilitychange', onVisibility);
  const lf = +new URLSearchParams(location.search).get('lag'); if (lf >= 0 && /[?&]lag=/.test(location.search)) ORI.lagFixed = lf;   // tuning aid: ?lag=ms
  // drag to turn the view: on the empty screen in Buttons mode, and (via hud.onPad) while dragging on a FIRE button
  // or on either half of the screen in Half-screen mode, which then owns every touch (so no double turn)
  const el = $('#dragzone'); let px = null, py = null;
  el.addEventListener('pointerdown', e => { px = hud.ctlHalf() ? null : e.clientX; py = e.clientY; });
  el.addEventListener('pointermove', e => {
    if (px == null) return;
    pan(e.clientX - px, e.clientY - py); px = e.clientX; py = e.clientY;
  });
  addEventListener('pointerup', () => px = null);
  hud.onPad(pan);
}
function pan(dx, dy) {
  if (document.body.dataset.mode !== 'solo' || !camera || XR) return;
  const k = .0045 * settings.sens * (camera.fov / baseFov());
  if (ORI.ok) rig.rotation.y += dx * k;
  else { look.yaw += dx * k; look.pitch = Math.max(-1.3, Math.min(1.3, look.pitch + dy * k)); }
}
function resize() { pausedDrawn = false; if (!R || (R.xr && R.xr.isPresenting)) return; R.setSize(innerWidth, innerHeight, false); camera.aspect = innerWidth / innerHeight; if (G) G.fovT = zoomFov(G.zoom || 1); camera.updateProjectionMatrix(); const vm = hud.viewmodel(); vm && vm.resize(); }
const look = { yaw: 0, pitch: 0 };
const screenDeg = () => (screen.orientation && screen.orientation.angle) || +window.orientation || 0;
// phone pose -> camera (see orient.js: timestamped readings, interpolation, camera-delay matching, light filtering)
function applyOri(ts, dt) {
  if (!ORI.get(ts, dt, screenDeg(), camera.quaternion)) camera.rotation.set(look.pitch, look.yaw, 0, 'YXZ');
}
// frame pacing + dynamic resolution (pace.js); the renderer follows the pacer's pixel ratio
// phone GPU: small Mali / older Adreno / PowerVR chips draw fewer pixels from the start (the camera picture behind
// the robots hides the difference) instead of stuttering until the pacer catches up
let GPU = '';
// bullet marks: rigid (bone-anchored, no per-frame re-skinning) in light mode and in AR; light mode places them from surface
// samples only (no CPU skinning on a shot)
function marksLevel() { if (D) D.setLevel(settings.gfx, Q.weak ? { rigid: true, exact: 0 } : XR ? { rigid: true, exact: 1 } : null); }
function probeGpu() {
  try {
    const c = document.createElement('canvas'), gl = c.getContext('webgl2') || c.getContext('webgl'); if (!gl || !gl.getParameter) return '';
    const x = gl.getExtension('WEBGL_debug_renderer_info'), n = String((x ? gl.getParameter(x.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER)) || '');
    const l = gl.getExtension('WEBGL_lose_context'); if (l) l.loseContext();
    return n;
  } catch (e) { return ''; }
}
function gpuName(r) { try { const gl = r.getContext(), x = gl.getExtension('WEBGL_debug_renderer_info'); return String(x ? gl.getParameter(x.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER) || ''); } catch (e) { return ''; } }
const weakGpu = () => /[?&]weak\b/.test(location.search) || /Mali-(T|G(31|51|52|57|68|71|72|76|77)\b)|Mali-G\d+\s*MC[1-4]\b|Adreno\D*([2-5]\d\d|6[0-3]\d)\b|PowerVR|IMG |Xclipse 5/i.test(GPU);
function tuneQ(q) {
  const dev = devicePixelRatio || 1;
  if (settings.gfx === 'balanced') q.dpr = Math.min(q.dpr, 1.25);            // 1.25x is sharp enough over the camera picture
  if (GPU && weakGpu()) { q.dpr = Math.min(q.dpr, settings.gfx === 'high' ? 1.25 : 1); q.dprMin = Math.min(q.dprMin, .7); q.fx = Math.min(q.fx, .6); q.weak = true; q.aa = false; }
  q.dprMin = Math.min(q.dprMin, q.dpr, dev);
  return q;
}
function newPacer() {
  PC = createPacer({ cap: Q.fps, minFps: Q.fps >= 60 ? 30 : 24, dprMax: Q.dpr, dprMin: Math.min(Q.dpr, Q.dprMin), onChange: d => { if (R) R.setPixelRatio(d); } });
}
// stop drawing while the tab is hidden (the browser also stops rAF, but this frees the sensors and the camera-frame hook)
function onVisibility() {
  if (XR) return;                              // the AR session pauses and resumes itself
  if (document.hidden) { if (raf) { cancelAnimationFrame(raf); raf = 0; hiddenStop = true; } ORI.stop(); }
  else if (hiddenStop) { hiddenStop = false; if (G && !G.over && document.body.dataset.mode === 'solo') { ORI.start(); ORI.reset(); PC.reset(performance.now()); raf = requestAnimationFrame(frame); } }
}
// the camera picture is shown ~50-120 ms after it was taken; tell orient.js so the 3D view can be held back to match
let vfcOn = false;
function watchVideo() {
  const v = cam.video; if (vfcOn || !v || typeof v.requestVideoFrameCallback !== 'function') return; vfcOn = true;
  const cb = (now, m) => {
    if (m && m.captureTime > 0 && m.expectedDisplayTime > 0) ORI.videoLatency(Math.min(120, m.expectedDisplayTime - m.captureTime));
    if (vfcOn) v.requestVideoFrameCallback(cb);
  };
  v.requestVideoFrameCallback(cb);
}
export function recenter() { if (XR) { toast('Room tracking on · walk around freely'); return; } applyOri(performance.now(), 1); tmp.copy(FWD).applyQuaternion(camera.quaternion); rig.rotation.y = -Math.atan2(-tmp.x, -tmp.z); toast('View centred'); }
const camYaw = () => { camera.getWorldDirection(tmp); return Math.atan2(-tmp.x, -tmp.z); };
function panOf(p) { camera.getWorldDirection(tmp2); const x = p.x - EYEP.x, z = p.z - EYEP.z, rx = -tmp2.z, rz = tmp2.x, l = Math.hypot(rx, rz) || 1, pl = Math.hypot(x, p.y - EYEP.y, z) || 1; return (x * rx + z * rz) / l / pl; }
function shake() { document.body.classList.remove('shake'); void document.body.offsetWidth; document.body.classList.add('shake'); }

/* ---------- enemy bodies: built once per type, reused after death (no model cloning mid-fight) ---------- */
function body(type) {
  const pool = poolOf(type);
  return pool.length ? pool.pop() : build(type);
}
function build(type) {
  const T = TYPES[type], src = MODELS[T.model], g = new THREE.Group(), model = skClone(src.scene); g.add(model);
  const b = { g, model, mats: [], actions: {}, mixer: new THREE.AnimationMixer(model), guns: [], feet: [], eye: null, eyeS: 0 };
  model.traverse(o => {
    if (!o.isMesh) return;
    if (Q.weak && o.material.isMeshStandardMaterial) {   // small GPU: same colours and glow, much cheaper lighting per pixel
      const m = o.material; o.material = new THREE.MeshLambertMaterial({ map: m.map, color: m.color, emissive: m.emissive, emissiveMap: m.emissiveMap, emissiveIntensity: m.emissiveIntensity, transparent: m.transparent, opacity: m.opacity, alphaTest: m.alphaTest, side: m.side, vertexColors: m.vertexColors });
    } else { o.material = o.material.clone(); o.material.envMapIntensity = .9; }
    if (T.tint) { o.material.emissive = new THREE.Color(T.tint); o.material.emissiveIntensity = .55; }
    b.mats.push({ m: o.material, em: o.material.emissive.clone(), ei: o.material.emissiveIntensity });
  });
  src.animations.forEach(c => b.actions[c.name] = b.mixer.clipAction(c));
  // muzzle sockets on the real gun bones: shots and flashes come out of the actual barrels, left and right
  if (T.guns) for (const n of T.guns) { const bone = model.getObjectByName(n); if (bone) { const s = new THREE.Object3D(); s.position.set(0, T.gunLen, 0); bone.add(s); b.guns.push(s); } }
  if (T.feet) for (const n of T.feet) { const bone = model.getObjectByName(n); if (bone) b.feet.push({ bone, down: true }); }
  if (T.eye) {   // glowing eye that follows the drone's body bone
    const bone = model.getObjectByName('Body') || model, s = new THREE.Sprite(T.eye === 0xff2a40 ? M.eyeR : M.eyeO);
    s.position.set(0, -.03, .42); b.eyeS = .32; s.scale.setScalar(b.eyeS); bone.add(s); b.eye = s;
  }
  b.sh = new THREE.Mesh(GEO.plane, M.shadow.clone()); b.sh.renderOrder = -1;
  // skinned bounding spheres now (bind pose, with room for the animations), not on the first frame the robot is drawn
  // (the same for every body of a type: worked out once, copied after — it skins every vertex, the slowest part of a build)
  model.updateMatrixWorld(true);
  const bs = BSPH[type] || (BSPH[type] = []); let si = 0;
  model.traverse(o => { if (!o.isSkinnedMesh) return; if (!bs[si]) { o.computeBoundingSphere(); o.boundingSphere.radius *= 1.2; bs[si] = o.boundingSphere.clone(); } else o.boundingSphere = bs[si].clone(); si++; });
  // play every clip once so the mixer's property bindings exist before the fight
  for (const k in b.actions) b.actions[k].play();
  b.mixer.update(1 / 60); b.mixer.stopAllAction();
  return b;
}
// shield bubble: one per body, kept with it (a disposed material frees its shader, and the next shield would compile it again)
function shieldMesh(b) {
  if (!b.shieldM) b.shieldM = new THREE.Mesh(GEO.sph, new THREE.MeshBasicMaterial({ map: TX.hex, color: 0x3aa8ff, transparent: true, opacity: .3, blending: THREE.AdditiveBlending, depthWrite: false, side: Q.weak ? THREE.FrontSide : THREE.DoubleSide, toneMapped: false }));
  return b.shieldM;
}
function dropShield(e) { if (e.shield) { e.g.remove(e.shield.m); e.shield = null; } }
// robot bodies to have ready before the first wave, and how many of each to keep built for the next one
const PREBUILD = { drone: 3, wasp: 3, walker: 4, brute: 2, titan: 1 };
function poolOf(type) { return POOL[type] || (POOL[type] = []); }
// between waves: build at most one missing body per frame for the wave that is coming (no long frame at spawn time)
function topUp() {
  if (!G.need) return;
  for (const t in G.need) if (poolOf(t).length < G.need[t]) { poolOf(t).push(build(t)); return; }
  G.need = null;
}
// during a wave: a body for a robot still queued (or the titan's wasps) whose pool is empty, built a few frames before its
// spawn instead of in the spawn frame (one every 8th frame, never in a frame that spawns)
let buildF = 0;
function preBuild() {
  if ((++buildF & 7) !== 0 || G.spawnT < .15) return;
  for (let i = 0; i < G.queue.length && i < 3; i++) { const t = G.queue[i]; if (!poolOf(t).length) { poolOf(t).push(build(t)); return; } }
  if (bossOn && poolOf('wasp').length < 2) poolOf('wasp').push(build('wasp'));
}
let bossOn = false;
function needFor(list) {
  const n = {}; for (const t of list) n[t] = Math.min(10, (n[t] || 0) + 1);
  return n;
}
function release(e) {
  if (e.released) return; e.released = true;           // an enemy can sit in both lists for one frame after a kill
  scene.remove(e.g, e.sh); D.clearFor(e.model);
  dropShield(e);
  const pool = poolOf(e.type); if (pool.length < 12) pool.push(e.b);
}
function resetBody(b) {
  b.mixer.stopAllAction();
  b.model.position.set(0, 0, 0); b.model.rotation.set(0, 0, 0); b.model.scale.setScalar(.01); b.g.quaternion.identity();
  for (const o of b.mats) { o.m.emissive.copy(o.em); o.m.emissiveIntensity = o.ei; }
  if (b.eye) b.eye.scale.setScalar(b.eyeS);
}

/* ---------- enemies ---------- */
function spawn(type, yaw, dist) {
  const T = TYPES[type], b = body(type); resetBody(b);
  const e = { type, T, b, g: b.g, model: b.model, mixer: b.mixer, actions: b.actions, mats: b.mats, sh: b.sh, guns: b.guns, feet: b.feet, eye: b.eye,
    hp: T.hp * (1 + (G.wave - 1) * .06), fireT: T.fire * (.6 + Math.random() * .8), ph: Math.random() * 9, alive: true, flash: 0, hitT: -9,
    base: null, once: null, dieA: null, fl: 0, flv: 0, flz: 0, vx: 0, vz: 0, px: 0, pz: 0, lat: 0, strafe: 0, strafeT: 1 + Math.random() * 2, gi: 0, shots: 0, shotAt: 0, aim: new V(), emOn: true, sparkT: 0, animDt: 0, animSkip: 0, hpShow: 0, hpLag: 0, lagT: 0, zapT: 1, punch: 0, flashC: WHITE };
  e.max = e.hp; e.t0 = e.ph; e.hpShow = e.hpLag = e.hp;
  baseAnim(e, 'idle');
  const y = T.fly ? -.4 + Math.random() * 2.4 : FLOOR;
  const g = e.g; g.position.set(PP.x - Math.sin(yaw) * dist, y, PP.z - Math.cos(yaw) * dist); e.baseY = y; e.dir = Math.random() < .5 ? 1 : -1; e.px = g.position.x; e.pz = g.position.z;
  e.sh.scale.setScalar(.01); e.sh.position.set(g.position.x, FLOOR + .012, g.position.z);
  e.spawnT = 0; dummy.position.copy(g.position); dummy.lookAt(PP.x, T.fly ? EYEP.y : y, PP.z); g.quaternion.copy(dummy.quaternion);
  // warp-in: light column from the floor, ground ring, flash and sparks while the robot materialises
  const cy = T.fly ? y : FLOOR + T.cy;
  tmp.set(g.position.x, FLOOR, g.position.z);
  F.beam.emit(tmp, (T.fly ? .7 : T.big ? 1.5 : 1.1) * T.scale, Math.max(3, (T.fly ? y - FLOOR : T.top) + 2), T.boss ? 0xff6040 : 0x5fd8ff, T.boss ? 1.4 : .8);
  tmp.y = FLOOR + .03; F.ring.emit(tmp, (T.big ? 4 : 2.6) * T.scale, { life: .6, grow: 1, c: T.boss ? 0xff6040 : 0x5fd8ff, a0: .8 });
  tmp.set(g.position.x, cy, g.position.z);
  F.glow.emit(tmp, { life: .5, s0: .5, s1: 3.5 * T.scale, c: 0x5fd8ff }); F.spark.emit(tmp, 18, 5, 3, { color: 0x9fe8ff, life: .5 });
  sfx.spawn(panOf(tmp), Math.max(.3, 1 - dist / 30));
  if (T.boss) addShield(e, 600);
  else if (!T.kamikaze && G.wave >= 3 && Math.random() < .25 + G.wave * .02) addShield(e);
  scene.add(g, e.sh); G.enemies.push(e);
  if (T.boss) { bossOn = true; EL.boss.classList.add('on'); sfx.wave(); shake(); vib([60, 40, 120]); hud.banner('TITAN INCOMING', 'Break its shield, then aim for the head', 2400, 'warn'); }
  return e;
}
function addShield(e, hp) {
  const b = BOX[e.T.model], size = b.getSize(tmp3), m = shieldMesh(e.b);
  m.scale.setScalar(Math.max(size.x, size.y, size.z) * .62 * e.T.scale); b.getCenter(m.position).multiplyScalar(e.T.scale); m.rotation.set(0, 0, 0);
  e.g.add(m); e.shield = { m, hp: hp || e.max * .6, max: hp || e.max * .6, flash: 0 };
}
// looping base animation (idle / walk / run) with a smooth cross-fade
function baseAnim(e, key) {
  const a = e.actions[e.T.anim[key]]; if (!a || e.base === a || e.once) return;
  a.reset(); a.setLoop(THREE.LoopRepeat, Infinity); a.setEffectiveWeight(1); a.fadeIn(.3).play();
  if (e.base) e.base.fadeOut(.3);
  e.base = a;
}
// one-shot animation (charge / attack / hit / die) layered over the base, then the base fades back in
function onceAnim(e, key) {
  const a = e.actions[e.T.anim[key]]; if (!a) return 0;
  if (e.once && e.once.a !== a) e.once.a.fadeOut(.08);
  a.reset(); a.setLoop(THREE.LoopOnce, 1); a.clampWhenFinished = true; a.setEffectiveWeight(1); a.fadeIn(.08).play();
  const dur = Math.max(.2, a.getClip().duration);
  if (e.base) e.base.fadeOut(.1);
  if (key === 'die') { e.once = null; e.dieA = a; return dur; }
  e.once = { a, until: e.ph + dur * .85 };
  return dur;
}
function endOnce(e) {
  e.once.a.fadeOut(.2); e.once = null;
  if (e.base) { e.base.enabled = true; e.base.setEffectiveWeight(1); e.base.fadeIn(.2); }
}

/* ---------- loading-time warm-up: no shader compiles, texture uploads or model clones during the fight ---------- */
const idle = () => new Promise(r => setTimeout(r, 0));
function loadMsg(p, msg) { if (!loadingOn()) return; const b = $('#ldBar'), t = $('#ldPct'), m = $('#ldMsg'); b && b.style.setProperty('--p', p); if (t) t.textContent = Math.round(p * 100) + '%'; if (m && msg) m.textContent = msg; }
async function warmUp(vm) {
  // 1) robot bodies, built ahead, a few per task (skeleton clone + material copies is the slowest thing a spawn can do)
  let n = 0; const total = Object.values(PREBUILD).reduce((a, b) => a + b, 0);
  for (const t in PREBUILD) while (poolOf(t).length < PREBUILD[t]) { poolOf(t).push(build(t)); loadMsg(.85 + .06 * ++n / total, 'Building robots'); await idle(); }
  if (warmed) return; warmed = true;
  // 2) one of everything in front of the camera: compile every shader, upload every texture
  const hold = new THREE.Group(); scene.add(hold); let i = 0;
  for (const t in PREBUILD) { const b = poolOf(t)[0]; resetBody(b); b.model.scale.setScalar(TYPES[t].scale); b.g.position.set((i++ - 2) * 2.5, FLOOR, -9); b.sh.position.set(b.g.position.x, FLOOR + .01, -9); hold.add(b.g, b.sh); const m = shieldMesh(b); m.scale.setScalar(1.5); m.position.set(0, 1, 0); b.g.add(m); }
  for (const t in PREBUILD) D.prepare(poolOf(t)[0].model);   // skinning tables for exact bullet-hole placement
  const bolt = takeBolt(false), bolt2 = takeBolt(true); bolt.m.position.set(0, 0, -5); bolt2.m.position.set(1, 0, -5);
  const nade = nadeObj(); nade.m.position.set(-1, 0, -4); scene.add(nade.m);
  const jobs = [{ scene, camera }];
  if (vm) {
    jobs.push({ scene: vm.scene, camera: vm.cam });
    try { const { buildGun } = await import('./gun3d.js'); for (const w of hud.ORDER) jobs.push({ scene: await buildGun(w), camera: vm.cam, target: vm.scene }); } catch (e) { }
  }
  const st = await prewarm(R, jobs, p => loadMsg(.91 + .07 * p, 'Preparing graphics'));
  // 3) draw it all once (first-draw setup: buffers, skinning textures, uniforms), then clear it away
  F.warm(true); scene.updateMatrixWorld(true);
  R.clear(); R.render(scene, camera); if (vm) { R.clearDepth(); R.render(vm.scene, vm.cam); } R.clear();
  F.warm(false); F.clear();
  for (const t in PREBUILD) { const b = poolOf(t)[0]; b.g.remove(b.shieldM); hold.remove(b.g, b.sh); }
  scene.remove(hold, nade.m); dropBolt(bolt); dropBolt(bolt2);
  if (/[?&]perf\b/.test(location.search)) console.log('[perf] warm-up', st);
}

/* ---------- game ---------- */
export async function startSolo(mode, xrp = null) {
  const run = ++runId, stale = () => run !== runId;    // leaving during loading cancels this start (no hidden game left running)
  document.body.dataset.mode = 'solo'; show('play'); music.play('calm');
  let xs = xrp ? await xrp : null;
  if (stale()) { if (xs) xs.end().catch(() => { }); return; }
  if (!xs && typeof DeviceOrientationEvent !== 'undefined' && DeviceOrientationEvent.requestPermission) { try { await DeviceOrientationEvent.requestPermission(); } catch (e) { } }
  let [ok] = await Promise.all([xs ? true : cam.start(false), ...['Enemy_EyeDrone', 'Enemy_QuadShell', 'Enemy_Trilobite'].map(async n => { MODELS[n] = await loadModel(n); BOX[n] = BOX[n] || new THREE.Box3().setFromObject(MODELS[n].scene); })]);
  if (stale()) { if (xs) xs.end().catch(() => { }); return; }
  for (const T of Object.values(TYPES)) { const b = BOX[T.model]; T.top = b.max.y * T.scale; T.cy = (b.min.y + b.max.y) / 2 * T.scale; T.cz = (b.min.z + b.max.z) / 2 * T.scale; T.foot = Math.max(b.max.x - b.min.x, b.max.z - b.min.z) * T.scale; }
  document.body.classList.toggle('nocam', !ok);
  await init3d(); grid.visible = !ok;
  clearScene();
  Object.assign(G, { mode, wave: 0, hp: 100, score: 0, kills: 0, shots: 0, hits: 0, combo: 1, comboT: 0, enemies: [], dying: [], nades: [], queue: [], state: 'break', breakUntil: performance.now() + 2500, spawnT: 0, over: false, dirs: [], slowT: 0, need: null, next: null });
  paused = false; $('#pause').classList.remove('on');
  hud.initHud({
    shared: true,
    nades: mode === 'training' ? 99 : 2, meds: mode === 'training' ? 0 : 1,
    canAct: () => !paused && !G.over, canHeal: () => G.hp < 100,
    onFire: w => shoot(w), onCook: () => throwNade(), onNade: () => { const n = G.nades.shift(); if (n) { scene.remove(n.m); n.on = false; explode(NADEP.copy(n.m.position), 1.4, true); } },
    onMed: () => { G.hp = Math.min(100, G.hp + 50); hud.setHp(G.hp); }, onScope: on => { G.zoom = on ? (arsenal.cur === 'sniper' ? 3.5 : 1.35) : 1; G.fovT = zoomFov(G.zoom); },
    onSwap: () => { G.zoom = 1; G.fovT = baseFov(); }
  });
  const vm = await hud.viewmodelReady(); if (vm) { vm.scene.environment = scene.environment; vm.setLight && vm.setLight(!!Q.weak || settings.gfx === 'saver'); vm.resize(); }
  if (stale()) { if (xs) xs.end().catch(() => { }); return; }
  await warmUp(vm);
  if (stale()) { if (xs) xs.end().catch(() => { }); return; }
  // room tracking: hand the renderer to the AR session (after warm-up: drawing outside an XR frame is not allowed)
  if (xs && !(await enterXR(xs))) {
    xs = null; if (stale()) return;
    ok = await cam.start(false); if (stale()) return;              // AR refused: play with the gyro and the camera instead
    document.body.classList.toggle('nocam', !ok); grid.visible = !ok;
  }
  G.breakUntil = performance.now() + 2500;
  G.zoom = 1; G.fovT = baseFov(); hud.setHp(100); EL.tScore.textContent = '0'; hud.banner('', '', 1);
  cancelAnimationFrame(raf); raf = 0; hiddenStop = false;
  if (XR) { XC.reset(performance.now()); R.setAnimationLoop(frame); setTimeout(() => XR && hud.notify('ROOM TRACKING ON · AIM AT THE FLOOR ONCE', 'ok', 3500), 900); }
  else {
    ORI.start(); ORI.reset(); watchVideo();
    setTimeout(() => { if (ORI.ok && !stale()) recenter(); }, 600);
    PC.reset(performance.now()); raf = requestAnimationFrame(frame);
  }
  if (!PH && (settings.fps || /[?&]perf\b/.test(location.search))) perfHud();
  hud.outerTick(); hud.zoneHint();
}
// AR session -> renderer. Floor: 'local-floor' when the phone knows it, refined by hit tests on the real floor.
async function enterXR(xs) {
  try {
    let type = 'local-floor';
    try { await xs.requestReferenceSpace('local-floor'); } catch (e) { type = 'local'; await xs.requestReferenceSpace('local'); }   // probe first: a failing setSession leaves three half set up
    R.xr.enabled = true; R.xr.setReferenceSpaceType(type); xrRef = type;
    R.xr.cameraAutoUpdate = false;      // xrPose updates the AR camera once per frame; render must not undo the fixes below
    // AR draws at the phone's full native resolution by default (2392x1080 on a CMF Phone 2 Pro): 4-6x the pixels of the
    // gyro view, which held a Mali-G615 at ~15 fps. Draw the 3D layer at about the same pixel density as the gyro view
    // instead (the camera picture underneath stays full resolution, ARCore draws it).
    const css = { saver: .9, balanced: Q.weak ? 1 : 1.25, high: Q.weak ? 1.4 : 1.75 }[settings.gfx] || 1.1;
    R.xr.setFramebufferScaleFactor(Math.max(.35, Math.min(1, css / (devicePixelRatio || 1))));
    await R.xr.setSession(xs);
    XR = xs; xrFloorN = 0; xrHit = null; marksLevel();
    // the GPU can't keep the camera's 30 Hz: draw a smaller part of the AR view's pixels (the phone scales it up), step by step
    const fix = +(new URLSearchParams(location.search).get('xrscale') || 0);   // tuning aid: ?xrscale=0.7 (fixed)
    XC = createXrClock({ max: fix > .2 && fix <= 1 ? fix : 1, min: Q.weak ? .6 : .72, adapt: !(fix > .2) });
    vps = '';
    const bl = R.xr.getBaseLayer && R.xr.getBaseLayer();
    if (bl && typeof bl.getViewport === 'function' && !bl.ttScaled) {
      const gv = bl.getViewport.bind(bl); bl.ttScaled = true;
      bl.getViewport = v => {
        if (!vps) { vps = v && typeof v.requestViewportScale === 'function' ? 'on' : 'n/a'; if (vps === 'n/a' && XC) XC.adapt = false; }
        if (vps === 'on' && XC) v.requestViewportScale(XC.scale);
        return gv(v);
      };
    }
    rig.rotation.set(0, 0, 0); rig.position.set(0, type === 'local-floor' ? FLOOR : 0, 0); rig.updateMatrixWorld(true);
    xs.addEventListener('end', onXrSessionEnd);
    if (xs.requestHitTestSource) xs.requestReferenceSpace('viewer').then(v => xs.requestHitTestSource({ space: v })).then(h => { if (XR === xs) xrHit = h; else if (h) h.cancel(); }).catch(() => { });
    document.documentElement.classList.add('xr'); document.body.classList.add('xr');
    return true;
  } catch (e) {
    console.warn('AR start failed', e);
    try { R.xr.enabled = false; R.xr.cameraAutoUpdate = true; } catch (x) { }
    XR = null; try { await xs.end(); } catch (x) { }
    R.setPixelRatio(Q.dpr); resize(); PC.reset(performance.now());   // setSession may have left the AR framebuffer size behind
    return false;
  }
}
function onXrSessionEnd() {          // ended by the phone (back button, tracking lost for good): leave the game cleanly
  if (!XR) return;
  exitXR(false);
  if (G && !G.over && document.body.dataset.mode === 'solo') { stopSolo(); onXrEnd && onXrEnd(); }
}
function exitXR(end = true) {
  const s = XR; XR = null; XC = null; marksLevel();
  if (R) R.setAnimationLoop(null);
  if (xrHit) { try { xrHit.cancel(); } catch (e) { } xrHit = null; }
  if (s) { s.removeEventListener('end', onXrSessionEnd); if (end) s.end().catch(() => { }).finally(() => { if (!XR && R) R.setAnimationLoop(null); }); }   // three restarts an empty loop on 'end'
  if (R) { R.xr.enabled = false; R.xr.cameraAutoUpdate = true; }
  if (rig) { rig.position.set(0, 0, 0); rig.rotation.set(0, 0, 0); }
  if (camera) { camera.position.set(0, 0, 0); camera.quaternion.identity(); camera.scale.set(1, 1, 1); camera.fov = baseFov(); camera.updateProjectionMatrix(); }
  EYEP.set(0, 0, 0); PP.set(0, 0, 0);
  document.documentElement.classList.remove('xr'); document.body.classList.remove('xr');
  const vm = hud.viewmodel(); if (vm && vm.scene) { vm.scene.matrixAutoUpdate = true; vm.scene.matrix.identity(); vm.scene.matrixWorldNeedsUpdate = true; }
  camScale = '';
}
// each AR frame: phone pose -> camera, player position, and the real floor height from a hit test straight ahead
function xrPose() {
  rig.updateMatrixWorld();
  R.xr.updateCamera(camera);
  const fr = xrHit && R.xr.getFrame(), ref = fr && R.xr.getReferenceSpace();
  const res = fr && ref ? fr.getHitTestResults(xrHit) : null, pose = res && res.length ? res[0].getPose(ref) : null;
  if (pose) {
    const o = pose.transform.orientation, y = pose.transform.position.y, h = camera.position.y - y;
    XQ.set(o.x, o.y, o.z, o.w); XU.set(0, 1, 0).applyQuaternion(XQ);
    const want = FLOOR - y, y0 = rig.position.y;
    // flat, far enough below the phone to be the floor, and (when the phone already knows the floor) close to it: not a table or bed
    if (XU.y >= .92 && h >= .95 && h <= 2.4 && !(xrRef === 'local-floor' && Math.abs(want - y0) > .35)) {
      rig.position.y = xrFloorN++ ? y0 + (want - y0) * .04 : want;
      if (rig.position.y !== y0) { rig.updateMatrixWorld(); R.xr.updateCamera(camera); }
    }
  }
  // three r160 never updates the AR camera's projectionMatrixInverse (single-view) and copies the stale one to ours,
  // which threw the muzzle flash and tracers ~75 px off the gun barrel
  camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();
  camera.getWorldPosition(EYEP); PP.set(EYEP.x, 0, EYEP.z);
}
// damage numbers ride on the robot that was hit (stay on it while it moves or you turn), then fade
const FT = [];
let ftTok = 0;
function worldText(obj, p, text, cls) {
  const d = hud.floatText(-999, -999, text, cls); if (!d) return;
  let f = FT.find(x => !x.on); if (!f) { if (FT.length >= 12) return; f = { on: false, p: new V(), d: null, o: null, tok: 0, until: 0 }; FT.push(f); }
  f.on = true; f.d = d; f.o = obj; f.vis = true; f.x = f.y = -1e9; f.tok = d._tok = ++ftTok; f.until = performance.now() + 800;
  obj.updateMatrixWorld(); f.p.copy(p); obj.worldToLocal(f.p);
  placeText(f);
}
function placeText(f) {
  const q = tmp3.copy(f.p); f.o.localToWorld(q); q.project(camera);
  const vis = q.z <= 1; if (vis !== f.vis) { f.vis = vis; f.d.style.visibility = vis ? '' : 'hidden'; } if (!vis) return;
  const x = ((q.x + 1) / 2 * innerWidth) | 0, y = ((1 - q.y) / 2 * innerHeight) | 0; if (x !== f.x || y !== f.y) { f.x = x; f.y = y; f.d.style.translate = `${x}px ${y}px`; }
}
function updateTexts(now) {
  for (const f of FT) { if (!f.on) continue; if (now > f.until || f.d._tok !== f.tok) { f.on = false; f.d = f.o = null; continue; } placeText(f); }
}
export function stopSolo() { if (PH) { PH.remove(); PH = null; } runId++; exitXR(); for (const f of FT) f.on = false; hud.stopGun(); humLevel(0); sfx.heartbeat(false); cancelAnimationFrame(raf); raf = 0; ORI.stop(); vfcOn = false; if (G) { clearScene(); G.over = true; } hud.cancelActions(); EL.boss && EL.boss.classList.remove('on'); }
export function setPaused(p) {
  paused = p; $('#pause').classList.toggle('on', p); if (p) humLevel(0);
  if (p) music.stop(.5); else if (G && !G.over) music.play(G.state === 'fight' ? 'combat' : 'calm');
  if (p && G) { $('#pKind').textContent = 'SOLO'; $('#pTitle').textContent = 'PAUSED'; $('#pSub').textContent = (G.mode === 'training' ? 'TRAINING' : 'SURVIVAL') + ' · WAVE ' + Math.max(1, G.wave) + ' · SCORE ' + commas(G.score); } if (!p && PC) PC.reset(performance.now()); }
export const isPaused = () => paused;
function clearScene() {
  bossOn = false;
  if (!G || !G.enemies) return;
  for (const e of G.enemies) release(e);
  for (const e of G.dying) release(e);
  for (const b of BOLTS) dropBolt(b);
  for (const n of G.nades) { scene.remove(n.m); n.on = false; }
  G.enemies.length = 0; G.dying.length = 0; G.nades.length = 0;
  F && F.clear();
}
function waveList(n) {
  if (G.mode === 'training') return Array.from({ length: 6 }, (_, i) => i % 3 === 2 ? 'walker' : 'drone');
  const L = [], total = 3 + Math.floor(n * 1.9);
  for (let i = 0; i < total; i++) {
    const r = Math.random();
    if (n >= 3 && r < .12 + n * .01) L.push('brute');
    else if (n >= 2 && r < .36) L.push('wasp');
    else if (r < .68) L.push('walker');
    else L.push('drone');
  }
  if (n % 5 === 0) L.splice(2, 0, 'titan');
  return L;
}
function nextWave() {
  G.wave++; G.queue = G.next || waveList(G.wave); G.next = null; G.need = null; G.state = 'fight'; G.spawnT = 0; G.baseYaw = camYaw();
  G.spread = G.mode === 'training' ? .7 : [0, .7, 1.2, 1.9, 1.9][G.wave] || Math.PI;
  sfx.wave(); music.play('combat'); hud.banner('WAVE ' + G.wave, G.mode === 'training' ? 'Targets don\'t shoot back' : (G.wave % 5 === 0 ? 'Boss wave' : G.queue.length + ' hostiles'), 2000);
}
let camScale = '', leftTxt = '', waveTxt = '';
function frame(ts) {
  if (!XR) raf = requestAnimationFrame(frame);
  const now = performance.now(); if (!(ts > 0)) ts = now;
  let dt;
  if (XR) { dt = XC.tick(ts, now); xrPose(); }   // AR: every frame the session gives us; even step in whole camera frames (pace.js)
  else { if (!PC.tick(ts)) return; dt = PC.dt; if (paused) { if (pausedDrawn) return; pausedDrawn = true; } else pausedDrawn = false; }   // steady frame rate: draw on every Nth screen refresh only; even, clamped step
  const rdt = dt;
  if (now < G.slowT) dt *= .3;                 // brief hit-stop on kills: sells the impact
  if (!XR) applyOri(ts, rdt); hud.tick(); sampleLight(now); applyLight(dt);   // HUD (auto-fire, reload, crosshair) steps with the game frame
  if (!paused && !G.over) update(dt, now);
  if (!paused) F.update(dt);
  if (!XR && (Math.abs(G.fovT - camera.fov) > .001 || camScale === '')) {
    camera.fov += (G.fovT - camera.fov) * Math.min(1, dt * 12); camera.updateProjectionMatrix();
    const cs = `scale(${(Math.tan(baseFov() * Math.PI / 360) / Math.tan(camera.fov * Math.PI / 360)).toFixed(3)})`;
    if (cs !== camScale) { camScale = cs; EL.cam.style.transform = cs; }
  }
  hud.tick();
  R.clear(); R.render(scene, camera);
  const vm = hud.viewmodel(); if (vm && !scopedNow() && vm.update()) { R.clearDepth(); if (XR) drawGunXR(vm); else R.render(vm.scene, vm.cam); }
  overlays(now, rdt); updateTexts(now);
  if (PH) perfTick(now, performance.now() - now);
}
// AR: the gun scene is placed in front of the AR camera (same spot on screen as in the normal view, scaled for the AR lens)
function drawGunXR(vm) {
  vm.cam.updateMatrixWorld();
  const a = vm.cam.projectionMatrix.elements, b = camera.projectionMatrix.elements;
  XS.makeScale(3 * a[0] / (b[0] || 1), 3 * a[5] / (b[5] || 1), 3);   // x3 about the eye: same picture, but past the AR near plane (5 cm)
  XM.copy(vm.cam.matrixWorld).invert().premultiply(XS).premultiply(camera.matrixWorld);
  vm.scene.matrixAutoUpdate = false; vm.scene.matrix.copy(XM); vm.scene.matrixWorldNeedsUpdate = true;
  R.render(vm.scene, camera);
}
let scopedC = false, scopedF = 0;
function scopedNow() { if (++scopedF % 6 === 1) scopedC = document.body.classList.contains('scoped'); return scopedC; }   // class read: not every frame
// ?perf: small live readout (fps, JS ms per frame, resolution, draw calls, triangles)
let PH = null, phT = 0, phN = 0, phW = 0, phMax = 0;
function perfHud() { PH = document.createElement('div'); PH.style.cssText = 'position:fixed;left:6px;top:6px;z-index:99;font:11px/1.3 monospace;color:#0f0;background:#000a;padding:3px 6px;pointer-events:none;white-space:pre'; document.body.appendChild(PH); R.info.autoReset = false; }
let phD = 0, phF = 0;
function perfTick(now, w) {
  phN++; phW += w; phMax = Math.max(phMax, w);
  if (now - phT < 500) return;
  const i = R.info.render, sec = (now - phT) / 1000, fps = (phN / sec).toFixed(0);
  // AR: the camera's rate, frames we missed (since the last readout and in total), frame gap, share of the view drawn
  const line1 = XR && XC ? `${fps} fps of ${XC.hz.toFixed(0)} Hz camera  missed ${XC.dropped - phD}/${Math.round((XC.frames - phF + XC.dropped - phD))} (total ${XC.dropped}, worst ${XC.worst})  gap ${XC.ms.toFixed(1)} ms`
    : `${fps} fps (${PC.fps.toFixed(0)} target, ${PC.hz.toFixed(0)} Hz)`;
  const res = XR && XC ? `AR view ${(XC.scale * 100).toFixed(0)}%${vps === 'on' ? '' : ' (fixed: ' + (vps || '?') + ')'}` : `dpr ${R.getPixelRatio().toFixed(2)}`;
  PH.textContent = `${line1}\njs ${(phW / phN).toFixed(1)}/${phMax.toFixed(1)} ms  ${res}  calls ${Math.round(i.calls / phN)}  tris ${Math.round(i.triangles / phN)}  progs ${R.info.programs ? R.info.programs.length : 0}\n` +
    `${XR ? 'AR room tracking' : 'gyro ' + ORI.source + ' ' + ORI.hz.toFixed(0) + ' Hz  lag ' + ORI.lag.toFixed(0) + ' ms'}  robots ${G ? G.enemies.length : 0}  marks ${D ? D.live : 0}\n${GPU.slice(0, 40)}${Q.weak ? ' (light mode)' : ''}`;
  if (XC) { phD = XC.dropped; phF = XC.frames; }
  R.info.reset(); phT = now; phN = 0; phW = 0; phMax = 0;
}
// keep only the items for which keep() is true, in place (no new array each frame)
function compact(arr, keep) { let j = 0; for (let i = 0; i < arr.length; i++) if (keep(arr[i])) arr[j++] = arr[i]; arr.length = j; }
// sweep tests made once (no new closures every frame)
const keepEnemy = e => e.alive || (!e.dyingSet && (release(e), false)), keepDying = e => !e.done;
let dirNow = 0; const keepDir = d => dirNow - d.t < 900;
// what the camera looks at this frame: off-screen robots animate at a lower rate (nobody sees their legs)
const CF = new V(); let viewCos = .3;
function update(dt, now) {
  if (G.state === 'break') {
    if (!G.next) { G.next = waveList(G.wave + 1); G.need = needFor(G.next); }   // build the next wave's robots ahead, one per frame
    else if ((++buildF & 1) === 0) topUp();   // every 2nd frame (was: only when dt < .03, i.e. never at AR's 30 Hz)
    if (now > G.breakUntil) nextWave();
  }
  camera.getWorldDirection(CF);
  viewCos = Math.cos(Math.min(1.45, Math.atan(Math.tan(camera.fov * Math.PI / 360) * Math.hypot(1, camera.aspect)) + .35));
  if (G.state === 'fight') {
    G.spawnT -= dt; preBuild();
    // AR on a small GPU: at most 7 robots at once (the wave is the same size, it just keeps coming)
    if (G.queue.length && G.spawnT <= 0 && G.enemies.length < (XR && Q.weak ? Math.min(7, 6 + G.wave) : 6 + G.wave)) {
      const t = G.queue.shift(); spawn(t, G.baseYaw + (Math.random() * 2 - 1) * G.spread, t === 'titan' ? 22 : 11 + Math.random() * 6);
      G.spawnT = Math.max(.45, 1.5 - G.wave * .06);
    }
    if (!G.queue.length && !G.enemies.length && !G.dying.length) {
      G.state = 'break'; G.breakUntil = now + 6000; EL.boss.classList.remove('on');
      if (G.mode !== 'training') { hud.addItems(1, G.wave % 2 === 0 ? 1 : 0); G.hp = Math.min(100, G.hp + 15); hud.setHp(G.hp); }
      hud.banner('WAVE ' + G.wave + ' CLEARED', G.mode === 'training' ? 'Next targets in 6s' : 'Get ready for the next wave', 3000); sfx.waveClear(); music.play('calm');
      if (G.mode !== 'training') { hud.notify('+15 HP', 'ok'); hud.notify('+1 GRENADE', 'ok'); if (G.wave % 2 === 0) hud.notify('+1 MEDKIT', 'ok'); }
    }
  }
  if (now > G.comboT) G.combo = 1;
  nearDrone = 99;
  for (let iE = 0; iE < G.enemies.length; iE++) { const e = G.enemies[iE]; if (e.alive) updateEnemy(e, dt, now); }
  TX.hex.offset.y += dt * .03;
  humLevel(nearDrone < 25 ? 1 - nearDrone / 25 : 0);
  compact(G.enemies, keepEnemy);
  // dying robots power down, spark and smoke, then blow up; the wreck is gone after the blast
  for (let iE = 0; iE < G.dying.length; iE++) { const e = G.dying[iE]; updateDying(e, dt); }
  compact(G.dying, keepDying);
  for (let iB = 0; iB < BOLTS.length; iB++) { const b = BOLTS[iB];
    if (!b.on) continue;
    b.m.position.addScaledVector(b.v, dt); b.life -= dt;
    b.gl.scale.setScalar((b.big ? 1.1 : .6) * (.85 + Math.random() * .3));
    if (b.m.position.distanceToSquared(EYEP) < .5) { dropBolt(b); damagePlayer(b.dmg, b.from); continue; }
    if (b.m.position.y < FLOOR) { F.impact(b.m.position); F.dust(b.m.position, .6); dropBolt(b); continue; }
    if (b.life <= 0) dropBolt(b);
  }
  for (let iN = 0; iN < G.nades.length; iN++) { const n = G.nades[iN];
    n.v.y -= 9.8 * dt; n.m.position.addScaledVector(n.v, dt); n.m.rotation.x += dt * 8; n.t += dt;
    if (n.m.position.y < FLOOR + .08) { n.m.position.y = FLOOR + .08; n.v.y *= -.35; n.v.x *= .6; n.v.z *= .6; }
    n.l.visible = (n.t * 6 % 1) < .35;          // blinking fuse light
  }
  G.flashL.intensity = Math.max(0, G.flashL.intensity - dt * 90);
  const lt = G.state === 'fight' ? (G.queue.length + G.enemies.length) + ' LEFT' : 'NEXT WAVE ' + Math.max(0, Math.ceil((G.breakUntil - now) / 1000));
  if (lt !== leftTxt) { leftTxt = lt; EL.tLeft.textContent = lt; }
  const wt = 'WAVE ' + Math.max(1, G.wave); if (wt !== waveTxt) { waveTxt = wt; EL.tWave.textContent = wt; }
}
let nearDrone = 99;
function updateEnemy(e, dt, now) {
  const g = e.g, p = g.position, T = e.T; e.ph += dt;
  if (e.once && e.ph >= e.once.until) endOnce(e);
  // skeleton animation: every frame on screen; every 3rd frame off screen (unless it's about to shoot or reacting)
  e.animDt += dt;
  REL.subVectors(p, EYEP); const dl = REL.length() || 1, seen = (REL.x * CF.x + REL.y * CF.y + REL.z * CF.z) / dl > viewCos - (T.big ? .25 : .1);
  // light mode / AR: robots beyond 9 m animate every 2nd frame (bones + skinning upload), close ones every frame
  const every = e.shots || e.once ? 1 : !seen ? 3 : (Q.weak || XR) && dl > 9 ? 2 : 1;
  if (e.spawnT < 1 || ++e.animSkip >= every) { e.mixer.update(e.animDt); e.animDt = 0; e.animSkip = 0; }
  // materialise: overshoot scale-in with a cyan glow that cools to the normal paint
  if (e.spawnT < 1) { e.spawnT = Math.min(1, e.spawnT + dt / .6); const k = e.spawnT, s = 1 + 2.2 * Math.pow(k - 1, 3) + 1.2 * Math.pow(k - 1, 2); e.model.scale.setScalar(T.scale * Math.max(.01, s)); }
  else if (e.punch > 0) { e.punch = Math.max(0, e.punch - dt * 9); e.model.scale.setScalar(T.scale * (1 + (T.big ? .02 : .045) * e.punch * e.punch)); }   // hit punch: a quick swell
  // damaged armour shorts out: sparks from a random panel, more often and with smoke as it gets worse
  if (e.hp < e.max * .5 && F.fx >= .5) {
    e.zapT -= dt;
    if (e.zapT <= 0) {
      const k = e.hp / e.max, h = T.hits[(Math.random() * T.hits.length) | 0];
      tmp3.set(h[0] + rnd() * h[3], h[1] + rnd() * h[3], h[2] + rnd() * h[3]).multiplyScalar(T.scale).applyMatrix4(g.matrixWorld);
      F.zap(tmp3, T.big ? 1.4 : 1);
      if (k < .25 && Math.random() < .5) F.smoke.emit(tmp3, { life: .9, s0: .15 * T.scale, s1: .7 * T.scale, v: tmp2.set(rnd() * .3, .8, rnd() * .3), c: 0x26262a, c1: 0x5a5a5e, a0: .5, drag: 1 });
      e.zapT = k < .25 ? .12 + Math.random() * .35 : .35 + Math.random() * .9;
    }
  }
  tmp.set(PP.x - p.x, 0, PP.z - p.z); const d = tmp.length(); tmp.normalize();
  if (T.fly) nearDrone = Math.min(nearDrone, p.distanceTo(EYEP));
  if (T.kamikaze) diveEnemy(e, dt, d); else walkEnemy(e, dt, d);
  dressEnemy(e, dt);
}
// wasp: dives straight at you, blinking faster as it closes in
function diveEnemy(e, dt, d) {
  const p = e.g.position, T = e.T;
  {
    tmp2.subVectors(EYEP, p).normalize(); p.addScaledVector(tmp2, T.speed * dt); p.x += Math.sin(e.ph * 7) * dt * 1.2;
    turnTo(e, 0, dt, 8); const on = Math.sin(e.ph * (d < 8 ? 30 : 12)) > 0;
    for (let iO = 0; iO < e.mats.length; iO++) { const o = e.mats[iO]; o.m.emissiveIntensity = on ? 1.6 : .4; }
    if (e.eye) e.eye.scale.setScalar(e.eyeS * (on ? 1.6 : .9));
    if (d < 8 && Math.sin(e.ph * 20) > .95) sfx.beepFast();
    if (p.distanceTo(EYEP) < 1.6) { e.alive = false; explode(tmp3.copy(p), .8, false); if (G.mode !== 'training') damagePlayer(T.dmg, p); }
  }
}
// walkers / drones: hold a firing range, sidestep, face you, telegraph and fire
function walkEnemy(e, dt, d) {
  const g = e.g, p = g.position, T = e.T;
  {
    const rMin = T.range[0], rMax = T.range[1], move = d > rMax ? 1 : d < rMin ? -.6 : 0;
    const run = !T.fly && T.anim.run && d > rMax + 5 && !e.shots;
    p.addScaledVector(tmp, move * T.speed * (run ? 1.9 : 1) * dt);
    // sideways movement: drones drift all the time, walkers sidestep in short bursts (no sliding while standing)
    e.strafeT -= dt;
    if (e.strafeT <= 0) { e.strafe = e.strafe ? 0 : 1; e.strafeT = e.strafe ? .8 + Math.random() * 1.4 : .6 + Math.random() * 1.6; if (Math.random() < .5) e.dir *= -1; }
    const lat = T.fly ? (move ? .15 : .35) : (e.shots ? 0 : e.strafe * (move ? .2 : .5));
    const sv = e.dir * T.speed * lat * dt; p.x += -tmp.z * sv; p.z += tmp.x * sv;
    if (T.fly && Math.random() < dt * .25) e.dir *= -1;
    // measured velocity drives animation speed and facing, so feet match the ground
    const ivx = (p.x - e.px) / Math.max(dt, .001), ivz = (p.z - e.pz) / Math.max(dt, .001); e.px = p.x; e.pz = p.z;
    const kv = Math.min(1, dt * 8); e.vx += (ivx - e.vx) * kv; e.vz += (ivz - e.vz) * kv;
    const spd = Math.hypot(e.vx, e.vz);
    e.lat += (sv / Math.max(dt, .001) - e.lat) * Math.min(1, dt * 3);
    // hit flinch spring (body rocks back, then settles)
    e.flv += (-e.fl * 170 - e.flv * 15) * dt; e.fl += e.flv * dt;
    if (T.fly) {
      p.y = e.baseY + Math.sin(e.ph * 1.7) * .3;
      e.model.rotation.z = -e.lat * .12 + Math.sin(e.ph * 2.3) * .05 + e.fl * e.flz; e.model.rotation.x = move * .18 - e.fl;
      turnTo(e, 0, dt, 3.5);
    } else {
      const want = spd > .18 ? (run ? 'run' : 'move') : 'idle'; baseAnim(e, want);
      if (e.base) e.base.timeScale = want !== 'idle' && e.base === e.actions[T.anim[want]] ? Math.max(.3, Math.min(1.8, spd / (T.scale * (run ? T.run : T.walk)))) : 1;
      e.model.rotation.x = -e.fl * .5; e.model.rotation.z = e.fl * e.flz * .5;
      // face the player, but turn partly into the direction of a sidestep so the walk reads naturally
      let yaw = Math.atan2(PP.x - p.x, PP.z - p.z);
      if (spd > .3 && !e.shots && !e.once) { let dy = Math.atan2(e.vx, e.vz) - yaw; dy = Math.atan2(Math.sin(dy), Math.cos(dy)); if (Math.abs(dy) > 2.4) dy -= Math.sign(dy) * Math.PI; yaw += Math.max(-.65, Math.min(.65, dy)) * .8; }
      dummy.rotation.set(0, yaw, 0); dummy.updateMatrix(); g.quaternion.slerp(dummy.quaternion, Math.min(1, dt * (T.big ? 2.2 : 3.5)));
      if (e.feet.length && (Q.fx >= .8 || T.boss)) footsteps(e);
    }
    if (G.mode !== 'training') {
      e.fireT -= dt;
      if (e.fireT <= 0 && !e.shots && d < rMax + 3 && e.spawnT >= 1) { e.fireT = T.fire * (.75 + Math.random() * .5); e.shots = T.boss ? 2 : 1; e.shotAt = e.ph + .45; charge(e); }
      if (e.shots && e.ph >= e.shotAt) { enemyFire(e); e.shots--; e.shotAt = e.ph + .3; }
    }
    if (T.boss && Math.random() < dt * .08 && G.enemies.length < 14) spawn('wasp', camYaw() + (Math.random() - .5) * 2, 14);
  }
}
function dressEnemy(e, dt) {
  const g = e.g, p = g.position, T = e.T;
  // emissive: warp-in glow, then white (gold on a headshot) hit flash
  if (e.spawnT < 1 || e.flash > 0 || e.emOn) {
    e.flash = Math.max(0, e.flash - dt * 8); const warm = e.spawnT < 1 ? 1 - e.spawnT : 0;
    for (let iO = 0; iO < e.mats.length; iO++) { const o = e.mats[iO]; o.m.emissive.copy(o.em); if (warm) o.m.emissive.lerp(CYAN, warm); if (e.flash) o.m.emissive.lerp(e.flashC, e.flash * .9); }
    e.emOn = warm > 0 || e.flash > 0;
  }
  if (e.eye && !T.kamikaze) e.eye.scale.setScalar(e.eyeS * (e.shots ? 1.4 + .4 * Math.sin(e.ph * 40) : 1 + .08 * Math.sin(e.ph * 3)));
  if (e.shield) { const s = e.shield; s.flash = Math.max(0, s.flash - dt * 4); s.m.material.opacity = .2 + .1 * Math.sin(e.ph * 3) + s.flash * .6; s.m.rotation.y += dt * .4; }
  // contact shadow under the body (centre of the footprint, not the model origin); drones' shadows soften with height
  tmp2.set(0, 0, T.cz).applyQuaternion(g.quaternion);
  const h = T.fly ? p.y - FLOOR : 0, sk = Math.max(.01, e.spawnT);
  e.sh.position.x = p.x + tmp2.x; e.sh.position.z = p.z + tmp2.z;
  e.sh.scale.setScalar((T.fly ? 1.1 + h * .25 : 1.12) * T.foot * sk);
  e.sh.material.opacity = T.fly ? Math.max(0, .55 - h * .12) : .9;
}
function footsteps(e) {   // dust where a heavy foot comes down
  for (let iF = 0; iF < e.feet.length; iF++) { const f = e.feet[iF];
    f.bone.getWorldPosition(tmp2); const y = (tmp2.y - FLOOR) / e.T.scale;
    if (f.down && y > .055) f.down = false;
    else if (!f.down && y < .035) { f.down = true; F.dust(tmp2, e.T.scale * .7); const d = tmp2.distanceTo(EYEP); if (d < 14) sfx.stomp(panOf(tmp2), Math.max(.2, 1 - d / 14) * (e.T.boss ? 2.2 : 1)); }
  }
}
function updateDying(e, dt) {
  e.mixer.update(dt); e.dt -= dt; e.ph += dt;
  if (e.dieA && !e.dieA.paused && e.dieA.time >= e.dieA.getClip().duration * .88) e.dieA.paused = true;   // the clips snap back to standing on their last frame
  const T = e.T, p = e.g.position;
  if (T.fly) { e.vy -= 9.8 * dt; p.y = Math.max(FLOOR + .3, p.y + e.vy * dt); e.g.rotation.x += dt * 6; if (p.y <= FLOOR + .3 && e.dt > .12) e.dt = .12; }
  // electrical shorts: sparks, smoke and a flickering orange glow from inside
  e.sparkT -= dt;
  if (e.sparkT <= 0) {
    e.sparkT = .09 + Math.random() * .12;
    tmp.set(p.x + rnd() * T.foot * .4, (T.fly ? p.y : FLOOR + T.cy * .8) + rnd() * .3 * T.scale, p.z + rnd() * T.foot * .4);
    F.spark.emit(tmp, 6, 4, 3, { life: .45, color: Math.random() < .3 ? 0x9fd8ff : 0xffc070 });
    if (!Q.weak || Math.random() < .5) F.smoke.emit(tmp, { life: 1.1, s0: .2 * T.scale, s1: .9 * T.scale, v: tmp2.set(rnd() * .3, .9, rnd() * .3), c: 0x202022, c1: 0x58585c, a0: .6, drag: .8 });   // light mode: half the smoke column
    if (T.boss && Math.random() < .5) { F.fire.emit(tmp, { life: .45, s0: .5, s1: 2.2, v: tmp2.set(0, 1, 0), c: 0xfff0c8, c1: 0xb02808 }); F.spark.emit(tmp, 20, 7, 4); sfx.boomSmall(panOf(tmp), .5); }
  }
  const fk = Math.random();
  for (let iO = 0; iO < e.mats.length; iO++) { const o = e.mats[iO]; o.m.emissive.copy(o.em).lerp(HOT, .25 + fk * .35); }
  if (e.dt <= 0) {
    e.done = true; tmp.set(p.x, T.fly ? p.y : FLOOR + T.cy * .7, p.z);
    explode(tmp, T.boss ? 3.2 : T.big ? 1.8 : 1, false);
    if (T.boss) { shake(); vib([80, 50, 200]); }
    release(e);
  }
}
function turnTo(e, y, dt, rate) { dummy.position.copy(e.g.position); dummy.lookAt(EYEP.x, EYEP.y + y, EYEP.z); e.g.quaternion.slerp(dummy.quaternion, Math.min(1, dt * rate)); }
function muzzleOf(e, out) {
  if (e.guns.length) return e.guns[e.gi % e.guns.length].getWorldPosition(out);
  out.set(e.T.muzzle[0], e.T.muzzle[1], e.T.muzzle[2]); e.model.updateMatrixWorld(); return out.applyMatrix4(e.model.matrixWorld);
}
// telegraph: the gun glows and a laser sight locks on before it fires, so you can react
function charge(e) {
  const T = e.T, big = T.big || T.boss;
  e.aim.set(rnd() * .5, -.15 + rnd() * .4, rnd() * .5).add(EYEP);
  onceAnim(e, 'charge');
  muzzleOf(e, tmp);
  F.glow.emit(tmp, { life: .45, s0: .1, s1: (big ? 1.4 : .8) * (T.boss ? 2 : 1), c: big ? 0xffa040 : 0xff3a5a, a0: .9 });
  // the beam stops ~2.5 m short of you, so it never smears across the screen
  const L = tmp.distanceTo(e.aim); tmp2.copy(e.aim).sub(tmp).multiplyScalar(Math.max(0, L - 2.5) / (L || 1)).add(tmp);
  if (Q.fx >= .8 || big) F.streak.laser(tmp, tmp2, { c: big ? 0xff7a20 : 0xff2040, w: big ? .02 : .012, life: .45 });
}
function enemyFire(e) {
  const T = e.T, big = T.big || T.boss, b = takeBolt(big);
  onceAnim(e, 'attack');
  muzzleOf(e, b.m.position); e.gi++;
  const v = b.v.copy(e.aim).sub(b.m.position).normalize().multiplyScalar(T.boss ? 11 : big ? 9 : 13);
  tmp.copy(b.m.position).sub(v); b.m.lookAt(tmp);
  b.life = 3.5; b.dmg = T.dmg; b.from.copy(b.m.position);
  F.glow.emit(b.m.position, { life: .12, s0: big ? 1.2 : .7, s1: big ? 2.2 : 1.2, c: big ? 0xffa040 : 0xff4060 });
  F.spark.emit(b.m.position, big ? 8 : 4, 3, 1, { life: .25, color: big ? 0xffb050 : 0xff6080, grav: 3 });
  e.flv -= big ? .6 : 1.2;                 // recoil
  const dist = b.m.position.distanceTo(EYEP); sfx.enemyShot(panOf(b.m.position), Math.max(.25, 1 - dist / 40), big);
}
function damagePlayer(d, from) {
  if (G.over || G.mode === 'training') return;
  G.hp -= d; hud.setHp(G.hp); hud.hurt(d > 12);
  if (from) { const a = Math.atan2(EYEP.x - from.x, EYEP.z - from.z) - camYaw(); G.dirs.push({ a, t: performance.now() }); }
  if (G.hp <= 0) gameOver();
}

/* ---------- player weapons ---------- */
const ray = { o: new V(), d: new V() }, rc = new V(), END = new V(), MUZ = new V();
function raySphere(c, r) { rc.subVectors(c, ray.o); const b = rc.dot(ray.d); const q = rc.lengthSq() - b * b; if (b < 0 || q > r * r) return -1; return b - Math.sqrt(r * r - q); }
// aim assist (bullet magnetism, like console/mobile shooters): when the crosshair is within a small cone of a robot's
// hit zone, the shot goes to that zone. The gyro view needs the wider cone: phone shake and sensor lag move the aim.
const AA = { e: null, c: new THREE.Vector3(), cc: new THREE.Vector3() };
function findAssist(cone) {
  AA.e = null; let bestA = cone; camera.getWorldDirection(tmp2);
  for (let iE = 0; iE < G.enemies.length; iE++) { const e = G.enemies[iE]; if (!e.alive) continue;
    for (let iH = 0; iH < e.T.hits.length; iH++) { const h = e.T.hits[iH];
      tmp.set(h[0], h[1], h[2]).multiplyScalar(e.T.scale).applyMatrix4(e.g.matrixWorld); tmp3.subVectors(tmp, ray.o); const d = tmp3.length(); if (d < .6) continue;
      const a = Math.acos(Math.min(1, tmp3.dot(tmp2) / d)) - Math.atan(h[3] * e.T.scale * .8 / d);
      if (a < bestA) { bestA = a; AA.e = e; AA.c.copy(tmp); }
    }
  }
  if (!AA.e) return false;
  AA.cc.copy(AA.c).applyMatrix4(camera.matrixWorldInverse);           // target in camera space -> slope used as the aim centre
  return AA.cc.z < -.1;
}
function shoot(w) {
  const Wp = W[w], n = Wp.pellets || 1; G.shots += 1; let any = false, killed = false, head = false, shieldHit = false, body = false;
  camera.getWorldPosition(ray.o);
  const cone = (arsenal.scoped ? (w === 'sniper' ? .6 : 1.2) : XR ? 2.2 : 3.2) * Math.PI / 180, assist = findAssist(cone);
  const ax = assist ? AA.cc.x / -AA.cc.z : 0, ay = assist ? AA.cc.y / -AA.cc.z : 0;
  const mz = hud.gunMuzzle(), muzzle = MUZ.set(mz.x, mz.y, .5).unproject(camera).sub(ray.o).normalize().multiplyScalar(.7).add(ray.o);
  G.flashL.position.copy(muzzle); G.flashL.intensity = Math.max(G.flashL.intensity, w === 'rifle' || w === 'pistol' ? 3 : 5);   // muzzle flash lights up nearby robots
  for (let i = 0; i < n; i++) {
    const spr = Wp.spread * (arsenal.scoped ? .35 : 1);
    ray.d.set(ax + (Math.random() - .5) * 2 * spr, ay + (Math.random() - .5) * 2 * spr, -1).normalize().transformDirection(camera.matrixWorld);
    let best = 1e9, hit = null, isHead = false, zone = 0, bolt = null, onShield = false;
    for (let iE = 0; iE < G.enemies.length; iE++) { const e = G.enemies[iE];
      if (!e.alive) continue;
      if (e.shield) { e.shield.m.getWorldPosition(tmp); const t = raySphere(tmp, e.shield.m.scale.x); if (t > 0 && t < best) { best = t; hit = e; onShield = true; bolt = null; continue; } }
      for (let iH = 0; iH < e.T.hits.length; iH++) { const h = e.T.hits[iH];
        tmp.set(h[0], h[1], h[2]).multiplyScalar(e.T.scale).applyMatrix4(e.g.matrixWorld);
        const t = raySphere(tmp, h[3] * e.T.scale); if (t > 0 && t < best - (h[4] === 1 ? .15 : 0)) { best = t; hit = e; zone = h[4] || 0; isHead = zone === 1; bolt = null; onShield = false; }
      }
    }
    for (let iB = 0; iB < BOLTS.length; iB++) { const b = BOLTS[iB]; if (!b.on) continue; const t = raySphere(b.m.position, b.big ? .5 : .35); if (t > 0 && t < best) { best = t; hit = null; bolt = b; } }
    // the floor stops bullets too: kick up dust where a miss lands
    let floorT = ray.d.y < -.01 ? (FLOOR - ray.o.y) / ray.d.y : 1e9;
    if (floorT < best && floorT < 80) { hit = null; bolt = null; best = floorT; } else floorT = 1e9;
    const end = END.copy(ray.o).addScaledVector(ray.d, best < 1e9 ? best : 70);
    if (i < 3) {
      if (w === 'sniper') { tmp.copy(end).sub(muzzle).normalize().add(muzzle); F.streak.trail(tmp, end, { w: .012, life: .5 }); F.streak.tracer(muzzle, end, { speed: 600, w: .012, tail: 8, c: 0xfff0c0 }); }
      else F.streak.tracer(muzzle, end, { speed: w === 'shotgun' ? 220 : 280, w: w === 'shotgun' ? .006 : .008, tail: w === 'shotgun' ? 2.5 : 3.5 });
    }
    if (floorT < 1e9) { if (i < 3 && XR) D.ground(end, w, 1, ray.d); if (i < 4) { F.dust(end, w === 'sniper' ? 1.2 : .6); F.spark.emit(end, 3, 3, 2, { life: .3 }); } continue; }
    if (bolt) { dropBolt(bolt); F.spark.emit(end, 10, 4, 2, { color: 0xff6080 }); F.glow.emit(end, { life: .15, s0: .5, s1: 1.2, c: 0xff6080 }); addScore(10); any = true; continue; }
    if (!hit) continue;
    any = true;
    let dmg = Wp.solo * ZONE[zone]; if (w === 'shotgun' && best > 12) dmg *= .5;
    if (onShield) {
      const s = hit.shield; s.hp -= dmg; s.flash = 1; shieldHit = true; F.impact(end, 'shield'); D.hit(s.m, end, null, w, { shield: true });
      if (s.hp <= 0) { const sp = s.m.getWorldPosition(tmp2); dropShield(hit); F.glow.emit(sp, { life: .35, s0: 1, s1: 4, c: 0x66ccff, a0: .8 }); F.spark.emit(sp, 30, 8, 4, { color: 0x88d8ff }); hud.floatText(innerWidth / 2, innerHeight / 2 - 40, 'SHIELD DOWN', 'crit'); }
      continue;
    }
    head = head || isHead; body = true;
    D.hit(hit.model, end, null, w, { robot: true, head: isHead, dir: ray.d, origin: ray.o });   // bullet hole on the armour, exact spot on the skinned mesh
    hit.hp -= dmg; F.impact(end, isHead ? 'head' : 'metal', ray.d); hit.flash = 1; hit.flashC = isHead ? GOLD : WHITE; hit.punch = 1; hit.hitT = performance.now(); hit.lagT = hit.hitT + 380; sfx.metal(isHead ? 1 : .7);
    const heavy = w !== 'rifle' || isHead, big = hit.T.big ? 3 : 1;
    if (!hit.T.boss) { tmp.set(ray.d.x, 0, ray.d.z).normalize().multiplyScalar((w === 'shotgun' ? .1 : w === 'sniper' ? .35 : .06) / big); hit.g.position.add(tmp); hit.px += tmp.x; hit.pz += tmp.z; }   // knockback (not counted as walking)
    hit.flv += (w === 'sniper' ? 3 : w === 'shotgun' ? .5 : .6) / big; hit.flz = Math.random() < .5 ? -.6 : .6;
    worldText(hit.g, end, Math.round(dmg), isHead ? 'crit' : zone < 0 ? 'low' : '');
    if (hit.hp <= 0 && hit.alive) { killed = true; kill(hit); }
    else if (heavy && !hit.once && !hit.shots && !hit.T.boss && Math.random() < .6) onceAnim(hit, 'hit');
  }
  if (shieldHit) sfx.shieldHit(0);
  if (any) { G.hits++; hud.hitMarker(killed ? 'kill' : head ? 'head' : (shieldHit && !body) ? 'shield' : 'hit'); if (killed) hud.kill('', { head }); }
}
function kill(e) {
  e.alive = false; e.dyingSet = true; G.kills++;
  G.combo = performance.now() < G.comboT ? Math.min(5, G.combo + 1) : 1; G.comboT = performance.now() + 3000;
  G.slowT = performance.now() + (e.T.boss ? 260 : e.T.big ? 90 : 45);
  addScore(e.T.score);
  if (e.T.boss) { bossOn = false; EL.boss.classList.remove('on'); hud.banner('TITAN DOWN', '+' + e.T.score * G.combo, 2400); }
  dropShield(e);
  if (e.T.kamikaze) { explode(tmp3.copy(e.g.position), .7, false); e.dyingSet = false; return; }   // released by the enemy sweep
  e.shots = 0; if (e.once) { e.once.a.fadeOut(.08); e.once = null; }
  sfx.powerDown(panOf(e.g.position));
  const dur = onceAnim(e, 'die');
  e.dt = e.T.boss ? 2.6 : e.T.fly ? 1.3 : e.T.big ? Math.max(1.4, dur + .5) : Math.max(1, dur + .55); e.vy = 1.5; e.sparkT = 0;
  if (e.eye) e.eye.scale.setScalar(.01);
  tmp.set(e.g.position.x, e.T.fly ? e.g.position.y : FLOOR + e.T.cy, e.g.position.z);
  F.glow.emit(tmp, { life: .2, s0: .6 * e.T.scale, s1: 2 * e.T.scale, c: 0xffd090 }); F.spark.emit(tmp, 24, 7, 4);
  G.dying.push(e);
}
const commas = n => String(Math.round(n)).replace(/\B(?=(\d{3})+(?!\d))/g, ',');   // (toLocaleString: slow Intl start-up on the first kill)
function addScore(s) {
  G.score += s * G.combo; EL.tScore.textContent = commas(G.score);
  const c = EL.combo; c.textContent = G.combo > 1 ? 'x' + G.combo : ''; c.classList.toggle('on', G.combo > 1);
}
const NADES = [], NADEP = new V();
function nadeObj() {
  for (const n of NADES) if (!n.on) return n;
  const m = new THREE.Mesh(GEO.nade, M.nade); m.scale.set(.09, .12, .09);
  const l = new THREE.Sprite(M.nadeL); l.scale.setScalar(2.2); m.add(l);
  const n = { m, l, v: new V(), t: 0, on: false }; NADES.push(n); return n;
}
function throwNade() {
  const n = nadeObj(); n.on = true; n.t = 0; n.m.rotation.set(0, 0, 0);
  n.m.position.set(.2, -.2, -.5); camera.localToWorld(n.m.position);
  camera.getWorldDirection(n.v); n.v.multiplyScalar(15); n.v.y += 4.5;
  scene.add(n.m); G.nades.push(n);
}
function explode(p, size = 1, player = false) {
  F.explode(p, size);
  G.flashL.position.copy(p); G.flashL.intensity = 16 * size;
  const dist = p.distanceTo(EYEP); sfx[size > 1.2 ? 'boom' : 'boomSmall'](panOf(p), Math.max(.3, 1 - dist / 50)); vib(player ? 120 : 40);
  if (player || dist < 10) shake();
  if (!player) return;
  let k = 0;
  for (const e of G.enemies) {
    const c = tmp.copy(e.g.position); if (!e.T.fly) c.y = FLOOR + e.T.cy;
    const d = c.distanceTo(p); if (d > NADE.radius + (e.T.boss ? 3 : 0)) continue;
    const dmg = NADE.solo * (1 - d / (NADE.radius + 3));
    if (e.shield) { e.shield.hp -= dmg; e.shield.flash = 1; if (e.shield.hp <= 0) dropShield(e); continue; }
    e.hp -= dmg; e.hitT = performance.now(); e.flash = 1; e.flv += 2 / (e.T.big ? 3 : 1); D.hit(e.model, null, null, 'nade', { robot: true, origin: p });
    if (e.hp <= 0 && e.alive) { k++; kill(e); }
  }
  for (const b of BOLTS) if (b.on && b.m.position.distanceTo(p) < NADE.radius) dropBolt(b);
  if (k) { hud.hitMarker('kill'); hud.kill(k > 1 ? k + ' ROBOTS' : ''); }
  if (p.distanceTo(EYEP) < 3 && G.mode !== 'training') damagePlayer(25, p);
}

/* ---------- overlays: edge arrows, markers, enemy bars (DOM: written only when a value really changes) ---------- */
const edges = [], bars = [], marks = [], wedges = [];
function pool(arr, cls, parent, tag = 'div') { return i => { if (!arr[i]) { const d = document.createElement(tag); if (cls) d.className = cls; if (tag === 'div') d.style.willChange = 'transform'; $(parent).appendChild(d); d._on = false; d._x = d._y = d._a = d._o = d._p = d._s = d._d = -9; d._c = ''; arr[i] = d; } return arr[i]; }; }
const edgeEl = pool(edges, 'edge', '#edges'), barEl = pool(bars, 'ebar', '#edges'), markEl = pool(marks, 'mark', '#edges'), wedgeEl = pool(wedges, '', '#dmgdir', 'i');
const showEl = d => { if (!d._on) { d._on = true; d.style.display = 'block'; } };
function hideRest(arr, from) { for (let i = from; i < arr.length; i++) if (arr[i]._on) { arr[i]._on = false; arr[i].style.display = 'none'; } }
function place(d, x, y, a) {             // translate (+ rotate) only when it moved a quarter pixel / turned
  if (Math.abs(x - d._x) < .25 && Math.abs(y - d._y) < .25 && Math.abs(a - d._a) < .005) return;
  d._x = x; d._y = y; d._a = a; d.style.transform = a ? `translate(${x.toFixed(1)}px,${y.toFixed(1)}px) rotate(${a.toFixed(3)}rad)` : `translate(${x.toFixed(1)}px,${y.toFixed(1)}px)`;
}
function prop(d, k, key, v, eps) { if (Math.abs(v - d[k]) > eps) { d[k] = v; d.style.setProperty(key, v.toFixed(3)); } }
function colour(d, c) { if (d._c !== c) { d._c = c; d.style.setProperty('--c', c); } }
let bossW = -1;
function overlays(now, dt) {
  const W2 = innerWidth / 2, H2 = innerHeight / 2, kS = Math.min(1, dt * 14); let ei = 0, bi = 0, mi = 0;
  for (let iE = 0; iE < G.enemies.length; iE++) { const e = G.enemies[iE];
    // health shown smoothly: the bar slides down fast, a pale "damage chip" behind it follows after a short hold
    e.hpShow += (Math.max(0, e.hp) - e.hpShow) * kS;
    if (now > e.lagT) e.hpLag = Math.max(e.hpShow, e.hpLag - e.max * dt * .9); if (e.hpLag < e.hpShow) e.hpLag = e.hpShow;
    const p = e.g.position, dist = Math.hypot(p.x - PP.x, p.z - PP.z);
    const c = tmp.copy(p); c.y = e.T.fly ? p.y : FLOOR + e.T.cy; const s = c.project(camera);
    const on = s.z < 1 && Math.abs(s.x) < .95 && Math.abs(s.y) < .95;
    if (!on && ei < 14) {
      let dx = s.x, dy = s.y; if (s.z > 1) { dx = -dx; dy = -dy; }
      const ang = Math.atan2(-dy, dx), rx = W2 - 40, ry = H2 - 50, k = Math.min(rx / Math.abs(Math.cos(ang) || 1e-6), ry / Math.abs(Math.sin(ang) || 1e-6));
      const el = edgeEl(ei++); showEl(el); place(el, W2 + Math.cos(ang) * k, H2 + Math.sin(ang) * k, ang || 1e-4);
      colour(el, e.T.boss ? '#ffb627' : e.T.kamikaze ? '#ff8a1f' : '#ff3b5c');
      const o = Math.max(.35, 1 - dist / 40); if (Math.abs(o - el._o) > .02) { el._o = o; el.style.opacity = o.toFixed(2); }
    }
    if (on) {
      const tp = tmp.copy(p); tp.y = e.T.fly ? p.y + .55 * e.T.scale : FLOOR + e.T.top + .25; const q = tp.project(camera), sx = (q.x + 1) * W2, sy = (1 - q.y) * H2;
      if (mi < 16) { const m = markEl(mi++); showEl(m); place(m, sx, sy, 0); colour(m, e.shield ? '#3aa8ff' : '#ff3b5c'); }
      if ((now - e.hitT < 2500 || e.T.big || e.shield) && !e.T.boss && bi < 12) {
        const el = barEl(bi++); showEl(el); place(el, sx, sy - 6, 0);
        prop(el, '_p', '--p', e.hpShow / e.max, .002); prop(el, '_d', '--d', e.hpLag / e.max, .004); prop(el, '_s', '--s', e.shield ? Math.max(0, e.shield.hp / e.shield.max) : 0, .004);
      }
    }
    if (e.T.boss) { const bw = Math.round(Math.max(0, e.hpShow / e.max) * 1000) / 10; if (bw !== bossW) { bossW = bw; EL.bossf.style.width = bw + '%'; } }
  }
  hideRest(edges, ei); hideRest(bars, bi); hideRest(marks, mi);
  // damage direction wedges: pooled elements, no HTML rebuilt every frame
  let wi = 0;
  if (G.dirs.length) {
    dirNow = now; compact(G.dirs, keepDir);
    for (let iD = 0; iD < G.dirs.length; iD++) { const d = G.dirs[iD]; if (wi >= 6) break; const el = wedgeEl(wi++); if (!el._on) { el._on = true; el.style.display = ''; } if (el._a !== -d.a) { el._a = -d.a; el.style.transform = `rotate(${(-d.a).toFixed(3)}rad)`; } const o = 1 - (now - d.t) / 900; if (Math.abs(o - el._o) > .03) { el._o = o; el.style.opacity = o.toFixed(2); } }
  }
  for (let i = wi; i < wedges.length; i++) if (wedges[i]._on) { wedges[i]._on = false; wedges[i].style.display = 'none'; }
}

function gameOver() {
  G.over = true; hud.cancelActions(); sfx.die(); vib(500); humLevel(0); setTimeout(sfx.defeat, 900);
  const best = store.get('tt2-best', { score: 0, wave: 0 }), nb = G.score > best.score;
  if (nb || G.wave > best.wave) store.set('tt2-best', { score: Math.max(best.score, G.score), wave: Math.max(best.wave, G.wave) });
  const acc = G.shots ? Math.round(G.hits / G.shots * 100) : 0;
  $('#oTitle').textContent = 'WAVE ' + Math.max(1, G.wave); $('#oBadge').style.display = nb ? '' : 'none';
  $('#oStats').innerHTML = [['Score', commas(G.score)], ['Kills', G.kills], ['Accuracy', acc + '%'], ['Best', commas(Math.max(best.score, G.score))]].map(([k, v]) => `<div><span>${k}</span><b>${v}</b></div>`).join('');
  const run = runId;
  setTimeout(() => { if (run !== runId || !G.over) return; cancelAnimationFrame(raf); raf = 0; exitXR(); ORI.stop(); vfcOn = false; cam.stop(); hud.stopGun(); show('over'); }, 1600);   // results: camera, sensors and AR off
}
