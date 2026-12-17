// Solo AR: waves of animated robots and drones around you, drawn over the camera. Aim by turning the phone.
import * as THREE from 'three';
import { clone as skClone } from 'three/addons/utils/SkeletonUtils.js';
import * as cam from './cam.js';
import * as hud from './hud.js';
import { W, NADE, arsenal } from './hud.js';
import { loadModel, envFor, quality } from './assets.js';
import { $, settings, store, show, toast } from './ui.js';
import { sfx, vib, humLevel } from './audio.js';

let R, scene, camera, rig, clk, raf = 0, G = null, paused = false, grid = null, Q = quality('balanced'), lastDraw = 0;
const V = THREE.Vector3, tmp = new V(), tmp2 = new V(), FWD = new V(0, 0, -1), WHITE = new THREE.Color(1, 1, 1);
const EYE = 1.5;
const MODELS = {}, BOX = {};

/* ---------- enemy types (models face +Z, feet at y = 0) ---------- */
const TYPES = {   // hits: [x, y, z, radius, zone]  zone 1 = head (high damage), 0 = body, -1 = legs (low damage)
  drone:  { model: 'Enemy_EyeDrone', scale: .95, hp: 45, speed: 3.6, range: [5, 9], fire: 2.6, dmg: 5, score: 100, fly: true,
            hits: [[0, 0, .42, .17, 1], [0, 0, 0, .5, 0]], muzzle: [0, 0, .5], anim: { idle: 'Idle', move: 'Idle', attack: 'Attack', hit: 'Hit', die: 'BackFlip' } },
  wasp:   { model: 'Enemy_EyeDrone', scale: .55, tint: 0xff5a00, hp: 25, speed: 6.5, kamikaze: true, dmg: 22, score: 150, fly: true,
            hits: [[0, 0, 0, .5, 0]], anim: { idle: 'Charging', move: 'Charging' } },
  walker: { model: 'Enemy_QuadShell', scale: 1.05, hp: 110, speed: 1.7, range: [5, 8], fire: 2.4, dmg: 6, score: 150,
            hits: [[0, 1.25, .42, .28, 1], [0, 1.15, 0, .6, 0], [0, .5, 0, .62, -1]], muzzle: [0, 1.25, .9], anim: { idle: 'Idle', move: 'Walk', attack: 'Attack', hit: 'Hit', die: 'TurnOff' } },
  brute:  { model: 'Enemy_Trilobite', scale: 1.25, hp: 340, speed: 1.1, range: [6.5, 10], fire: 3.2, dmg: 18, score: 400, big: true,
            hits: [[0, 2.1, .75, .35, 1], [0, 2.15, -.2, 1.1, 0], [0, 1.0, 0, .7, -1]], muzzle: [0, 1.95, 1.0], anim: { idle: 'Idle', move: 'Walk', attack: 'AttackAuto', hit: 'Hit', die: 'TurnOff' } },
  titan:  { model: 'Enemy_Trilobite', scale: 3, tint: 0x8a0018, hp: 1800, speed: .6, range: [10, 14], fire: 1.5, dmg: 12, score: 3000, boss: true, big: true,
            hits: [[0, 2.1, .75, .35, 1], [0, 2.15, -.2, 1.1, 0], [0, 1.0, 0, .7, -1]], muzzle: [0, 1.95, 1.0], anim: { idle: 'Idle', move: 'Walk', attack: 'AttackAuto', hit: 'Hit', die: 'TurnOff' } }
};
const ZONE = { 1: 2.2, 0: 1, '-1': .6 };
// match the phone camera: ~66 degrees across the screen in landscape
function baseFov() { const a = innerWidth / innerHeight; return a >= 1 ? 2 * Math.atan(Math.tan(33 * Math.PI / 180) / a) * 180 / Math.PI : 62; }
const zoomFov = z => 2 * Math.atan(Math.tan(baseFov() * Math.PI / 360) / z) * 180 / Math.PI;
const dummy = new THREE.Object3D();

