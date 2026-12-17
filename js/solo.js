// Solo AR: waves of animated robots and drones around you, drawn over the camera. Aim by turning the phone.
import * as THREE from 'three';
import { clone as skClone } from 'three/addons/utils/SkeletonUtils.js';
import * as cam from './cam.js';
import * as hud from './hud.js';
import { W, NADE, arsenal } from './hud.js';
import { loadModel, envFor, quality } from './assets.js';
import { $, settings, store, show, toast } from './ui.js';
import { sfx, vib, humLevel } from './audio.js';
import { createFX, makeTextures, TX } from './fx.js';

let R, scene, camera, rig, clk, raf = 0, G = null, F = null, paused = false, grid = null, Q = quality('balanced'), lastDraw = 0;
const V = THREE.Vector3, tmp = new V(), tmp2 = new V(), tmp3 = new V(), FWD = new V(0, 0, -1), WHITE = new THREE.Color(1, 1, 1), CYAN = new THREE.Color(0x4fd0ff), HOT = new THREE.Color(0xff5a14);
const EYE = 1.5, FLOOR = -EYE;
const MODELS = {}, BOX = {}, POOL = {};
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
    m.add(core, gl, tr); m.visible = false; scene.add(m);
    BOLTS.push({ m, core, gl, tr, v: new V(), from: new V(), on: false, big: false, life: 0, dmg: 0 });
  }
}
function takeBolt(big) {
  let b = BOLTS.find(x => !x.on); if (!b) { b = BOLTS[0]; }
  b.on = true; b.big = big; b.m.visible = true;
  b.core.scale.setScalar(big ? 1.8 : 1); b.gl.material = big ? M.glowO : M.glowR; b.gl.scale.setScalar(big ? 1.1 : .6);
  b.tr.material = big ? M.trailO : M.trailR; b.tr.scale.set(big ? 1.8 : 1, big ? 1.8 : 1, big ? 2.4 : 1.7);
  return b;
}
const dropBolt = b => { b.on = false; b.m.visible = false; };

