// Solo AR: waves of robots and drones around you, drawn over the camera. Aim by turning the phone.
import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import * as cam from './cam.js';
import * as hud from './hud.js';
import { W, NADE, arsenal } from './hud.js';
import { $, settings, store, show, toast } from './ui.js';
import { sfx, vib } from './audio.js';

let R, scene, camera, rig, clk, raf = 0, G = null, paused = false, grid = null;
const V = THREE.Vector3, tmp = new V(), tmp2 = new V(), FWD = new V(0, 0, -1);
const EYE = 1.5;                       // eye height: ground is at y = -1.5

/* ---------- materials ---------- */
const mat = {};
function mats() {
  if (mat.metal) return;
  const S = (c, m = .75, r = .35) => new THREE.MeshStandardMaterial({ color: c, metalness: m, roughness: r });
  const E = (c, i = 2.2) => new THREE.MeshStandardMaterial({ color: c, emissive: c, emissiveIntensity: i, roughness: .4 });
  Object.assign(mat, {
    metal: S(0x5d6878, .55, .38), dark: S(0x252b36, .5, .5), plate: S(0xb4c0d0, .7, .3), gold: S(0xc9a14a, .9, .3),
    red: E(0xff2442), cyan: E(0x2ef2ff), orange: E(0xff8a1f, 2.6), rotor: new THREE.MeshBasicMaterial({ color: 0x9fb0c8, transparent: true, opacity: .28, side: THREE.DoubleSide }),
    flash: new THREE.MeshBasicMaterial({ color: 0xffffff }),
    shot: new THREE.MeshBasicMaterial({ color: 0xff3355 }), shotBig: new THREE.MeshBasicMaterial({ color: 0xffa020 }),
    tracer: new THREE.MeshBasicMaterial({ color: 0xffe9a8, transparent: true, opacity: .9, blending: THREE.AdditiveBlending, depthWrite: false }),
    spark: new THREE.MeshBasicMaterial({ color: 0xffd27a }), sparkB: new THREE.MeshBasicMaterial({ color: 0x8fe8ff }),
    boom: new THREE.MeshBasicMaterial({ color: 0xffa040, transparent: true, opacity: .9, blending: THREE.AdditiveBlending, depthWrite: false }),
    nade: S(0x3d4a2c, .4, .6)
  });
  const c = document.createElement('canvas'); c.width = c.height = 64; const x = c.getContext('2d');
  const g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(0,0,0,.55)'); g.addColorStop(1, 'rgba(0,0,0,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64);
  mat.shadow = new THREE.MeshBasicMaterial({ map: new THREE.CanvasTexture(c), transparent: true, depthWrite: false });
  const c2 = document.createElement('canvas'); c2.width = c2.height = 64; const y = c2.getContext('2d');
  const g2 = y.createRadialGradient(32, 32, 0, 32, 32, 32); g2.addColorStop(0, 'rgba(255,255,255,1)'); g2.addColorStop(.25, 'rgba(255,80,100,.8)'); g2.addColorStop(1, 'rgba(255,0,40,0)'); y.fillStyle = g2; y.fillRect(0, 0, 64, 64);
  mat.glowTex = new THREE.CanvasTexture(c2);
}
const geo = {};
function geos() {
  if (geo.box) return;
  Object.assign(geo, { box: new THREE.BoxGeometry(1, 1, 1), sph: new THREE.SphereGeometry(1, 20, 14), cyl: new THREE.CylinderGeometry(1, 1, 1, 14), oct: new THREE.OctahedronGeometry(1, 0), plane: new THREE.PlaneGeometry(1, 1), disc: new THREE.CircleGeometry(1, 20), tracer: new THREE.BoxGeometry(1, 1, 1), shot: new THREE.SphereGeometry(.12, 10, 8), spark: new THREE.BoxGeometry(.05, .05, .05) });
}
const box = (m, w, h, d, x = 0, y = 0, z = 0) => { const o = new THREE.Mesh(geo.box, m); o.scale.set(w, h, d); o.position.set(x, y, z); return o; };
const sph = (m, r, x = 0, y = 0, z = 0, sy = 1) => { const o = new THREE.Mesh(geo.sph, m); o.scale.set(r, r * sy, r); o.position.set(x, y, z); return o; };
const cyl = (m, r, h, x = 0, y = 0, z = 0) => { const o = new THREE.Mesh(geo.cyl, m); o.scale.set(r, h, r); o.position.set(x, y, z); return o; };