/* ---------- textures made in code (fire, smoke, glow, hex shield) ---------- */
const TX = {};
function tex(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t; }
function makeTextures() {
  if (TX.glow) return;
  TX.glow = tex(64, 64, (x) => { const g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(255,255,255,1)'); g.addColorStop(.2, 'rgba(255,255,255,.8)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64); });
  TX.fire = tex(128, 128, (x) => {
    for (let i = 0; i < 26; i++) { const r = 18 + Math.random() * 30, px = 64 + (Math.random() - .5) * 50, py = 64 + (Math.random() - .5) * 50;
      const g = x.createRadialGradient(px, py, 0, px, py, r); g.addColorStop(0, 'rgba(255,240,190,.55)'); g.addColorStop(.45, 'rgba(255,140,40,.35)'); g.addColorStop(1, 'rgba(180,40,0,0)'); x.fillStyle = g; x.fillRect(0, 0, 128, 128); } });
  TX.smoke = tex(128, 128, (x) => {
    for (let i = 0; i < 30; i++) { const r = 14 + Math.random() * 34, px = 64 + (Math.random() - .5) * 56, py = 64 + (Math.random() - .5) * 56;
      const g = x.createRadialGradient(px, py, 0, px, py, r); g.addColorStop(0, 'rgba(70,70,74,.35)'); g.addColorStop(1, 'rgba(40,40,44,0)'); x.fillStyle = g; x.fillRect(0, 0, 128, 128); } });
  TX.hex = tex(256, 256, (x, w, h) => {
    x.strokeStyle = 'rgba(120,200,255,1)'; x.lineWidth = 2.5; const s = 18, hx = s * Math.sqrt(3);
    for (let r = -1; r < h / (s * 1.5) + 1; r++) for (let q = -1; q < w / hx + 1; q++) {
      const cx = q * hx + (r % 2 ? hx / 2 : 0), cy = r * s * 1.5; x.beginPath();
      for (let k = 0; k < 6; k++) { const a = Math.PI / 6 + k * Math.PI / 3; const px = cx + s * Math.cos(a), py = cy + s * Math.sin(a); k ? x.lineTo(px, py) : x.moveTo(px, py); }
      x.closePath(); x.stroke(); }
  });
  TX.hex.wrapS = TX.hex.wrapT = THREE.RepeatWrapping; TX.hex.repeat.set(3, 2);
  TX.ring = tex(128, 128, (x) => { const g = x.createRadialGradient(64, 64, 40, 64, 64, 64); g.addColorStop(0, 'rgba(255,200,120,0)'); g.addColorStop(.8, 'rgba(255,170,80,.8)'); g.addColorStop(1, 'rgba(255,120,40,0)'); x.fillStyle = g; x.fillRect(0, 0, 128, 128); });
  TX.shadow = tex(64, 64, (x) => { const g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(0,0,0,.6)'); g.addColorStop(1, 'rgba(0,0,0,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64); });
}
const M = {};
function makeMats() {
  if (M.core) return;
  const add = (c) => new THREE.SpriteMaterial({ map: TX.glow, color: c, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true });
  M.glowR = add(0xff3355); M.glowO = add(0xffa020);
  M.core = new THREE.MeshBasicMaterial({ color: 0xffffff });
  M.trailR = new THREE.MeshBasicMaterial({ color: 0xff2a50, transparent: true, opacity: .7, blending: THREE.AdditiveBlending, depthWrite: false });
  M.trailO = new THREE.MeshBasicMaterial({ color: 0xff9020, transparent: true, opacity: .7, blending: THREE.AdditiveBlending, depthWrite: false });
  M.tracer = new THREE.MeshBasicMaterial({ color: 0xffe2a0, transparent: true, opacity: .9, blending: THREE.AdditiveBlending, depthWrite: false });
  M.shadow = new THREE.MeshBasicMaterial({ map: TX.shadow, transparent: true, depthWrite: false });
  M.debris = new THREE.MeshStandardMaterial({ color: 0x3a3f48, metalness: .6, roughness: .5 });
  M.nade = new THREE.MeshStandardMaterial({ color: 0x3d4a2c, metalness: .4, roughness: .6 });
}
const GEO = {};
function makeGeo() {
  if (GEO.core) return;
  GEO.core = new THREE.SphereGeometry(.07, 10, 8); GEO.trail = new THREE.CylinderGeometry(.035, 0, 1, 8, 1, true); GEO.trail.rotateX(Math.PI / 2); GEO.trail.translate(0, 0, .5);
  GEO.box = new THREE.BoxGeometry(1, 1, 1); GEO.plane = new THREE.PlaneGeometry(1, 1); GEO.sph = new THREE.SphereGeometry(1, 28, 18); GEO.nade = new THREE.SphereGeometry(1, 12, 10);
}

/* ---------- particle pools (objects are reused, not recreated) ---------- */
class SpritePool {
  constructor(map, blending, n) { this.list = []; for (let i = 0; i < n; i++) { const m = new THREE.SpriteMaterial({ map, blending, depthWrite: false, transparent: true }); const s = new THREE.Sprite(m); s.visible = false; scene.add(s); this.list.push({ s, t: 1, life: 0 }); } this.i = 0; }
  emit(p, o) { const it = this.list[this.i++ % this.list.length]; Object.assign(it, { t: 0, life: o.life, v: o.v || new V(), s0: o.s0, s1: o.s1, a0: o.a0 ?? 1 }); it.s.position.copy(p); it.s.material.color.set(o.c ?? 0xffffff); it.s.material.rotation = Math.random() * 6; it.s.visible = true; }
  update(dt) { for (const it of this.list) { if (!it.s.visible) continue; it.t += dt; const k = it.t / it.life; if (k >= 1) { it.s.visible = false; continue; } it.s.position.addScaledVector(it.v, dt); const e = 1 - Math.pow(1 - k, 3); it.s.scale.setScalar(it.s0 + (it.s1 - it.s0) * e); it.s.material.opacity = it.a0 * (1 - k * k); } }
  clear() { this.list.forEach(it => it.s.visible = false); }
}
class Sparks {   // one draw call for all sparks
  constructor(n) {
    this.n = n; this.pos = new Float32Array(n * 3); this.vel = new Float32Array(n * 3); this.life = new Float32Array(n); this.i = 0;
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(this.pos, 3)); this.geo = g;
    this.pts = new THREE.Points(g, new THREE.PointsMaterial({ size: .07, map: TX.glow, color: 0xffd080, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true }));
    this.pts.frustumCulled = false; scene.add(this.pts); for (let i = 0; i < n; i++) this.pos[i * 3 + 1] = -999;
  }
  emit(p, n, speed = 6, up = 2) { for (let k = 0; k < n; k++) { const i = this.i++ % this.n; this.pos[i * 3] = p.x; this.pos[i * 3 + 1] = p.y; this.pos[i * 3 + 2] = p.z; this.vel[i * 3] = (Math.random() - .5) * speed; this.vel[i * 3 + 1] = Math.random() * up + (Math.random() - .5) * speed * .5; this.vel[i * 3 + 2] = (Math.random() - .5) * speed; this.life[i] = .25 + Math.random() * .35; } this.live = true; }
  update(dt) { if (!this.live) return; let any = false; for (let i = 0; i < this.n; i++) { if (this.life[i] <= 0) continue; this.life[i] -= dt; const j = i * 3; if (this.life[i] <= 0) { this.pos[j + 1] = -999; continue; } any = true; this.vel[j + 1] -= 12 * dt; this.pos[j] += this.vel[j] * dt; this.pos[j + 1] += this.vel[j + 1] * dt; this.pos[j + 2] += this.vel[j + 2] * dt; } this.geo.attributes.position.needsUpdate = true; this.live = any; }
  clear() { this.life.fill(0); for (let i = 0; i < this.n; i++) this.pos[i * 3 + 1] = -999; this.geo.attributes.position.needsUpdate = true; }
}
let FIRE, SMOKE, GLOWS, SPARK;