/* ---------- light estimation: robots take on the brightness and colour cast of the room the camera sees ---------- */
const LE = { c: null, x: null, t: 0, k: 1, tint: new THREE.Color(1, 1, 1), sky: new THREE.Color(0xe6efff), hemi: null, key: null, ok: false };
function sampleLight(now) {
  if (now - LE.t < 500) return; LE.t = now;
  const v = cam.video; if (document.body.classList.contains('nocam') || !v || !(v.readyState >= 2) || !v.videoWidth) { LE.ok = false; return; }
  try {
    if (!LE.c) { LE.c = document.createElement('canvas'); LE.c.width = LE.c.height = 8; LE.x = LE.c.getContext('2d', { willReadFrequently: true }); }
    LE.x.drawImage(v, 0, 0, 8, 8); const d = LE.x.getImageData(0, 0, 8, 8).data; if (!d || d.length < 256) return;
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
  makeTextures(); makeGeo(); Q = quality(settings.gfx);
  if (R) { R.setPixelRatio(Q.dpr); F.fx = Q.fx; resize(); return; }
  for (const id of ['tLeft', 'tWave', 'tScore', 'combo', 'cam', 'dmgdir', 'boss', 'bossf']) EL[id] = $('#' + id);
  R = new THREE.WebGLRenderer({ canvas: $('#three'), alpha: true, antialias: Q.aa, powerPreference: 'default' });
  R.setPixelRatio(Q.dpr); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.1; R.autoClear = false;
  scene = new THREE.Scene(); scene.environment = envFor(R);
  camera = new THREE.PerspectiveCamera(baseFov(), 1, .05, 300); rig = new THREE.Group(); rig.add(camera); scene.add(rig);
  // lighting: sky/ground ambient, a warm key from above and a cool rim light that always comes from behind the robots
  // (fixed to the camera), so their silhouettes pop out of a busy camera picture instead of looking flat
  LE.hemi = new THREE.HemisphereLight(0xe6efff, 0x3a3530, .85); scene.add(LE.hemi);
  const key = LE.key = new THREE.DirectionalLight(0xfff4e6, 1.9); key.position.set(4, 10, 6); scene.add(key);
  const rim = new THREE.DirectionalLight(0x9fd4ff, 1.5); rim.position.set(-2, 5, -12); camera.add(rim); camera.add(rim.target);
  makeMats(); makeBolts();
  F = createFX(scene, FLOOR); F.fx = Q.fx;
  G = { flashL: new THREE.PointLight(0xffb060, 0, 40, 1.6) }; scene.add(G.flashL);
  grid = new THREE.GridHelper(120, 60, 0x2ef2ff, 0x1d3550); grid.position.y = FLOOR; grid.material.transparent = true; grid.material.opacity = .3; scene.add(grid);
  addEventListener('resize', resize); resize();
  addEventListener('deviceorientation', e => { if (e.alpha == null) return; ori.a = e.alpha; ori.b = e.beta; ori.g = e.gamma; ori.ok = true; });
  const el = $('#dragzone'); let px = null, py = null;
  el.addEventListener('pointerdown', e => { px = e.clientX; py = e.clientY; });
  el.addEventListener('pointermove', e => {
    if (px == null || document.body.dataset.mode !== 'solo') return;
    const k = .0045 * settings.sens * (camera.fov / baseFov());
    if (ori.ok) rig.rotation.y += (e.clientX - px) * k;
    else { look.yaw += (e.clientX - px) * k; look.pitch = Math.max(-1.3, Math.min(1.3, look.pitch + (e.clientY - py) * k)); }
    px = e.clientX; py = e.clientY;
  });
  addEventListener('pointerup', () => px = null);
}
function resize() { if (!R) return; R.setSize(innerWidth, innerHeight, false); camera.aspect = innerWidth / innerHeight; if (G) G.fovT = zoomFov(G.zoom || 1); camera.updateProjectionMatrix(); const vm = hud.viewmodel(); vm && vm.resize(); }
const ori = { a: 0, b: 0, g: 0, ok: false }, look = { yaw: 0, pitch: 0 };
const zee = new V(0, 0, 1), eul = new THREE.Euler(), q0 = new THREE.Quaternion(), q1 = new THREE.Quaternion(-Math.sqrt(.5), 0, 0, Math.sqrt(.5));
function applyOri() {
  if (ori.ok) {
    const D = Math.PI / 180, so = (screen.orientation?.angle || 0) * D;
    eul.set(ori.b * D, ori.a * D, -ori.g * D, 'YXZ'); camera.quaternion.setFromEuler(eul); camera.quaternion.multiply(q1); camera.quaternion.multiply(q0.setFromAxisAngle(zee, -so));
  } else camera.rotation.set(look.pitch, look.yaw, 0, 'YXZ');
}
export function recenter() { applyOri(); tmp.copy(FWD).applyQuaternion(camera.quaternion); rig.rotation.y = -Math.atan2(-tmp.x, -tmp.z); toast('View centred'); }
const camYaw = () => { camera.getWorldDirection(tmp); return Math.atan2(-tmp.x, -tmp.z); };
function panOf(p) { camera.getWorldDirection(tmp2); const rx = -tmp2.z, rz = tmp2.x, l = Math.hypot(rx, rz) || 1, pl = p.length() || 1; return (p.x * rx + p.z * rz) / l / pl; }
function shake() { document.body.classList.remove('shake'); void document.body.offsetWidth; document.body.classList.add('shake'); }

/* ---------- enemy bodies: built once per type, reused after death (no model cloning mid-fight) ---------- */
function body(type) {
  const T = TYPES[type], pool = POOL[type] || (POOL[type] = []);
  if (pool.length) return pool.pop();
  const src = MODELS[T.model], g = new THREE.Group(), model = skClone(src.scene); g.add(model);
  const b = { g, model, mats: [], actions: {}, mixer: new THREE.AnimationMixer(model), guns: [], feet: [], eye: null, eyeS: 0 };
  model.traverse(o => {
    if (!o.isMesh) return;
    o.material = o.material.clone(); o.material.envMapIntensity = .9;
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
  return b;
}
function release(e) {
  if (e.released) return; e.released = true;           // an enemy can sit in both lists for one frame after a kill
  scene.remove(e.g, e.sh);
  if (e.shield) { e.g.remove(e.shield.m); e.shield.m.material.dispose(); e.shield = null; }
  const pool = POOL[e.type] || (POOL[e.type] = []); if (pool.length < 10) pool.push(e.b);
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
    base: null, once: null, dieA: null, fl: 0, flv: 0, flz: 0, vx: 0, vz: 0, px: 0, pz: 0, lat: 0, strafe: 0, strafeT: 1 + Math.random() * 2, gi: 0, shots: 0, shotAt: 0, aim: new V(), emOn: true, sparkT: 0 };
  e.max = e.hp; e.t0 = e.ph;
  baseAnim(e, 'idle');
  const y = T.fly ? -.4 + Math.random() * 2.4 : FLOOR;
  const g = e.g; g.position.set(-Math.sin(yaw) * dist, y, -Math.cos(yaw) * dist); e.baseY = y; e.dir = Math.random() < .5 ? 1 : -1; e.px = g.position.x; e.pz = g.position.z;
  e.sh.scale.setScalar(.01); e.sh.position.set(g.position.x, FLOOR + .012, g.position.z);
  e.spawnT = 0; dummy.position.copy(g.position); dummy.lookAt(0, T.fly ? 0 : y, 0); g.quaternion.copy(dummy.quaternion);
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
  if (T.boss) { EL.boss.classList.add('on'); sfx.wave(); shake(); vib([60, 40, 120]); hud.banner('TITAN INCOMING', 'Break its shield, then aim for the head', 2400, 'warn'); }
  return e;
}
function addShield(e, hp) {
  const b = BOX[e.T.model], size = b.getSize(tmp3), c = b.getCenter(new V());
  const mat = new THREE.MeshBasicMaterial({ map: TX.hex, color: 0x3aa8ff, transparent: true, opacity: .3, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, toneMapped: false });
  const m = new THREE.Mesh(GEO.sph, mat); m.scale.setScalar(Math.max(size.x, size.y, size.z) * .62 * e.T.scale); m.position.copy(c).multiplyScalar(e.T.scale);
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

/* ---------- game ---------- */
export async function startSolo(mode) {
  document.body.dataset.mode = 'solo'; show('play');
  if (typeof DeviceOrientationEvent !== 'undefined' && DeviceOrientationEvent.requestPermission) { try { await DeviceOrientationEvent.requestPermission(); } catch (e) { } }
  const [ok] = await Promise.all([cam.start(false), ...['Enemy_EyeDrone', 'Enemy_QuadShell', 'Enemy_Trilobite'].map(async n => { MODELS[n] = await loadModel(n); BOX[n] = BOX[n] || new THREE.Box3().setFromObject(MODELS[n].scene); })]);
  for (const T of Object.values(TYPES)) { const b = BOX[T.model]; T.top = b.max.y * T.scale; T.cy = (b.min.y + b.max.y) / 2 * T.scale; T.cz = (b.min.z + b.max.z) / 2 * T.scale; T.foot = Math.max(b.max.x - b.min.x, b.max.z - b.min.z) * T.scale; }
  document.body.classList.toggle('nocam', !ok);
  await init3d(); grid.visible = !ok;
  clearScene();
  Object.assign(G, { mode, wave: 0, hp: 100, score: 0, kills: 0, shots: 0, hits: 0, combo: 1, comboT: 0, enemies: [], dying: [], nades: [], queue: [], state: 'break', breakUntil: performance.now() + 2500, spawnT: 0, over: false, dirs: [], slowT: 0 });
  paused = false; $('#pause').classList.remove('on');
  hud.initHud({
    shared: true,
    nades: mode === 'training' ? 99 : 2, meds: mode === 'training' ? 0 : 1,
    canAct: () => !paused && !G.over, canHeal: () => G.hp < 100,
    onFire: w => shoot(w), onCook: () => throwNade(), onNade: () => { const n = G.nades.shift(); if (n) { scene.remove(n.m); explode(n.m.position.clone(), 1.4, true); } },
    onMed: () => { G.hp = Math.min(100, G.hp + 50); hud.setHp(G.hp); }, onScope: on => { G.zoom = on ? (arsenal.cur === 'sniper' ? 3.5 : 1.35) : 1; G.fovT = zoomFov(G.zoom); },
    onSwap: () => { G.zoom = 1; G.fovT = baseFov(); }
  });
  const vm = await hud.viewmodelReady(); if (vm) { vm.scene.environment = scene.environment; vm.resize(); }
  G.zoom = 1; G.fovT = baseFov(); hud.setHp(100); EL.tScore.textContent = '0'; hud.banner('', '', 1);
  setTimeout(() => { if (ori.ok) recenter(); }, 600);
  clk = new THREE.Clock(); cancelAnimationFrame(raf); frame();
}
export function stopSolo() { hud.stopGun(); humLevel(0); cancelAnimationFrame(raf); raf = 0; if (G) { clearScene(); G.over = true; } hud.cancelActions(); EL.boss && EL.boss.classList.remove('on'); }
export function setPaused(p) { paused = p; $('#pause').classList.toggle('on', p); if (p) humLevel(0); if (p && G) { $('#pKind').textContent = 'SOLO'; $('#pTitle').textContent = 'PAUSED'; $('#pSub').textContent = (G.mode === 'training' ? 'TRAINING' : 'SURVIVAL') + ' · WAVE ' + Math.max(1, G.wave) + ' · SCORE ' + G.score.toLocaleString(); } if (!p && clk) clk.getDelta(); }
export const isPaused = () => paused;
function clearScene() {
  if (!G || !G.enemies) return;
  for (const e of G.enemies) release(e);
  for (const e of G.dying) release(e);
  for (const b of BOLTS) dropBolt(b);
  for (const n of G.nades) scene.remove(n.m);
  G.enemies = []; G.dying = []; G.nades = [];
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
  G.wave++; G.queue = waveList(G.wave); G.state = 'fight'; G.spawnT = 0; G.baseYaw = camYaw();
  G.spread = G.mode === 'training' ? .7 : [0, .7, 1.2, 1.9, 1.9][G.wave] || Math.PI;
  sfx.wave(); hud.banner('WAVE ' + G.wave, G.mode === 'training' ? 'Targets don\'t shoot back' : (G.wave % 5 === 0 ? 'Boss wave' : G.queue.length + ' hostiles'), 2000);
}
let camScale = '', leftTxt = '', waveTxt = '';
function frame() {
  raf = requestAnimationFrame(frame);
  const now = performance.now();
  if (Q.fps < 60 && now - lastDraw < 1000 / Q.fps - 2) return; lastDraw = now;
  let dt = Math.min(.05, clk.getDelta());
  if (now < G.slowT) dt *= .3;                 // brief hit-stop on kills: sells the impact
  applyOri(); sampleLight(now); applyLight(dt);
  if (!paused && !G.over) update(dt, now);
  if (!paused) F.update(dt);
  if (Math.abs(G.fovT - camera.fov) > .001 || camScale === '') {
    camera.fov += (G.fovT - camera.fov) * Math.min(1, dt * 12); camera.updateProjectionMatrix();
    const cs = `scale(${(Math.tan(baseFov() * Math.PI / 360) / Math.tan(camera.fov * Math.PI / 360)).toFixed(3)})`;
    if (cs !== camScale) { camScale = cs; EL.cam.style.transform = cs; }
  }
  hud.tick();
  R.clear(); R.render(scene, camera);
  const vm = hud.viewmodel(); if (vm && !document.body.classList.contains('scoped') && vm.update()) { R.clearDepth(); R.render(vm.scene, vm.cam); }
  overlays();
}
// keep only the items for which keep() is true, in place (no new array each frame)
function compact(arr, keep) { let j = 0; for (let i = 0; i < arr.length; i++) if (keep(arr[i])) arr[j++] = arr[i]; arr.length = j; }
function update(dt, now) {
  if (G.state === 'break' && now > G.breakUntil) nextWave();
  if (G.state === 'fight') {
    G.spawnT -= dt;
    if (G.queue.length && G.spawnT <= 0 && G.enemies.length < 6 + G.wave) {
      const t = G.queue.shift(); spawn(t, G.baseYaw + (Math.random() * 2 - 1) * G.spread, t === 'titan' ? 22 : 11 + Math.random() * 6);
      G.spawnT = Math.max(.45, 1.5 - G.wave * .06);
    }
    if (!G.queue.length && !G.enemies.length && !G.dying.length) {
      G.state = 'break'; G.breakUntil = now + 6000; EL.boss.classList.remove('on');
      if (G.mode !== 'training') { hud.addItems(1, G.wave % 2 === 0 ? 1 : 0); G.hp = Math.min(100, G.hp + 15); hud.setHp(G.hp); }
      hud.banner('WAVE ' + G.wave + ' CLEARED', G.mode === 'training' ? 'Next targets in 6s' : 'Get ready for the next wave', 3000); sfx.heal();
      if (G.mode !== 'training') { hud.notify('+15 HP', 'ok'); hud.notify('+1 GRENADE', 'ok'); if (G.wave % 2 === 0) hud.notify('+1 MEDKIT', 'ok'); }
    }
  }
  if (now > G.comboT) G.combo = 1;
  nearDrone = 99;
  for (const e of G.enemies) if (e.alive) updateEnemy(e, dt, now);
  TX.hex.offset.y += dt * .03;
  humLevel(nearDrone < 25 ? 1 - nearDrone / 25 : 0);
  compact(G.enemies, e => e.alive || (!e.dyingSet && (release(e), false)));
  // dying robots power down, spark and smoke, then blow up; the wreck is gone after the blast
  for (const e of G.dying) updateDying(e, dt);
  compact(G.dying, e => !e.done);
  for (const b of BOLTS) {
    if (!b.on) continue;
    b.m.position.addScaledVector(b.v, dt); b.life -= dt;
    b.gl.scale.setScalar((b.big ? 1.1 : .6) * (.85 + Math.random() * .3));
    if (b.m.position.lengthSq() < .5) { dropBolt(b); damagePlayer(b.dmg, b.from); continue; }
    if (b.m.position.y < FLOOR) { F.impact(b.m.position); F.dust(b.m.position, .6); dropBolt(b); continue; }
    if (b.life <= 0) dropBolt(b);
  }
  for (const n of G.nades) {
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
  e.mixer.update(dt);
  // materialise: overshoot scale-in with a cyan glow that cools to the normal paint
  if (e.spawnT < 1) { e.spawnT = Math.min(1, e.spawnT + dt / .6); const k = e.spawnT, s = 1 + 2.2 * Math.pow(k - 1, 3) + 1.2 * Math.pow(k - 1, 2); e.model.scale.setScalar(T.scale * Math.max(.01, s)); }
  tmp.set(-p.x, 0, -p.z); const d = tmp.length(); tmp.normalize();
  if (T.fly) nearDrone = Math.min(nearDrone, p.length());
  if (T.kamikaze) {
    tmp2.set(-p.x, -p.y, -p.z).normalize(); p.addScaledVector(tmp2, T.speed * dt); p.x += Math.sin(e.ph * 7) * dt * 1.2;
    turnTo(e, 0, dt, 8); const on = Math.sin(e.ph * (d < 8 ? 30 : 12)) > 0;
    for (const o of e.mats) o.m.emissiveIntensity = on ? 1.6 : .4;
    if (e.eye) e.eye.scale.setScalar(e.eyeS * (on ? 1.6 : .9));
    if (d < 8 && Math.sin(e.ph * 20) > .95) sfx.beepFast();
    if (p.length() < 1.6) { e.alive = false; explode(tmp3.copy(p), .8, false); if (G.mode !== 'training') damagePlayer(T.dmg, p); }
  } else {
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
      let yaw = Math.atan2(-p.x, -p.z);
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
  // emissive: warp-in glow, then white hit flash
  if (e.spawnT < 1 || e.flash > 0 || e.emOn) {
    e.flash = Math.max(0, e.flash - dt * 7); const warm = e.spawnT < 1 ? 1 - e.spawnT : 0;
    for (const o of e.mats) { o.m.emissive.copy(o.em); if (warm) o.m.emissive.lerp(CYAN, warm); if (e.flash) o.m.emissive.lerp(WHITE, e.flash * .8); }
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
  for (const f of e.feet) {
    f.bone.getWorldPosition(tmp2); const y = (tmp2.y - FLOOR) / e.T.scale;
    if (f.down && y > .055) f.down = false;
    else if (!f.down && y < .035) { f.down = true; F.dust(tmp2, e.T.scale * .7); const d = tmp2.length(); if (d < 14) sfx.stomp(panOf(tmp2), Math.max(.2, 1 - d / 14) * (e.T.boss ? 2.2 : 1)); }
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
    F.smoke.emit(tmp, { life: 1.1, s0: .2 * T.scale, s1: .9 * T.scale, v: tmp2.set(rnd() * .3, .9, rnd() * .3), c: 0x202022, c1: 0x58585c, a0: .6, drag: .8 });
    if (T.boss && Math.random() < .5) { F.fire.emit(tmp, { life: .45, s0: .5, s1: 2.2, v: tmp2.set(0, 1, 0), c: 0xfff0c8, c1: 0xb02808 }); F.spark.emit(tmp, 20, 7, 4); sfx.boomSmall(panOf(tmp), .5); }
  }
  const fk = Math.random();
  for (const o of e.mats) { o.m.emissive.copy(o.em).lerp(HOT, .25 + fk * .35); }
  if (e.dt <= 0) {
    e.done = true; tmp.set(p.x, T.fly ? p.y : FLOOR + T.cy * .7, p.z);
    explode(tmp, T.boss ? 3.2 : T.big ? 1.8 : 1, false);
    if (T.boss) { shake(); vib([80, 50, 200]); }
    release(e);
  }
}
function turnTo(e, y, dt, rate) { dummy.position.copy(e.g.position); dummy.lookAt(0, y, 0); e.g.quaternion.slerp(dummy.quaternion, Math.min(1, dt * rate)); }
function muzzleOf(e, out) {
  if (e.guns.length) return e.guns[e.gi % e.guns.length].getWorldPosition(out);
  out.set(e.T.muzzle[0], e.T.muzzle[1], e.T.muzzle[2]); e.model.updateMatrixWorld(); return out.applyMatrix4(e.model.matrixWorld);
}
// telegraph: the gun glows and a laser sight locks on before it fires, so you can react
function charge(e) {
  const T = e.T, big = T.big || T.boss;
  e.aim.set(rnd() * .5, -.15 + rnd() * .4, rnd() * .5);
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
  const dist = b.m.position.length(); sfx.enemyShot(panOf(b.m.position), Math.max(.25, 1 - dist / 40), big);
}
function damagePlayer(d, from) {
  if (G.over || G.mode === 'training') return;
  G.hp -= d; hud.setHp(G.hp); hud.hurt(d > 12);
  if (from) { const a = Math.atan2(-from.x, -from.z) - camYaw(); G.dirs.push({ a, t: performance.now() }); }
  if (G.hp <= 0) gameOver();
}

/* ---------- player weapons ---------- */
const ray = { o: new V(), d: new V() }, rc = new V(), END = new V(), MUZ = new V();
function raySphere(c, r) { rc.subVectors(c, ray.o); const b = rc.dot(ray.d); const q = rc.lengthSq() - b * b; if (b < 0 || q > r * r) return -1; return b - Math.sqrt(r * r - q); }
function shoot(w) {
  const Wp = W[w], n = Wp.pellets || 1; G.shots += 1; let any = false, killed = false, head = false, shieldHit = false, body = false;
  camera.getWorldPosition(ray.o);
  const mz = hud.gunMuzzle(), muzzle = MUZ.set(mz.x, mz.y, .5).unproject(camera).sub(ray.o).normalize().multiplyScalar(.7).add(ray.o);
  G.flashL.position.copy(muzzle); G.flashL.intensity = Math.max(G.flashL.intensity, w === 'rifle' ? 3 : 5);   // muzzle flash lights up nearby robots
  for (let i = 0; i < n; i++) {
    const spr = Wp.spread * (arsenal.scoped ? .35 : 1);
    ray.d.set((Math.random() - .5) * 2 * spr, (Math.random() - .5) * 2 * spr, -1).normalize().transformDirection(camera.matrixWorld);
    let best = 1e9, hit = null, isHead = false, zone = 0, bolt = null, onShield = false;
    for (const e of G.enemies) {
      if (!e.alive) continue;
      if (e.shield) { e.shield.m.getWorldPosition(tmp); const t = raySphere(tmp, e.shield.m.scale.x); if (t > 0 && t < best) { best = t; hit = e; onShield = true; bolt = null; continue; } }
      for (const h of e.T.hits) {
        tmp.set(h[0], h[1], h[2]).multiplyScalar(e.T.scale).applyMatrix4(e.g.matrixWorld);
        const t = raySphere(tmp, h[3] * e.T.scale); if (t > 0 && t < best - (h[4] === 1 ? .15 : 0)) { best = t; hit = e; zone = h[4] || 0; isHead = zone === 1; bolt = null; onShield = false; }
      }
    }
    for (const b of BOLTS) { if (!b.on) continue; const t = raySphere(b.m.position, b.big ? .5 : .35); if (t > 0 && t < best) { best = t; hit = null; bolt = b; } }
    // the floor stops bullets too: kick up dust where a miss lands
    let floorT = ray.d.y < -.01 ? (FLOOR - ray.o.y) / ray.d.y : 1e9;
    if (floorT < best && floorT < 80) { hit = null; bolt = null; best = floorT; } else floorT = 1e9;
    const end = END.copy(ray.o).addScaledVector(ray.d, best < 1e9 ? best : 70);
    if (i < 3) {
      if (w === 'sniper') { tmp.copy(end).sub(muzzle).normalize().add(muzzle); F.streak.trail(tmp, end, { w: .012, life: .5 }); F.streak.tracer(muzzle, end, { speed: 600, w: .012, tail: 8, c: 0xfff0c0 }); }
      else F.streak.tracer(muzzle, end, { speed: w === 'shotgun' ? 220 : 280, w: w === 'shotgun' ? .006 : .008, tail: w === 'shotgun' ? 2.5 : 3.5 });
    }
    if (floorT < 1e9) { if (i < 4) { F.dust(end, w === 'sniper' ? 1.2 : .6); F.spark.emit(end, 3, 3, 2, { life: .3 }); } continue; }
    if (bolt) { dropBolt(bolt); F.spark.emit(end, 10, 4, 2, { color: 0xff6080 }); F.glow.emit(end, { life: .15, s0: .5, s1: 1.2, c: 0xff6080 }); addScore(10); any = true; continue; }
    if (!hit) continue;
    any = true;
    let dmg = Wp.solo * ZONE[zone]; if (w === 'shotgun' && best > 12) dmg *= .5;
    if (onShield) {
      const s = hit.shield; s.hp -= dmg; s.flash = 1; shieldHit = true; F.impact(end, 'shield');
      if (s.hp <= 0) { const sp = s.m.getWorldPosition(new V()); hit.g.remove(s.m); s.m.material.dispose(); hit.shield = null; F.glow.emit(sp, { life: .35, s0: 1, s1: 4, c: 0x66ccff, a0: .8 }); F.spark.emit(sp, 30, 8, 4, { color: 0x88d8ff }); hud.floatText(innerWidth / 2, innerHeight / 2 - 40, 'SHIELD DOWN', 'crit'); }
      continue;
    }
    head = head || isHead; body = true;
    hit.hp -= dmg; F.impact(end, isHead ? 'head' : 'metal'); hit.flash = 1; hit.hitT = performance.now(); sfx.metal(isHead ? 1 : .7);
    const heavy = w !== 'rifle' || isHead, big = hit.T.big ? 3 : 1;
    if (!hit.T.boss) { tmp.set(ray.d.x, 0, ray.d.z).normalize().multiplyScalar((w === 'shotgun' ? .1 : w === 'sniper' ? .35 : .06) / big); hit.g.position.add(tmp); hit.px += tmp.x; hit.pz += tmp.z; }   // knockback (not counted as walking)
    hit.flv += (w === 'sniper' ? 3 : w === 'shotgun' ? .5 : .6) / big; hit.flz = Math.random() < .5 ? -.6 : .6;
    const sp = tmp.copy(end).project(camera); hud.floatText((sp.x + 1) / 2 * innerWidth, (1 - sp.y) / 2 * innerHeight, Math.round(dmg), isHead ? 'crit' : zone < 0 ? 'low' : '');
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
  if (e.T.boss) { EL.boss.classList.remove('on'); hud.banner('TITAN DOWN', '+' + e.T.score * G.combo, 2400); }
  if (e.shield) { e.g.remove(e.shield.m); e.shield.m.material.dispose(); e.shield = null; }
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
function addScore(s) {
  G.score += s * G.combo; EL.tScore.textContent = G.score.toLocaleString();
  const c = EL.combo; c.textContent = G.combo > 1 ? 'x' + G.combo : ''; c.classList.toggle('on', G.combo > 1);
}
function throwNade() {
  const m = new THREE.Mesh(GEO.nade, M.nade); m.scale.set(.09, .12, .09);
  const l = new THREE.Sprite(M.nadeL); l.scale.setScalar(2.2); m.add(l);
  const p = new V(.2, -.2, -.5); camera.localToWorld(p); m.position.copy(p);
  camera.getWorldDirection(tmp); const v = tmp.clone().multiplyScalar(15); v.y += 4.5;
  scene.add(m); G.nades.push({ m, v, l, t: 0 });
}
function explode(p, size = 1, player = false) {
  F.explode(p, size);
  G.flashL.position.copy(p); G.flashL.intensity = 16 * size;
  const dist = p.length(); sfx[size > 1.2 ? 'boom' : 'boomSmall'](panOf(p), Math.max(.3, 1 - dist / 50)); vib(player ? 120 : 40);
  if (player || dist < 10) shake();
  if (!player) return;
  let k = 0;
  for (const e of G.enemies) {
    const c = tmp.copy(e.g.position); if (!e.T.fly) c.y = FLOOR + e.T.cy;
    const d = c.distanceTo(p); if (d > NADE.radius + (e.T.boss ? 3 : 0)) continue;
    const dmg = NADE.solo * (1 - d / (NADE.radius + 3));
    if (e.shield) { e.shield.hp -= dmg; e.shield.flash = 1; if (e.shield.hp <= 0) { e.g.remove(e.shield.m); e.shield.m.material.dispose(); e.shield = null; } continue; }
    e.hp -= dmg; e.hitT = performance.now(); e.flash = 1; e.flv += 2 / (e.T.big ? 3 : 1);
    if (e.hp <= 0 && e.alive) { k++; kill(e); }
  }
  for (const b of BOLTS) if (b.on && b.m.position.distanceTo(p) < NADE.radius) dropBolt(b);
  if (k) { hud.hitMarker('kill'); hud.kill(k > 1 ? k + ' ROBOTS' : ''); }
  if (p.length() < 3 && G.mode !== 'training') damagePlayer(25, p);
}

/* ---------- overlays: edge arrows, markers, enemy bars ---------- */
const edges = [], bars = [], marks = [];
function pool(arr, cls, parent) { return i => { if (!arr[i]) { const d = document.createElement('div'); d.className = cls; $(parent).appendChild(d); arr[i] = d; } return arr[i]; }; }
const edgeEl = pool(edges, 'edge', '#edges'), barEl = pool(bars, 'ebar', '#edges'), markEl = pool(marks, 'mark', '#edges');
let dirsShown = 0, bossW = '';
function overlays() {
  const W2 = innerWidth / 2, H2 = innerHeight / 2, now = performance.now(); let ei = 0, bi = 0, mi = 0;
  for (const e of G.enemies) {
    const p = e.g.position, dist = Math.hypot(p.x, p.z);
    const c = tmp.copy(p); c.y = e.T.fly ? p.y : FLOOR + e.T.cy; const s = c.project(camera);
    const on = s.z < 1 && Math.abs(s.x) < .95 && Math.abs(s.y) < .95;
    if (!on && ei < 14) {
      let dx = s.x, dy = s.y; if (s.z > 1) { dx = -dx; dy = -dy; }
      const ang = Math.atan2(-dy, dx), rx = W2 - 40, ry = H2 - 50, k = Math.min(rx / Math.abs(Math.cos(ang) || 1e-6), ry / Math.abs(Math.sin(ang) || 1e-6));
      const el = edgeEl(ei++); el.style.display = 'block'; el.style.transform = `translate(${W2 + Math.cos(ang) * k}px,${H2 + Math.sin(ang) * k}px) rotate(${ang}rad)`;
      el.style.setProperty('--c', e.T.boss ? '#ffb627' : e.T.kamikaze ? '#ff8a1f' : '#ff3b5c'); el.style.opacity = Math.max(.35, 1 - dist / 40);
    }
    if (on) {
      const tp = tmp.copy(p); tp.y = e.T.fly ? p.y + .55 * e.T.scale : FLOOR + e.T.top + .25; const q = tp.project(camera), sx = (q.x + 1) * W2, sy = (1 - q.y) * H2;
      if (mi < 16) { const m = markEl(mi++); m.style.display = 'block'; m.style.transform = `translate(${sx}px,${sy}px)`; m.style.setProperty('--c', e.shield ? '#3aa8ff' : '#ff3b5c'); }
      if ((now - e.hitT < 2500 || e.T.big || e.shield) && !e.T.boss && bi < 12) { const el = barEl(bi++); el.style.display = 'block'; el.style.transform = `translate(${sx}px,${sy - 6}px)`; el.style.setProperty('--p', Math.max(0, e.hp / e.max)); el.style.setProperty('--s', e.shield ? Math.max(0, e.shield.hp / e.shield.max) : 0); }
    }
    if (e.T.boss) { const bw = Math.max(0, e.hp / e.max * 100).toFixed(1) + '%'; if (bw !== bossW) { bossW = bw; EL.bossf.style.width = bw; } }
  }
  for (let i = ei; i < edges.length; i++) if (edges[i].style.display !== 'none') edges[i].style.display = 'none';
  for (let i = bi; i < bars.length; i++) if (bars[i].style.display !== 'none') bars[i].style.display = 'none';
  for (let i = mi; i < marks.length; i++) if (marks[i].style.display !== 'none') marks[i].style.display = 'none';
  if (G.dirs.length || dirsShown) {
    compact(G.dirs, d => now - d.t < 900);
    EL.dmgdir.innerHTML = G.dirs.map(d => `<i style="transform:rotate(${-d.a}rad);opacity:${1 - (now - d.t) / 900}"></i>`).join('');
    dirsShown = G.dirs.length;
  }
}

function gameOver() {
  G.over = true; hud.cancelActions(); sfx.die(); vib(500); humLevel(0);
  const best = store.get('tt2-best', { score: 0, wave: 0 }), nb = G.score > best.score;
  if (nb || G.wave > best.wave) store.set('tt2-best', { score: Math.max(best.score, G.score), wave: Math.max(best.wave, G.wave) });
  const acc = G.shots ? Math.round(G.hits / G.shots * 100) : 0;
  $('#oTitle').textContent = 'WAVE ' + Math.max(1, G.wave); $('#oBadge').style.display = nb ? '' : 'none';
  $('#oStats').innerHTML = [['Score', G.score.toLocaleString()], ['Kills', G.kills], ['Accuracy', acc + '%'], ['Best', Math.max(best.score, G.score).toLocaleString()]].map(([k, v]) => `<div><span>${k}</span><b>${v}</b></div>`).join('');
  setTimeout(() => { cancelAnimationFrame(raf); hud.stopGun(); show('over'); }, 1600);
}