/* ---------- enemy models ---------- */
function mkWalker(accent, s = 1, heavy = false) {
  const g = new THREE.Group(), body = new THREE.Group(); g.add(body);
  const legs = [];
  for (const sx of [-1, 1]) {
    const hip = new THREE.Group(); hip.position.set(.24 * sx, 1.0, 0);
    hip.add(box(mat.metal, .22, .52, .26, 0, -.26, 0), box(mat.dark, .2, .5, .22, 0, -.74, .02), box(mat.plate, .3, .1, .44, 0, -1, .06), sph(mat.plate, .12, 0, -.5, .06));
    body.add(hip); legs.push(hip);
  }
  body.add(box(mat.dark, .74, .26, .42, 0, 1.02, 0));
  const torso = new THREE.Group(); torso.position.y = 1.55; body.add(torso);
  torso.add(box(mat.metal, .92, .72, .56), box(mat.plate, .7, .42, .1, 0, .06, .3), box(accent, .5, .06, .02, 0, -.1, .36));
  torso.add(sph(mat.plate, .22, -.56, .24), sph(mat.plate, .22, .56, .24));
  const head = new THREE.Group(); head.position.y = .52; torso.add(head);
  head.add(box(mat.metal, .44, .34, .4), box(accent, .36, .08, .03, 0, .02, .21), box(mat.dark, .1, .2, .1, .18, .24, -.05));
  const armL = new THREE.Group(); armL.position.set(-.62, .1, 0); armL.add(box(mat.dark, .18, .62, .2, 0, -.28, 0), box(mat.plate, .22, .2, .24, 0, -.62, .04)); torso.add(armL);
  const armR = new THREE.Group(); armR.position.set(.62, .1, 0); torso.add(armR);
  armR.add(box(mat.dark, .2, .3, .22, 0, -.12, 0));
  const gun = cyl(mat.dark, .07, .8, 0, -.25, .35); gun.rotation.x = Math.PI / 2; armR.add(gun, box(mat.metal, .2, .2, .36, 0, -.25, .1));
  const muzzle = new THREE.Object3D(); muzzle.position.set(0, -.25, .78); armR.add(muzzle);
  if (heavy) { for (const sx of [-1, 1]) { const c = cyl(mat.dark, .13, .7, .42 * sx, .5, .1); c.rotation.x = Math.PI / 2; torso.add(c, box(accent, .12, .12, .03, .42 * sx, .5, .46)); } }
  g.scale.setScalar(s);
  return { g, legs, torso, armL, armR, muzzle, hits: [{ o: new V(0, 1.45, 0), r: .62 }, { o: new V(0, .6, 0), r: .45 }, { o: new V(0, 2.07, 0), r: .27, head: true }] };
}
function mkDrone(kamikaze) {
  const g = new THREE.Group(), rotors = [];
  if (kamikaze) {
    const core = new THREE.Mesh(geo.oct, mat.orange); core.scale.setScalar(.22); g.add(core);
    g.add(sph(mat.dark, .2, 0, 0, -.12, .8));
    for (let i = 0; i < 4; i++) { const f = box(mat.metal, .04, .3, .22); const a = i * Math.PI / 2; f.position.set(Math.cos(a) * .2, Math.sin(a) * .2, -.15); f.rotation.z = a; g.add(f); }
    return { g, rotors, core, hits: [{ o: new V(0, 0, 0), r: .4 }] };
  }
  g.add(sph(mat.metal, .32, 0, 0, 0, .55), sph(mat.dark, .2, 0, .14, 0, .6), sph(mat.red, .09, 0, 0, .29));
  g.add(box(mat.dark, .5, .07, .5, 0, -.12, 0));
  for (let i = 0; i < 4; i++) {
    const a = Math.PI / 4 + i * Math.PI / 2, x = Math.cos(a) * .52, z = Math.sin(a) * .52;
    const arm = box(mat.dark, .62, .05, .07, x / 2, 0, z / 2); arm.rotation.y = -a; g.add(arm);
    g.add(cyl(mat.metal, .06, .1, x, .04, z));
    const r = new THREE.Mesh(geo.disc, mat.rotor); r.scale.setScalar(.26); r.rotation.x = -Math.PI / 2; r.position.set(x, .1, z); g.add(r); rotors.push(r);
  }
  const muzzle = new THREE.Object3D(); muzzle.position.set(0, -.05, .32); g.add(muzzle);
  return { g, rotors, muzzle, hits: [{ o: new V(0, 0, 0), r: .5 }, { o: new V(0, 0, .29), r: .13, head: true }] };
}
const TYPES = {
  drone: { hp: 40, speed: 4.2, range: [9, 15], fire: 2.6, dmg: 6, score: 100, fly: true },
  wasp: { hp: 22, speed: 7.2, kamikaze: true, dmg: 22, score: 150, fly: true },
  walker: { hp: 110, speed: 1.7, range: [7, 11], fire: 2.1, dmg: 8, score: 150 },
  brute: { hp: 340, speed: 1.05, range: [10, 14], fire: 3.4, dmg: 18, score: 400, big: true },
  titan: { hp: 1800, speed: .65, range: [13, 17], fire: 1.6, dmg: 12, score: 3000, boss: true }
};
function spawn(type, yaw, dist) {
  const T = TYPES[type]; let m;
  if (type === 'drone' || type === 'wasp') m = mkDrone(type === 'wasp');
  else m = mkWalker(type === 'walker' ? mat.red : type === 'brute' ? mat.orange : mat.cyan, type === 'walker' ? 1 : type === 'brute' ? 1.55 : 3, type !== 'walker');
  const e = { type, T, ...m, hp: T.hp * (1 + (G.wave - 1) * .06), max: 0, fireT: T.fire * (.6 + Math.random() * .8), ph: Math.random() * 9, alive: true, flashT: 0, hitT: -9 };
  e.max = e.hp;
  const y = T.fly ? -.2 + Math.random() * 3 : -EYE;
  e.g.position.set(-Math.sin(yaw) * dist, y, -Math.cos(yaw) * dist);
  e.baseY = y; e.dir = Math.random() < .5 ? 1 : -1;
  e.sh = new THREE.Mesh(geo.plane, mat.shadow); e.sh.rotation.x = -Math.PI / 2; e.sh.scale.setScalar(T.boss ? 5 : T.big ? 2.4 : 1.5); e.sh.position.y = -EYE + .01;
  scene.add(e.g, e.sh); e.meshes = []; e.g.traverse(o => { if (o.isMesh) { e.meshes.push(o); o.userData.m = o.material; } });
  G.enemies.push(e);
  if (T.boss) { $('#boss').classList.add('on'); sfx.wave(); hud.banner('TITAN INCOMING', 'Shoot the head', 2200); }
  return e;
}