/* ---------- setup ---------- */
async function init3d() {
  makeTextures(); makeGeo(); Q = quality(settings.gfx);
  if (R) { R.setPixelRatio(Q.dpr); resize(); return; }
  R = new THREE.WebGLRenderer({ canvas: $('#three'), alpha: true, antialias: Q.aa, powerPreference: 'default' });
  R.setPixelRatio(Q.dpr); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.1; R.autoClear = false;
  scene = new THREE.Scene(); scene.environment = envFor(R);
  camera = new THREE.PerspectiveCamera(baseFov(), 1, .05, 300); rig = new THREE.Group(); rig.add(camera); scene.add(rig);
  scene.add(new THREE.HemisphereLight(0xe6efff, 0x3a3f4a, .9));
  const d = new THREE.DirectionalLight(0xffffff, 1.8); d.position.set(4, 10, 6); scene.add(d);
  const d2 = new THREE.DirectionalLight(0x7fb4ff, .8); d2.position.set(-6, 3, -8); scene.add(d2);
  makeMats();
  FIRE = new SpritePool(TX.fire, THREE.AdditiveBlending, 60); SMOKE = new SpritePool(TX.smoke, THREE.NormalBlending, 50); GLOWS = new SpritePool(TX.glow, THREE.AdditiveBlending, 40); SPARK = new Sparks(400);
  G = { flashL: new THREE.PointLight(0xffb060, 0, 40) }; scene.add(G.flashL);
  grid = new THREE.GridHelper(120, 60, 0x2ef2ff, 0x1d3550); grid.position.y = -EYE; grid.material.transparent = true; grid.material.opacity = .3; scene.add(grid);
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

/* ---------- enemies ---------- */
function spawn(type, yaw, dist) {
  const T = TYPES[type], src = MODELS[T.model];
  const g = new THREE.Group(), model = skClone(src.scene); model.scale.setScalar(T.scale); g.add(model);
  const e = { type, T, g, model, hp: T.hp * (1 + (G.wave - 1) * .06), fireT: T.fire * (.6 + Math.random() * .8), ph: Math.random() * 9, alive: true, flash: 0, hitT: -9, mats: [], actions: {}, base: null };
  e.max = e.hp;
  model.traverse(o => { if (o.isMesh) { o.material = o.material.clone(); if (T.tint) { o.material.emissive = new THREE.Color(T.tint); o.material.emissiveIntensity = .55; } e.mats.push({ m: o.material, em: o.material.emissive.clone() }); } });
  e.mixer = new THREE.AnimationMixer(model); src.animations.forEach(c => e.actions[c.name] = e.mixer.clipAction(c));
  baseAnim(e, 'move');
  const y = T.fly ? -.4 + Math.random() * 2.4 : -EYE;
  g.position.set(-Math.sin(yaw) * dist, y, -Math.cos(yaw) * dist); e.baseY = y; e.dir = Math.random() < .5 ? 1 : -1;
  e.sh = new THREE.Mesh(GEO.plane, M.shadow.clone()); e.sh.rotation.x = -Math.PI / 2; e.sh.scale.setScalar((T.big ? 2.4 : T.fly ? 1 : 1.9) * T.scale); e.sh.position.y = -EYE + .01;
  e.spawnT = 0; model.scale.setScalar(.01); g.lookAt(0, T.fly ? 0 : y, 0);
  const cpos = g.position.clone(); cpos.y += T.fly ? 0 : .8 * T.scale;
  GLOWS.emit(cpos, { life: .5, s0: .5, s1: 3.5 * T.scale, c: 0x5fd8ff }); SPARK.emit(cpos, 18, 5, 3); sfx.spawn(panOf(cpos), Math.max(.3, 1 - dist / 30));
  if (T.boss) addShield(e, 600);
  else if (!T.kamikaze && G.wave >= 3 && Math.random() < .25 + G.wave * .02) addShield(e);
  scene.add(g, e.sh); G.enemies.push(e);
  if (T.boss) { $('#boss').classList.add('on'); sfx.wave(); hud.banner('TITAN INCOMING', 'Break its shield, then aim for the head', 2400); }
  return e;
}
function addShield(e, hp) {
  const b = BOX[e.T.model], size = b.getSize(new V()), c = b.getCenter(new V());
  const mat = new THREE.MeshBasicMaterial({ map: TX.hex, color: 0x3aa8ff, transparent: true, opacity: .3, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide });
  const m = new THREE.Mesh(GEO.sph, mat); m.scale.setScalar(Math.max(size.x, size.y, size.z) * .62 * e.T.scale); m.position.copy(c).multiplyScalar(e.T.scale);
  e.g.add(m); e.shield = { m, hp: hp || e.max * .6, max: hp || e.max * .6, flash: 0 };
}
function baseAnim(e, key) {
  const a = e.actions[e.T.anim[key]]; if (!a || e.base === a) return;
  a.reset().setLoop(THREE.LoopRepeat).fadeIn(.25).play(); if (e.base) e.base.fadeOut(.25); e.base = a;
}
function onceAnim(e, key) {
  const a = e.actions[e.T.anim[key]]; if (!a) return 0;
  a.reset(); a.setLoop(THREE.LoopOnce, 1); a.clampWhenFinished = key === 'die'; a.setEffectiveWeight(1); a.fadeIn(.08).play();
  const dur = Math.max(.2, a.getClip().duration);
  if (e.base && key === 'die') e.base.fadeOut(.1);
  else if (e.base) { e.base.fadeOut(.08); clearTimeout(e.ot); const b = e.base; e.ot = setTimeout(() => { if (e.alive) { a.fadeOut(.2); b.reset().fadeIn(.2).play(); } }, dur * 900); }
  return dur;
}

/* ---------- game ---------- */
export async function startSolo(mode) {
  document.body.dataset.mode = 'solo'; show('play'); hud.banner('LOADING', 'Getting robots ready…', 60000);
  if (typeof DeviceOrientationEvent !== 'undefined' && DeviceOrientationEvent.requestPermission) { try { await DeviceOrientationEvent.requestPermission(); } catch (e) { } }
  const [ok] = await Promise.all([cam.start(false), ...['Enemy_EyeDrone', 'Enemy_QuadShell', 'Enemy_Trilobite'].map(async n => { MODELS[n] = await loadModel(n); BOX[n] = BOX[n] || new THREE.Box3().setFromObject(MODELS[n].scene); })]);
  document.body.classList.toggle('nocam', !ok);
  await init3d(); grid.visible = !ok;
  clearScene();
  Object.assign(G, { mode, wave: 0, hp: 100, score: 0, kills: 0, shots: 0, hits: 0, combo: 1, comboT: 0, enemies: [], dying: [], bolts: [], fx: [], nades: [], queue: [], state: 'break', breakUntil: performance.now() + 2500, spawnT: 0, over: false, dirs: [] });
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
  G.zoom = 1; G.fovT = baseFov(); hud.setHp(100); $('#tScore').textContent = '0'; hud.banner('', '', 1);
  setTimeout(() => { if (ori.ok) recenter(); }, 600);
  clk = new THREE.Clock(); cancelAnimationFrame(raf); frame();
}
export function stopSolo() { hud.stopGun(); humLevel(0); cancelAnimationFrame(raf); raf = 0; if (G) { clearScene(); G.over = true; } hud.cancelActions(); $('#boss').classList.remove('on'); }
export function setPaused(p) { paused = p; $('#pause').classList.toggle('on', p); if (p) humLevel(0); if (p && G) { $('#pKind').textContent = 'SOLO'; $('#pTitle').textContent = 'PAUSED'; $('#pSub').textContent = (G.mode === 'training' ? 'TRAINING' : 'SURVIVAL') + ' · WAVE ' + Math.max(1, G.wave) + ' · SCORE ' + G.score.toLocaleString(); } if (!p && clk) clk.getDelta(); }
export const isPaused = () => paused;
function clearScene() {
  if (!G || !G.enemies) return;
  for (const e of [...G.enemies, ...G.dying]) scene.remove(e.g, e.sh);
  for (const b of G.bolts) scene.remove(b.m);
  for (const f of G.fx) scene.remove(f.m);
  for (const n of G.nades) scene.remove(n.m);
  G.enemies = []; G.dying = []; G.bolts = []; G.fx = []; G.nades = [];
  FIRE && (FIRE.clear(), SMOKE.clear(), GLOWS.clear(), SPARK.clear());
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
function frame() {
  raf = requestAnimationFrame(frame);
  const now = performance.now();
  if (Q.fps < 60 && now - lastDraw < 1000 / Q.fps - 2) return; lastDraw = now;
  const dt = Math.min(.05, clk.getDelta());
  applyOri();
  if (!paused && !G.over) update(dt, now);
  if (!paused) { FIRE.update(dt); SMOKE.update(dt); GLOWS.update(dt); SPARK.update(dt); }
  camera.fov += (G.fovT - camera.fov) * Math.min(1, dt * 12); camera.updateProjectionMatrix();
  $('#cam').style.transform = `scale(${(Math.tan(baseFov() * Math.PI / 360) / Math.tan(camera.fov * Math.PI / 360)).toFixed(3)})`;
  hud.tick();
  R.clear(); R.render(scene, camera);
  const vm = hud.viewmodel(); if (vm && !document.body.classList.contains('scoped') && vm.update()) { R.clearDepth(); R.render(vm.scene, vm.cam); }
  overlays();
}
function update(dt, now) {
  if (G.state === 'break' && now > G.breakUntil) nextWave();
  if (G.state === 'fight') {
    G.spawnT -= dt;
    if (G.queue.length && G.spawnT <= 0 && G.enemies.length < 6 + G.wave) {
      const t = G.queue.shift(); spawn(t, G.baseYaw + (Math.random() * 2 - 1) * G.spread, t === 'titan' ? 22 : 11 + Math.random() * 6);
      G.spawnT = Math.max(.45, 1.5 - G.wave * .06);
    }
    if (!G.queue.length && !G.enemies.length && !G.dying.length) {
      G.state = 'break'; G.breakUntil = now + 6000; $('#boss').classList.remove('on');
      if (G.mode !== 'training') { hud.addItems(1, G.wave % 2 === 0 ? 1 : 0); G.hp = Math.min(100, G.hp + 15); hud.setHp(G.hp); }
      hud.banner('WAVE ' + G.wave + ' CLEARED', G.mode === 'training' ? 'Next targets in 6s' : '+15 HP · +1 grenade' + (G.wave % 2 === 0 ? ' · +1 medkit' : ''), 3000); sfx.heal();
    }
  }
  if (now > G.comboT) G.combo = 1;
  let nearDrone = 99;
  for (const e of G.enemies) {
    const p = e.g.position, T = e.T; e.ph += dt; e.mixer.update(dt);
    if (e.spawnT < 1) { e.spawnT = Math.min(1, e.spawnT + dt / .55); const k = e.spawnT, b = 1 + 2.2 * Math.pow(k - 1, 3) + 1.2 * Math.pow(k - 1, 2); e.model.scale.setScalar(T.scale * Math.max(.01, b)); }
    tmp.set(-p.x, 0, -p.z); const d = tmp.length(); tmp.normalize();
    if (T.fly) nearDrone = Math.min(nearDrone, p.length());
    if (T.kamikaze) {
      tmp2.set(-p.x, -p.y, -p.z).normalize(); p.addScaledVector(tmp2, T.speed * dt); p.x += Math.sin(e.ph * 7) * dt * 1.2;
      turnTo(e, 0, dt, 8); const on = Math.sin(e.ph * (d < 8 ? 30 : 12)) > 0; e.mats.forEach(o => o.m.emissiveIntensity = on ? 1.6 : .4);
      if (d < 8 && Math.sin(e.ph * 20) > .95) sfx.beepFast();
      if (p.length() < 1.6) { e.alive = false; explode(p.clone(), .8, false); if (G.mode !== 'training') damagePlayer(T.dmg, p); }
    } else {
      const [rMin, rMax] = T.range, move = d > rMax ? 1 : d < rMin ? -.6 : 0;
      p.addScaledVector(tmp, move * T.speed * dt);
      const sx = -tmp.z, sz = tmp.x, sv = e.dir * T.speed * (move ? .15 : .35) * dt; p.x += sx * sv; p.z += sz * sv; e.lat = (e.lat || 0) + (sv / Math.max(dt, .001) - (e.lat || 0)) * Math.min(1, dt * 3);
      if (Math.random() < dt * .25) e.dir *= -1;
      if (T.fly) { p.y = e.baseY + Math.sin(e.ph * 1.7) * .3; e.model.rotation.z = -e.lat * .12 + Math.sin(e.ph * 2.3) * .05; e.model.rotation.x = move * .18; }
      else { baseAnim(e, move ? 'move' : 'idle'); if (e.base) e.base.timeScale = move ? .8 + T.speed * .25 : 1; }
      turnTo(e, T.fly ? 0 : p.y, dt, 3.5);
      if (G.mode !== 'training') {
        e.fireT -= dt;
        if (e.fireT <= 0 && d < rMax + 3 && e.spawnT >= 1) { e.fireT = T.fire * (.75 + Math.random() * .5); onceAnim(e, 'attack'); charge(e); setTimeout(() => e.alive && enemyFire(e), 380); if (T.boss) setTimeout(() => e.alive && enemyFire(e), 680); }
      }
      if (T.boss && Math.random() < dt * .08 && G.enemies.length < 14) spawn('wasp', camYaw() + (Math.random() - .5) * 2, 14);
    }
    if (e.flash > 0 || e.flashOn) { e.flash = Math.max(0, e.flash - dt * 7); e.flashOn = e.flash > 0; e.mats.forEach(o => o.m.emissive.copy(o.em).lerp(WHITE, e.flash * .8)); }
    if (e.shield) { const s = e.shield; s.flash = Math.max(0, s.flash - dt * 4); s.m.material.opacity = .2 + .1 * Math.sin(e.ph * 3) + s.flash * .6; s.m.rotation.y += dt * .4; }
    e.sh.position.x = p.x; e.sh.position.z = p.z; e.sh.material.opacity = T.fly ? Math.max(0, .5 - (p.y + EYE) * .1) : .85;
  }
  TX.hex.offset.y += dt * .03;
  humLevel(nearDrone < 25 ? 1 - nearDrone / 25 : 0);
  G.enemies = G.enemies.filter(e => { if (!e.alive && !e.dyingSet) scene.remove(e.g, e.sh); return e.alive; });
  // dying robots play their power-down animation, then blow up
  for (const e of G.dying) {
    e.mixer.update(dt); e.dt -= dt;
    if (e.T.fly) { e.vy -= 9.8 * dt; e.g.position.y = Math.max(-EYE + .3, e.g.position.y + e.vy * dt); e.g.rotation.x += dt * 6; }
    if (e.dt <= 0) { e.done = true; const c = e.g.position.clone(); if (!e.T.fly) c.y += 1.1 * e.T.scale; explode(c, e.T.boss ? 3.2 : e.T.big ? 1.8 : 1, false); scene.remove(e.g, e.sh); }
  }
  G.dying = G.dying.filter(e => !e.done);
  for (const b of G.bolts) {
    b.m.position.addScaledVector(b.v, dt); b.life -= dt;
    if (b.m.position.lengthSq() < .5) { b.dead = true; damagePlayer(b.dmg, b.from); }
    if (b.life <= 0) b.dead = true;
  }
  G.bolts = G.bolts.filter(b => { if (b.dead) scene.remove(b.m); return !b.dead; });
  for (const n of G.nades) {
    n.v.y -= 9.8 * dt; n.m.position.addScaledVector(n.v, dt); n.m.rotation.x += dt * 8;
    if (n.m.position.y < -EYE + .08) { n.m.position.y = -EYE + .08; n.v.y *= -.35; n.v.x *= .6; n.v.z *= .6; }
  }
  for (const f of G.fx) {
    f.t += dt;
    if (f.k === 'tracer') { f.m.material.opacity = Math.max(0, .9 - f.t / .06); if (f.t > .06) f.dead = true; }
    else if (f.k === 'ring') { const s = f.r * (1 - Math.pow(1 - Math.min(1, f.t / .45), 3)); f.m.scale.set(s, s, 1); f.m.material.opacity = Math.max(0, .8 * (1 - f.t / .5)); if (f.t > .5) f.dead = true; }
    else if (f.k === 'debris') { f.v.y -= 12 * dt; f.m.position.addScaledVector(f.v, dt); f.m.rotation.x += dt * 9; f.m.rotation.z += dt * 7; if (f.m.position.y < -EYE + .05) { f.m.position.y = -EYE + .05; f.v.multiplyScalar(.4); f.v.y *= -.4; } if (f.t > .7) f.m.scale.multiplyScalar(Math.max(0, 1 - dt * 6)); if (f.t > 1.1) f.dead = true; }
  }
  G.fx = G.fx.filter(f => { if (f.dead) { scene.remove(f.m); if (f.own) f.m.material.dispose(); } return !f.dead; });
  G.flashL.intensity = Math.max(0, G.flashL.intensity - dt * 120);
  $('#tLeft').textContent = G.state === 'fight' ? (G.queue.length + G.enemies.length) + ' LEFT' : 'NEXT WAVE ' + Math.max(0, Math.ceil((G.breakUntil - now) / 1000));
  $('#tWave').textContent = 'WAVE ' + Math.max(1, G.wave);
}
function turnTo(e, y, dt, rate) { dummy.position.copy(e.g.position); dummy.lookAt(0, y, 0); e.g.quaternion.slerp(dummy.quaternion, Math.min(1, dt * rate)); }
function charge(e) {       // glow at the gun before it fires, so you can react
  tmp.set(...e.T.muzzle); e.model.updateMatrixWorld(); tmp.applyMatrix4(e.model.matrixWorld);
  GLOWS.emit(tmp.clone(), { life: .38, s0: .1, s1: (e.T.big ? 1.4 : .8) * (e.T.boss ? 2 : 1), c: e.T.big ? 0xffa040 : 0xff3a5a, a0: .9 });
}
function enemyFire(e) {
  const big = e.T.big || e.T.boss, m = new THREE.Group();
  const core = new THREE.Mesh(GEO.core, M.core); if (big) core.scale.setScalar(1.8); m.add(core);
  const gl = new THREE.Sprite(big ? M.glowO : M.glowR); gl.scale.setScalar(big ? 1.1 : .6); m.add(gl);
  const tr = new THREE.Mesh(GEO.trail, big ? M.trailO : M.trailR); tr.scale.set(big ? 1.8 : 1, big ? 1.8 : 1, big ? 2.2 : 1.6); m.add(tr);
  tmp.set(...e.T.muzzle); e.model.updateMatrixWorld(); tmp.applyMatrix4(e.model.matrixWorld); m.position.copy(tmp);
  const aim = new V((Math.random() - .5) * .5, -.15 + (Math.random() - .5) * .4, (Math.random() - .5) * .5);
  const v = aim.sub(m.position).normalize().multiplyScalar(e.T.boss ? 11 : big ? 9 : 13);
  m.lookAt(m.position.clone().sub(v));
  scene.add(m); G.bolts.push({ m, v, big, life: 3.5, dmg: e.T.dmg, from: m.position.clone() });
  GLOWS.emit(m.position, { life: .12, s0: big ? 1.2 : .7, s1: big ? 2 : 1.1, c: big ? 0xffa040 : 0xff4060 });
  const dist = m.position.length(); sfx.enemyShot(panOf(m.position), Math.max(.25, 1 - dist / 40), big);
}
function damagePlayer(d, from) {
  if (G.over || G.mode === 'training') return;
  G.hp -= d; hud.setHp(G.hp); hud.hurt(d > 12);
  if (from) { const a = Math.atan2(-from.x, -from.z) - camYaw(); G.dirs.push({ a, t: performance.now() }); }
  if (G.hp <= 0) gameOver();
}

/* ---------- player weapons ---------- */
const ray = { o: new V(), d: new V() };
function raySphere(c, r) { tmp2.subVectors(c, ray.o); const b = tmp2.dot(ray.d); const q = tmp2.lengthSq() - b * b; if (b < 0 || q > r * r) return -1; return b - Math.sqrt(r * r - q); }
function shoot(w) {
  const Wp = W[w], n = Wp.pellets || 1; G.shots += 1; let any = false, killed = false, head = false, shieldHit = false;
  camera.getWorldPosition(ray.o);
  const mz = hud.gunMuzzle(), muzzle = new V(mz.x, mz.y, .5).unproject(camera).sub(ray.o).normalize().multiplyScalar(.7).add(ray.o);
  for (let i = 0; i < n; i++) {
    const spr = Wp.spread * (arsenal.scoped ? .35 : 1);
    ray.d.set((Math.random() - .5) * 2 * spr, (Math.random() - .5) * 2 * spr, -1).normalize().transformDirection(camera.matrixWorld);
    let best = 1e9, hit = null, isHead = false, zone = 0, bolt = null, onShield = false;
    for (const e of G.enemies) {
      if (e.shield) { e.shield.m.getWorldPosition(tmp); const t = raySphere(tmp.clone(), e.shield.m.scale.x); if (t > 0 && t < best) { best = t; hit = e; onShield = true; bolt = null; continue; } }
      for (const h of e.T.hits) {
        tmp.set(h[0], h[1], h[2]).multiplyScalar(e.T.scale).applyMatrix4(e.g.matrixWorld);
        const t = raySphere(tmp.clone(), h[3] * e.T.scale); if (t > 0 && t < best - (h[4] === 1 ? .15 : 0)) { best = t; hit = e; zone = h[4] || 0; isHead = zone === 1; bolt = null; onShield = false; }
      }
    }
    for (const b of G.bolts) { const t = raySphere(b.m.position, b.big ? .5 : .35); if (t > 0 && t < best) { best = t; hit = null; bolt = b; } }
    const end = ray.o.clone().addScaledVector(ray.d, hit || bolt ? best : 60);
    if (i < 3) tracer(muzzle, end);
    if (bolt) { bolt.dead = true; SPARK.emit(end, 10, 4); GLOWS.emit(end, { life: .15, s0: .5, s1: 1.2, c: 0xff6080 }); addScore(10); any = true; continue; }
    if (!hit) continue;
    any = true;
    let dmg = Wp.solo * ZONE[zone]; if (w === 'shotgun' && best > 12) dmg *= .5;
    if (onShield) {
      const s = hit.shield; s.hp -= dmg; s.flash = 1; shieldHit = true; SPARK.emit(end, 5, 3); GLOWS.emit(end, { life: .2, s0: .3, s1: .9, c: 0x66ccff });
      if (s.hp <= 0) { const sp = s.m.getWorldPosition(new V()); hit.g.remove(s.m); hit.shield = null; GLOWS.emit(sp, { life: .35, s0: 1, s1: 4, c: 0x66ccff, a0: .8 }); SPARK.emit(sp, 30, 8, 4); hud.floatText(innerWidth / 2, innerHeight / 2 - 40, 'SHIELD DOWN', 'crit'); }
      continue;
    }
    head = head || isHead;
    hit.hp -= dmg; SPARK.emit(end, isHead ? 14 : 7, isHead ? 6 : 4); hit.flash = 1; hit.hitT = performance.now(); sfx.metal(isHead ? 1 : .7);
    if (!hit.T.boss) hit.g.position.addScaledVector(new V(ray.d.x, 0, ray.d.z).normalize(), (w === 'shotgun' ? .25 : w === 'sniper' ? .35 : .06) / (hit.T.big ? 3 : 1));
    const sp = end.clone().project(camera); hud.floatText((sp.x + 1) / 2 * innerWidth, (1 - sp.y) / 2 * innerHeight, Math.round(dmg), isHead ? 'crit' : zone < 0 ? 'low' : '');
    if (hit.hp <= 0 && hit.alive) { killed = true; kill(hit); } else if (Math.random() < .5) onceAnim(hit, 'hit');
  }
  if (shieldHit) sfx.shieldHit(0);
  if (any) { G.hits++; hud.hitMarker(killed ? 'kill' : head ? 'head' : 'hit'); }
}
function kill(e) {
  e.alive = false; e.dyingSet = true; G.kills++;
  G.combo = performance.now() < G.comboT ? Math.min(5, G.combo + 1) : 1; G.comboT = performance.now() + 3000;
  addScore(e.T.score);
  if (e.T.boss) { $('#boss').classList.remove('on'); hud.banner('TITAN DOWN', '+' + e.T.score * G.combo, 2400); }
  if (e.shield) { e.g.remove(e.shield.m); e.shield = null; }
  if (e.T.kamikaze) { explode(e.g.position.clone(), .7, false); scene.remove(e.g, e.sh); return; }
  const dur = onceAnim(e, 'die'); e.dt = Math.min(1.1, Math.max(.45, dur * .8)); e.vy = 1.5;
  SMOKE.emit(e.g.position.clone().add(new V(0, e.T.fly ? 0 : 1.2 * e.T.scale, 0)), { life: 1.2, s0: .6, s1: 1.8, v: new V(0, .8, 0), a0: .7 });
  G.dying.push(e);
}
function addScore(s) {
  G.score += s * G.combo; $('#tScore').textContent = G.score.toLocaleString();
  const c = $('#combo'); c.textContent = G.combo > 1 ? 'x' + G.combo : ''; c.classList.toggle('on', G.combo > 1);
}
function tracer(a, b) {
  const m = new THREE.Mesh(GEO.box, M.tracer.clone()); const len = a.distanceTo(b);
  m.scale.set(.014, .014, len); m.position.copy(a).lerp(b, .5); m.lookAt(b); scene.add(m); G.fx.push({ k: 'tracer', m, t: 0, own: true });
  G.flashL.position.copy(a); G.flashL.intensity = Math.max(G.flashL.intensity, 3);
}
function throwNade() {
  const m = new THREE.Mesh(GEO.nade, M.nade); m.scale.set(.09, .12, .09);
  const p = new V(.2, -.2, -.5); camera.localToWorld(p); m.position.copy(p);
  camera.getWorldDirection(tmp); const v = tmp.clone().multiplyScalar(15); v.y += 4.5;
  scene.add(m); G.nades.push({ m, v });
}
function explode(p, size = 1, player = false) {
  const fx = Q.fx, r = () => Math.random() - .5;
  for (let i = 0; i < Math.round(5 * size * fx) + 2; i++) FIRE.emit(p.clone().add(new V(r() * .6 * size, (Math.random() - .3) * .5 * size, r() * .6 * size)), { life: .45 + Math.random() * .35, s0: .4 * size, s1: (1.6 + Math.random()) * size, v: new V(r() * 2, 1 + Math.random() * 1.5, r() * 2).multiplyScalar(size) });
  for (let i = 0; i < Math.round(5 * size * fx) + 1; i++) SMOKE.emit(p.clone().add(new V(r() * size, 0, r() * size)), { life: 1 + Math.random() * .6, s0: .8 * size, s1: (2.6 + Math.random() * 1.5) * size, v: new V(r(), 1.2 + Math.random(), r()).multiplyScalar(size * .8), a0: .75 });
  GLOWS.emit(p, { life: .18, s0: 2 * size, s1: 4.5 * size, c: 0xffc070 });
  SPARK.emit(p, Math.round(40 * size * fx), 10 * Math.sqrt(size), 6);
  for (let i = 0; i < Math.round(6 * size * fx); i++) { const m = new THREE.Mesh(GEO.box, M.debris); m.scale.set(.06 + Math.random() * .1, .04 + Math.random() * .06, .06 + Math.random() * .1).multiplyScalar(Math.sqrt(size)); m.position.copy(p); scene.add(m); G.fx.push({ k: 'debris', m, t: 0, v: new V(r() * 9, 3 + Math.random() * 6, r() * 9).multiplyScalar(Math.sqrt(size)) }); }
  if (p.y < -EYE + 2.5 * size) { const rg = new THREE.Mesh(GEO.plane, new THREE.MeshBasicMaterial({ map: TX.ring, transparent: true, blending: THREE.AdditiveBlending, depthWrite: false })); rg.rotation.x = -Math.PI / 2; rg.position.set(p.x, -EYE + .03, p.z); scene.add(rg); G.fx.push({ k: 'ring', m: rg, t: 0, r: 5 * size, own: true }); }
  G.flashL.position.copy(p); G.flashL.intensity = 14 * size;
  const dist = p.length(); sfx[size > 1.2 ? 'boom' : 'boomSmall'](panOf(p), Math.max(.3, 1 - dist / 50)); vib(player ? 120 : 40);
  if (player || dist < 10) { document.body.classList.remove('shake'); void document.body.offsetWidth; document.body.classList.add('shake'); }
  if (!player) return;
  let k = 0;
  for (const e of G.enemies) {
    const c = e.g.position.clone(); if (!e.T.fly) c.y += 1.1 * e.T.scale;
    const d = c.distanceTo(p); if (d > NADE.radius + (e.T.boss ? 3 : 0)) continue;
    const dmg = NADE.solo * (1 - d / (NADE.radius + 3));
    if (e.shield) { e.shield.hp -= dmg; e.shield.flash = 1; if (e.shield.hp <= 0) { e.g.remove(e.shield.m); e.shield = null; } continue; }
    e.hp -= dmg; e.hitT = performance.now(); e.flash = 1;
    if (e.hp <= 0 && e.alive) { k++; kill(e); }
  }
  for (const b of G.bolts) if (b.m.position.distanceTo(p) < NADE.radius) b.dead = true;
  if (k) hud.hitMarker('kill');
  if (p.length() < 3 && G.mode !== 'training') damagePlayer(25, p);
}

/* ---------- overlays: edge arrows, markers, enemy bars ---------- */
const edges = [], bars = [], marks = [];
function pool(arr, cls, parent) { return i => { if (!arr[i]) { const d = document.createElement('div'); d.className = cls; $(parent).appendChild(d); arr[i] = d; } return arr[i]; }; }
const edgeEl = pool(edges, 'edge', '#edges'), barEl = pool(bars, 'ebar', '#edges'), markEl = pool(marks, 'mark', '#edges');
function overlays() {
  const W2 = innerWidth / 2, H2 = innerHeight / 2, now = performance.now(); let ei = 0, bi = 0, mi = 0;
  for (const e of G.enemies) {
    const p = e.g.position, dist = Math.hypot(p.x, p.z);
    const c = tmp.copy(p); if (!e.T.fly) c.y += 1.1 * e.T.scale; const s = c.project(camera);
    const on = s.z < 1 && Math.abs(s.x) < .95 && Math.abs(s.y) < .95;
    if (!on && ei < 14) {
      let dx = s.x, dy = s.y; if (s.z > 1) { dx = -dx; dy = -dy; }
      const ang = Math.atan2(-dy, dx), rx = W2 - 40, ry = H2 - 50, k = Math.min(rx / Math.abs(Math.cos(ang) || 1e-6), ry / Math.abs(Math.sin(ang) || 1e-6));
      const el = edgeEl(ei++); el.style.display = 'block'; el.style.transform = `translate(${W2 + Math.cos(ang) * k}px,${H2 + Math.sin(ang) * k}px) rotate(${ang}rad)`;
      el.style.setProperty('--c', e.T.boss ? '#ffb627' : e.T.kamikaze ? '#ff8a1f' : '#ff3b5c'); el.style.opacity = Math.max(.35, 1 - dist / 40);
    }
    if (on) {
      const tp = tmp.copy(p); tp.y += (e.T.fly ? .45 : 2.0 * e.T.scale); const q = tp.project(camera), sx = (q.x + 1) * W2, sy = (1 - q.y) * H2;
      if (mi < 16) { const m = markEl(mi++); m.style.display = 'block'; m.style.transform = `translate(${sx}px,${sy}px)`; m.style.setProperty('--c', e.shield ? '#3aa8ff' : '#ff3b5c'); }
      if ((now - e.hitT < 2500 || e.T.big || e.shield) && !e.T.boss && bi < 12) { const el = barEl(bi++); el.style.display = 'block'; el.style.transform = `translate(${sx}px,${sy - 6}px)`; el.style.setProperty('--p', Math.max(0, e.hp / e.max)); el.style.setProperty('--s', e.shield ? Math.max(0, e.shield.hp / e.shield.max) : 0); }
    }
    if (e.T.boss) $('#bossf').style.width = Math.max(0, e.hp / e.max * 100) + '%';
  }
  for (let i = ei; i < edges.length; i++) edges[i].style.display = 'none';
  for (let i = bi; i < bars.length; i++) bars[i].style.display = 'none';
  for (let i = mi; i < marks.length; i++) marks[i].style.display = 'none';
  G.dirs = G.dirs.filter(d => now - d.t < 900);
  $('#dmgdir').innerHTML = G.dirs.map(d => `<i style="transform:rotate(${-d.a}rad);opacity:${1 - (now - d.t) / 900}"></i>`).join('');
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