/* ---------- setup ---------- */
function init3d() {
  mats(); geos();
  if (R) return;
  R = new THREE.WebGLRenderer({ canvas: $('#three'), alpha: true, antialias: true, powerPreference: 'high-performance' });
  R.setPixelRatio(Math.min(devicePixelRatio, 2)); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.15;
  scene = new THREE.Scene();
  const pm = new THREE.PMREMGenerator(R); scene.environment = pm.fromScene(new RoomEnvironment(R), .04).texture;
  camera = new THREE.PerspectiveCamera(65, 1, .05, 300); rig = new THREE.Group(); rig.add(camera); scene.add(rig);
  scene.add(new THREE.HemisphereLight(0xe6efff, 0x3a3f4a, 1.25));
  const d = new THREE.DirectionalLight(0xffffff, 1.6); d.position.set(4, 10, 6); scene.add(d);
  const d2 = new THREE.DirectionalLight(0x7fb4ff, .6); d2.position.set(-6, 3, -8); scene.add(d2);
  G = { flashL: new THREE.PointLight(0xffb060, 0, 30) }; scene.add(G.flashL);
  grid = new THREE.GridHelper(120, 60, 0x2ef2ff, 0x1d3550); grid.position.y = -EYE; grid.material.transparent = true; grid.material.opacity = .35; scene.add(grid);
  addEventListener('resize', resize); resize();
  addEventListener('deviceorientation', e => { if (e.alpha == null) return; ori.a = e.alpha; ori.b = e.beta; ori.g = e.gamma; ori.ok = true; });
  // drag to look (no gyro) / nudge heading (with gyro)
  const el = $('#dragzone'); let px = null, py = null;
  el.addEventListener('pointerdown', e => { px = e.clientX; py = e.clientY; });
  el.addEventListener('pointermove', e => {
    if (px == null || document.body.dataset.mode !== 'solo') return;
    const k = .0045 * settings.sens * (camera.fov / 65);
    if (ori.ok) rig.rotation.y += (e.clientX - px) * k;
    else { look.yaw += (e.clientX - px) * k; look.pitch = Math.max(-1.3, Math.min(1.3, look.pitch + (e.clientY - py) * k)); }
    px = e.clientX; py = e.clientY;
  });
  addEventListener('pointerup', () => px = null);
}
function resize() { if (!R) return; R.setSize(innerWidth, innerHeight, false); camera.aspect = innerWidth / innerHeight; camera.updateProjectionMatrix(); }
const ori = { a: 0, b: 0, g: 0, ok: false }, look = { yaw: 0, pitch: 0 };
const zee = new V(0, 0, 1), eul = new THREE.Euler(), q0 = new THREE.Quaternion(), q1 = new THREE.Quaternion(-Math.sqrt(.5), 0, 0, Math.sqrt(.5));
function applyOri() {
  if (ori.ok) {
    const D = Math.PI / 180, so = (screen.orientation?.angle || 0) * D;
    eul.set(ori.b * D, ori.a * D, -ori.g * D, 'YXZ'); camera.quaternion.setFromEuler(eul); camera.quaternion.multiply(q1); camera.quaternion.multiply(q0.setFromAxisAngle(zee, -so));
  } else camera.rotation.set(look.pitch, look.yaw, 0, 'YXZ');
}
export function recenter() {
  applyOri(); tmp.copy(FWD).applyQuaternion(camera.quaternion);
  rig.rotation.y = -Math.atan2(-tmp.x, -tmp.z); toast('View centred');
}
const camYaw = () => { camera.getWorldDirection(tmp); return Math.atan2(-tmp.x, -tmp.z); };

/* ---------- game ---------- */
export async function startSolo(mode) {
  document.body.dataset.mode = 'solo'; show('play');
  if (typeof DeviceOrientationEvent !== 'undefined' && DeviceOrientationEvent.requestPermission) { try { await DeviceOrientationEvent.requestPermission(); } catch (e) { } }
  const ok = await cam.start(false);
  document.body.classList.toggle('nocam', !ok);
  init3d(); grid.visible = !ok;
  clearScene();
  Object.assign(G, { mode, wave: 0, hp: 100, score: 0, kills: 0, shots: 0, hits: 0, combo: 1, comboT: 0, enemies: [], shots3: [], fx: [], nades: [], queue: [], state: 'break', breakUntil: performance.now() + 2500, spawnT: 0, over: false, t0: performance.now(), dirs: [] });
  paused = false; $('#pause').classList.remove('on');
  hud.initHud({
    nades: mode === 'training' ? 99 : 2, meds: mode === 'training' ? 0 : 1,
    canAct: () => !paused && !G.over, canHeal: () => G.hp < 100,
    onFire: w => shoot(w), onCook: () => throwNade(), onNade: () => { const n = G.nades.shift(); if (n) explode(n.m.position, true); },
    onMed: () => { G.hp = Math.min(100, G.hp + 50); hud.setHp(G.hp); }, onScope: on => { G.fovT = on ? (arsenal.cur === 'sniper' ? 22 : 48) : 65; },
    onSwap: () => { G.fovT = 65; }
  });
  G.fovT = 65; hud.setHp(100); $('#tScore').textContent = '0'; $('#tMode').textContent = mode === 'training' ? 'TRAINING' : 'SURVIVAL';
  setTimeout(() => { if (ori.ok) recenter(); }, 600);
  clk = new THREE.Clock(); cancelAnimationFrame(raf); frame();
}
export function stopSolo() { cancelAnimationFrame(raf); raf = 0; if (G) { clearScene(); G.over = true; } hud.cancelActions(); $('#boss').classList.remove('on'); }
export function setPaused(p) { paused = p; $('#pause').classList.toggle('on', p); if (!p && clk) clk.getDelta(); }
export const isPaused = () => paused;
function clearScene() {
  if (!G || !G.enemies) return;
  for (const e of G.enemies) scene.remove(e.g, e.sh);
  for (const s of G.shots3) scene.remove(s.m);
  for (const f of G.fx) scene.remove(f.m);
  for (const n of G.nades) scene.remove(n.m);
  G.enemies = []; G.shots3 = []; G.fx = []; G.nades = [];
}
function waveList(n) {
  if (G.mode === 'training') return Array.from({ length: 6 }, (_, i) => i % 3 === 2 ? 'walker' : 'drone');
  const L = [], total = 3 + Math.floor(n * 1.9);
  for (let i = 0; i < total; i++) {
    const r = Math.random();
    if (n >= 3 && r < .12 + n * .01) L.push('brute');
    else if (n >= 2 && r < .38) L.push('wasp');
    else if (r < .7) L.push('walker');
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
  const dt = Math.min(.05, clk.getDelta()), now = performance.now();
  applyOri();
  if (!paused && !G.over) update(dt, now);
  camera.fov += (G.fovT - camera.fov) * Math.min(1, dt * 12); camera.updateProjectionMatrix();
  $('#cam').style.transform = `scale(${(Math.tan(65 * Math.PI / 360) / Math.tan(camera.fov * Math.PI / 360)).toFixed(3)})`;
  hud.tick(); R.render(scene, camera); overlays();
}
function update(dt, now) {
  // waves
  if (G.state === 'break' && now > G.breakUntil) nextWave();
  if (G.state === 'fight') {
    G.spawnT -= dt;
    const maxAlive = 6 + G.wave;
    if (G.queue.length && G.spawnT <= 0 && G.enemies.length < maxAlive) {
      const t = G.queue.shift(); spawn(t, G.baseYaw + (Math.random() * 2 - 1) * G.spread, t === 'titan' ? 34 : 24 + Math.random() * 10);
      G.spawnT = Math.max(.45, 1.5 - G.wave * .06);
    }
    if (!G.queue.length && !G.enemies.length) {
      G.state = 'break'; G.breakUntil = now + 6000; $('#boss').classList.remove('on');
      if (G.mode !== 'training') { hud.addItems(1, G.wave % 2 === 0 ? 1 : 0); G.hp = Math.min(100, G.hp + 15); hud.setHp(G.hp); }
      hud.banner('WAVE ' + G.wave + ' CLEARED', G.mode === 'training' ? 'Next targets in 6s' : '+15 HP · +1 grenade' + (G.wave % 2 === 0 ? ' · +1 medkit' : ''), 3000); sfx.heal();
    }
  }
  if (now > G.comboT) G.combo = 1;
  // enemies
  for (const e of G.enemies) {
    const p = e.g.position, T = e.T; e.ph += dt;
    tmp.set(-p.x, 0, -p.z); const d = tmp.length(); tmp.normalize();
    if (T.kamikaze) {
      tmp2.set(-p.x, -p.y, -p.z).normalize(); p.addScaledVector(tmp2, T.speed * dt); p.x += Math.sin(e.ph * 7) * dt * 1.2;
      e.core.rotation.y += dt * 9; e.core.scale.setScalar(.22 * (1 + .25 * Math.sin(e.ph * (d < 8 ? 30 : 12))));
      if (d < 8 && Math.sin(e.ph * 20) > .9) sfx.beepFast();
      if (p.length() < 1.6) { e.alive = false; explode(p, false); if (G.mode !== 'training') damagePlayer(T.dmg, p); }
    } else {
      const [rMin, rMax] = T.range;
      let move = d > rMax ? 1 : d < rMin ? -.6 : 0;
      p.addScaledVector(tmp, move * T.speed * dt);
      const side = new V(-tmp.z, 0, tmp.x); p.addScaledVector(side, e.dir * T.speed * (move ? .15 : .35) * dt);
      if (Math.random() < dt * .25) e.dir *= -1;
      if (T.fly) { p.y = e.baseY + Math.sin(e.ph * 1.7) * .35; e.rotors.forEach(r => r.rotation.z += dt * 40); }
      else {
        const sw = move ? Math.sin(e.ph * T.speed * 3.2) * .55 : Math.sin(e.ph * 1.5) * .05;
        e.legs[0].rotation.x = sw; e.legs[1].rotation.x = -sw; e.torso.position.y = 1.55 + Math.abs(sw) * .05;
      }
      e.g.lookAt(0, T.fly ? 0 : p.y, 0);
      if (e.armR) e.armR.rotation.x = -Math.atan2(-p.y - 1.3 * e.g.scale.y, d) * .9;
      if (G.mode !== 'training') {
        e.fireT -= dt;
        if (e.fireT <= 0 && d < rMax + 3) { e.fireT = T.fire * (.75 + Math.random() * .5); enemyFire(e); if (T.boss && Math.random() < .5) setTimeout(() => e.alive && enemyFire(e), 250); }
      }
      if (T.boss && Math.random() < dt * .08 && G.enemies.length < 14) spawn('wasp', camYaw() + (Math.random() - .5) * 2, 22);
    }
    e.sh.position.x = p.x; e.sh.position.z = p.z; e.sh.material.opacity = T.fly ? Math.max(0, .6 - (p.y + EYE) * .12) : 1;
    if (e.flashT && now > e.flashT) { e.flashT = 0; e.meshes.forEach(o => o.material = o.userData.m); }
  }
  for (const e of G.enemies) if (!e.alive) { scene.remove(e.g, e.sh); }
  G.enemies = G.enemies.filter(e => e.alive);
  // enemy projectiles
  for (const s of G.shots3) {
    s.m.position.addScaledVector(s.v, dt); s.life -= dt;
    if (s.m.position.lengthSq() < .5) { s.dead = true; damagePlayer(s.dmg, s.from); }
    if (s.life <= 0) s.dead = true;
  }
  G.shots3 = G.shots3.filter(s => { if (s.dead) scene.remove(s.m); return !s.dead; });
  // grenades in flight
  for (const n of G.nades) {
    n.v.y -= 9.8 * dt; n.m.position.addScaledVector(n.v, dt); n.m.rotation.x += dt * 8;
    if (n.m.position.y < -EYE + .08) { n.m.position.y = -EYE + .08; n.v.y *= -.35; n.v.x *= .6; n.v.z *= .6; }
  }
  // effects
  for (const f of G.fx) {
    f.t += dt;
    if (f.k === 'tracer') { f.m.material.opacity = Math.max(0, .9 - f.t / .07); if (f.t > .07) f.dead = true; }
    else if (f.k === 'spark') { f.v.y -= 9 * dt; f.m.position.addScaledVector(f.v, dt); if (f.t > f.life) f.dead = true; }
    else if (f.k === 'boom') { const s = f.r * (1 - Math.pow(1 - Math.min(1, f.t / .35), 3)); f.m.scale.setScalar(s); f.m.material.opacity = Math.max(0, .9 * (1 - f.t / .55)); if (f.t > .55) f.dead = true; }
  }
  G.fx = G.fx.filter(f => { if (f.dead) { scene.remove(f.m); if (f.own) f.m.material.dispose(); } return !f.dead; });
  G.flashL.intensity = Math.max(0, G.flashL.intensity - dt * 120);
  $('#tLeft').textContent = G.state === 'fight' ? (G.queue.length + G.enemies.length) + ' LEFT' : 'NEXT WAVE ' + Math.max(0, Math.ceil((G.breakUntil - now) / 1000));
  $('#tWave').textContent = 'WAVE ' + Math.max(1, G.wave);
}
function enemyFire(e) {
  const m = new THREE.Mesh(geo.shot, e.T.big || e.T.boss ? mat.shotBig : mat.shot);
  const glow = new THREE.Sprite(new THREE.SpriteMaterial({ map: mat.glowTex, color: e.T.big || e.T.boss ? 0xffa020 : 0xff3355, blending: THREE.AdditiveBlending, depthWrite: false })); glow.scale.setScalar(e.T.big || e.T.boss ? 1.3 : .8); m.add(glow);
  if (e.T.big || e.T.boss) m.scale.setScalar(2);
  e.muzzle.getWorldPosition(m.position);
  const aim = new V((Math.random() - .5) * .5, -.15 + (Math.random() - .5) * .4, (Math.random() - .5) * .5);
  const v = aim.sub(m.position).normalize().multiplyScalar(e.T.boss ? 11 : e.T.big ? 9 : 13);
  scene.add(m); G.shots3.push({ m, v, life: 6, dmg: e.T.dmg, from: m.position.clone() }); sfx.zap();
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
  const Wp = W[w], n = Wp.pellets || 1; G.shots += 1; let any = false, killed = false, head = false;
  camera.getWorldPosition(ray.o);
  const muzzle = new V(.22, -.25, -.7); camera.localToWorld(muzzle);
  for (let i = 0; i < n; i++) {
    const spr = Wp.spread * (arsenal.scoped ? .35 : 1);
    ray.d.set((Math.random() - .5) * 2 * spr, (Math.random() - .5) * 2 * spr, -1).normalize().transformDirection(camera.matrixWorld);
    let best = 1e9, hit = null, isHead = false, proj = null;
    for (const e of G.enemies) {
      for (const h of e.hits) {
        const c = tmp.copy(h.o).applyMatrix4(e.g.matrixWorld), r = h.r * e.g.scale.x;
        const t = raySphere(c, r); if (t > 0 && t < best) { best = t; hit = e; isHead = !!h.head; proj = null; }
      }
    }
    for (const s of G.shots3) { const t = raySphere(s.m.position, .4 * s.m.scale.x); if (t > 0 && t < best) { best = t; hit = null; proj = s; } }
    const end = ray.o.clone().addScaledVector(ray.d, hit || proj ? best : 60);
    if (i < 3) tracer(muzzle, end);
    if (proj) { proj.dead = true; sparks(end, 6, mat.spark); addScore(10); any = true; continue; }
    if (hit) {
      any = true; head = head || isHead;
      let dmg = Wp.solo * (isHead ? 2 : 1); if (w === 'shotgun' && best > 12) dmg *= .5;
      hit.hp -= dmg; sparks(end, isHead ? 10 : 5, isHead ? mat.sparkB : mat.spark);
      hit.meshes.forEach(o => o.material = mat.flash); hit.flashT = performance.now() + 50; hit.hitT = performance.now();
      const sp = end.clone().project(camera); hud.floatText((sp.x + 1) / 2 * innerWidth, (1 - sp.y) / 2 * innerHeight, Math.round(dmg), isHead ? 'crit' : '');
      if (hit.hp <= 0 && hit.alive) { hit.alive = false; killed = true; kill(hit); }
    }
  }
  if (any) { G.hits++; hud.hitMarker(killed ? 'kill' : head ? 'head' : 'hit'); }
}
function kill(e) {
  explode(e.g.position.clone().add(new V(0, e.T.fly ? 0 : 1.2 * e.g.scale.y, 0)), false, e.T.boss ? 3 : e.T.big ? 1.8 : 1);
  G.kills++; G.combo = performance.now() < G.comboT ? Math.min(5, G.combo + 1) : 1; G.comboT = performance.now() + 3000;
  addScore(e.T.score);
  if (e.T.boss) { $('#boss').classList.remove('on'); hud.banner('TITAN DOWN', '+' + e.T.score * G.combo, 2400); }
}
function addScore(s) {
  G.score += s * G.combo; $('#tScore').textContent = G.score.toLocaleString();
  const c = $('#combo'); c.textContent = G.combo > 1 ? 'x' + G.combo : ''; c.classList.toggle('on', G.combo > 1);
}
function tracer(a, b) {
  const m = new THREE.Mesh(geo.tracer, mat.tracer.clone()); const len = a.distanceTo(b);
  m.scale.set(.018, .018, len); m.position.copy(a).lerp(b, .5); m.lookAt(b); scene.add(m); G.fx.push({ k: 'tracer', m, t: 0, own: true });
  G.flashL.position.copy(a); G.flashL.intensity = Math.max(G.flashL.intensity, 4);
}
function sparks(p, n, m) {
  for (let i = 0; i < n; i++) { const s = new THREE.Mesh(geo.spark, m); s.position.copy(p); scene.add(s); G.fx.push({ k: 'spark', m: s, t: 0, life: .25 + Math.random() * .25, v: new V((Math.random() - .5) * 6, Math.random() * 4, (Math.random() - .5) * 6) }); }
}
function throwNade() {
  const m = new THREE.Mesh(geo.sph, mat.nade); m.scale.set(.09, .12, .09);
  const p = new V(.2, -.2, -.5); camera.localToWorld(p); m.position.copy(p);
  camera.getWorldDirection(tmp); const v = tmp.clone().multiplyScalar(15); v.y += 4.5;
  scene.add(m); G.nades.push({ m, v });
}
function explode(p, player, size = 1) {
  const m = new THREE.Mesh(geo.sph, mat.boom.clone()); m.position.copy(p); m.scale.setScalar(.1); scene.add(m);
  G.fx.push({ k: 'boom', m, t: 0, r: (player ? NADE.radius * .8 : 1.6) * size, own: true });
  sparks(p, player ? 26 : 14, mat.spark); G.flashL.position.copy(p); G.flashL.intensity = 14;
  sfx.boom(); vib(player ? 120 : 50);
  const sp = p.clone().project(camera); if (sp.z < 1 && player) { document.body.classList.remove('shake'); void document.body.offsetWidth; document.body.classList.add('shake'); }
  if (!player) return;
  let k = 0;
  for (const e of G.enemies) {
    const c = e.g.position.clone(); if (!e.T.fly) c.y += 1.2 * e.g.scale.y;
    const d = c.distanceTo(p); if (d > NADE.radius + (e.T.boss ? 2 : 0)) continue;
    const dmg = NADE.solo * (1 - d / (NADE.radius + 2)); e.hp -= dmg; e.hitT = performance.now();
    if (e.hp <= 0 && e.alive) { e.alive = false; k++; kill(e); }
  }
  for (const s of G.shots3) if (s.m.position.distanceTo(p) < NADE.radius) s.dead = true;
  if (k) hud.hitMarker('kill');
  if (p.length() < 3 && G.mode !== 'training') damagePlayer(25, p);
}

/* ---------- overlays: edge arrows, radar, enemy bars ---------- */
const edges = [], bars = [];
function pool(arr, cls, parent) { return i => { if (!arr[i]) { const d = document.createElement('div'); d.className = cls; $(parent).appendChild(d); arr[i] = d; } return arr[i]; }; }
const edgeEl = pool(edges, 'edge', '#edges'), barEl = pool(bars, 'ebar', '#edges');
function overlays() {
  const W2 = innerWidth / 2, H2 = innerHeight / 2, now = performance.now(); let ei = 0, bi = 0;
  const rc = $('#radar'), x = rc.getContext('2d'), rs = rc.width = rc.height = 180; x.clearRect(0, 0, rs, rs);
  const yaw = camYaw();
  x.strokeStyle = 'rgba(46,242,255,.35)'; x.lineWidth = 2; [30, 60, 88].forEach(r => { x.beginPath(); x.arc(90, 90, r, 0, 7); x.stroke(); });
  x.fillStyle = 'rgba(46,242,255,.18)'; x.beginPath(); x.moveTo(90, 90); x.arc(90, 90, 88, -Math.PI / 2 - .55, -Math.PI / 2 + .55); x.fill();
  for (const e of G.enemies) {
    const p = e.g.position, a = Math.atan2(-p.x, -p.z) - yaw, dist = Math.hypot(p.x, p.z), r = Math.min(86, dist / 40 * 88);
    x.fillStyle = e.T.boss ? '#ffb627' : e.T.kamikaze ? '#ff8a1f' : '#ff3b5c'; x.beginPath(); x.arc(90 - Math.sin(a) * r, 90 - Math.cos(a) * r, e.T.boss ? 8 : 5, 0, 7); x.fill();
    const c = tmp.copy(p); if (!e.T.fly) c.y += 1.2 * e.g.scale.y; const s = c.project(camera);
    const on = s.z < 1 && Math.abs(s.x) < .95 && Math.abs(s.y) < .95;
    if (!on && ei < 14) {
      let dx = s.x, dy = s.y; if (s.z > 1) { dx = -dx; dy = -dy; }
      const ang = Math.atan2(-dy, dx), rx = W2 - 34, ry = H2 - 90, k = Math.min(rx / Math.abs(Math.cos(ang) || 1e-6), ry / Math.abs(Math.sin(ang) || 1e-6));
      const el = edgeEl(ei++); el.style.display = 'block'; el.style.transform = `translate(${W2 + Math.cos(ang) * k}px,${H2 + Math.sin(ang) * k}px) rotate(${ang}rad)`;
      el.style.setProperty('--c', e.T.boss ? '#ffb627' : e.T.kamikaze ? '#ff8a1f' : '#ff3b5c'); el.style.opacity = Math.max(.35, 1 - dist / 40);
    }
    if (on && (now - e.hitT < 2500 || e.T.big) && !e.T.boss && bi < 12) {
      const tp = tmp.copy(p); tp.y += (e.T.fly ? .5 : 2.5 * e.g.scale.y); const q = tp.project(camera);
      const el = barEl(bi++); el.style.display = 'block'; el.style.transform = `translate(${(q.x + 1) * W2}px,${(1 - q.y) * H2}px)`; el.style.setProperty('--p', Math.max(0, e.hp / e.max));
    }
    if (e.T.boss) $('#bossf').style.width = Math.max(0, e.hp / e.max * 100) + '%';
  }
  for (let i = ei; i < edges.length; i++) edges[i].style.display = 'none';
  for (let i = bi; i < bars.length; i++) bars[i].style.display = 'none';
  // damage direction
  G.dirs = G.dirs.filter(d => now - d.t < 900);
  $('#dmgdir').innerHTML = G.dirs.map(d => `<i style="transform:rotate(${-d.a}rad);opacity:${1 - (now - d.t) / 900}"></i>`).join('');
}

function gameOver() {
  G.over = true; hud.cancelActions(); sfx.die(); vib(500);
  const best = store.get('tt2-best', { score: 0, wave: 0 }), nb = G.score > best.score;
  if (nb || G.wave > best.wave) store.set('tt2-best', { score: Math.max(best.score, G.score), wave: Math.max(best.wave, G.wave) });
  const acc = G.shots ? Math.round(G.hits / G.shots * 100) : 0;
  $('#oTitle').textContent = nb ? 'NEW HIGH SCORE' : 'YOU WERE TAKEN DOWN';
  $('#oStats').innerHTML = [['Score', G.score.toLocaleString()], ['Wave', G.wave], ['Kills', G.kills], ['Accuracy', acc + '%'], ['Best', Math.max(best.score, G.score).toLocaleString()]].map(([k, v]) => `<div><span>${k}</span><b>${v}</b></div>`).join('');
  setTimeout(() => { cancelAnimationFrame(raf); show('over'); }, 1400);
}
