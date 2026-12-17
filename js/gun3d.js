// First-person guns (Quaternius CC0 models) with gloved hands, recoil, reload, ADS, muzzle flash + menu showcase.
import * as THREE from 'three';
import { instance, envFor, quality } from './assets.js';
import { settings } from './ui.js';
import { sfx } from './audio.js';

const V = THREE.Vector3;
const MODEL = { rifle: ['Gun_Rifle', -Math.PI / 2, .78], shotgun: ['Gun_Shotgun', Math.PI / 2, .82], sniper: ['Gun_Sniper', -Math.PI / 2, 1.02] };
const glove = new THREE.MeshStandardMaterial({ color: 0x1d2128, roughness: .85, metalness: .05 });
const sleeve = new THREE.MeshStandardMaterial({ color: 0x2c3a50, roughness: .9 });
const cyl = new THREE.CylinderGeometry(1, 1, 1, 14), box = new THREE.BoxGeometry(1, 1, 1);

// gun group: muzzle points -Z, sight line at y = 0, receiver at z = 0
const built = {};
export function buildGun(w, hands = true) {
  const key = w + (hands ? 'h' : '');
  return built[key] || (built[key] = (async () => {
    const [name, rotY, len] = MODEL[w]; const { root } = await instance(name);
    const inner = new THREE.Group(); inner.add(root); root.rotation.y = rotY;
    let bb = new THREE.Box3().setFromObject(inner); const s = len / (bb.max.z - bb.min.z); root.scale.multiplyScalar(s);
    inner.updateMatrixWorld(true); bb = new THREE.Box3().setFromObject(inner);
    // sample vertices: muzzle height (front 4%) and sight height (top over middle 50%)
    const L = bb.max.z - bb.min.z, pts = [], v = new V();
    inner.traverse(o => { if (o.isMesh) { const p = o.geometry.attributes.position; for (let i = 0; i < p.count; i += 3) { v.fromBufferAttribute(p, i).applyMatrix4(o.matrixWorld); pts.push(v.x, v.y, v.z); } } });
    let my = 0, mn = 0, top = -1e9;
    for (let i = 0; i < pts.length; i += 3) { const y = pts[i + 1], z = pts[i + 2];
      if (z < bb.min.z + L * .04) { my += y; mn++; }
      if (z > bb.min.z + L * .3 && z < bb.min.z + L * .75) top = Math.max(top, y); }
    const muzzleY = mn ? my / mn : (bb.min.y + bb.max.y) / 2, sightY = top, rz = bb.min.z + L * .66;
    const g = new THREE.Group(); g.add(inner); inner.position.set(-(bb.min.x + bb.max.x) / 2, -sightY, -rz);
    const muzzle = new V(0, muzzleY - sightY, bb.min.z - rz);
    const gripZ = (bb.min.z + L * .8) - rz, gripY = (bb.min.y - sightY) * .55;
    let fore = null;
    if (hands) {
      const hand = (x, y, z, rx, ry, rz2, slv) => { const h = new THREE.Group(); h.position.set(x, y, z); h.rotation.set(rx, ry, rz2); g.add(h);
        const m = new THREE.Mesh(box, glove); m.scale.set(.06, .055, .095); h.add(m);
        const f = new THREE.Mesh(box, glove); f.scale.set(.05, .02, .06); f.position.set(-.02, .028, -.03); h.add(f);
        const a = new THREE.Mesh(cyl, sleeve); a.scale.set(.038, slv, .038); a.rotation.x = Math.PI / 2; a.position.set(0, -.015, slv / 2 + .03); h.add(a); return h; };
      hand(.012, gripY, gripZ, -.45, .1, .15, .38);
      fore = hand(-.012, muzzleY - sightY - .045, muzzle.z * .55, .15, .5, -.6, .45);
    }
    g.userData = { muzzle, len, fore };
    return g;
  })());
}

/* ---------- first-person view model ---------- */
// small textures made in code (no downloads)
function canvasTex(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t; }
let VTX = null;
function vmTextures() {
  if (VTX) return VTX;
  VTX = {};
  // front view of the flash: hot core with 7 star points
  VTX.star = canvasTex(128, 128, x => {
    for (let i = 0; i < 7; i++) { x.save(); x.translate(64, 64); x.rotate(i / 7 * Math.PI * 2 + Math.random() * .3); const g2 = x.createLinearGradient(0, 0, 60, 0); g2.addColorStop(0, 'rgba(255,240,200,1)'); g2.addColorStop(1, 'rgba(255,120,20,0)'); x.fillStyle = g2; x.beginPath(); x.moveTo(0, -7); x.lineTo(44 + Math.random() * 18, 0); x.lineTo(0, 7); x.fill(); x.restore(); }
    const gr = x.createRadialGradient(64, 64, 0, 64, 64, 40); gr.addColorStop(0, '#fff'); gr.addColorStop(.4, 'rgba(255,210,120,.9)'); gr.addColorStop(1, 'rgba(255,120,30,0)'); x.fillStyle = gr; x.fillRect(0, 0, 128, 128);
  });
  // side view of the flash: a flame cone, white at the muzzle (bottom of the texture), ragged orange tip
  VTX.flame = canvasTex(64, 128, x => {
    for (let i = 0; i < 9; i++) {
      const cy = 118 - i * 12 - Math.random() * 6, r = 26 - i * 2.4, g = x.createRadialGradient(32, cy, 0, 32, cy, r);
      g.addColorStop(0, i < 3 ? 'rgba(255,250,230,.95)' : 'rgba(255,200,110,.75)'); g.addColorStop(.6, 'rgba(255,140,40,.35)'); g.addColorStop(1, 'rgba(255,90,10,0)');
      x.fillStyle = g; x.fillRect(0, 0, 64, 128);
    }
  });
  VTX.smoke = canvasTex(64, 64, x => { for (let i = 0; i < 14; i++) { const r = 8 + Math.random() * 14, px = 32 + (Math.random() - .5) * 26, py = 32 + (Math.random() - .5) * 26, g = x.createRadialGradient(px, py, 0, px, py, r); g.addColorStop(0, 'rgba(255,255,255,.35)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64); } });
  return VTX;
}
const brass = new THREE.MeshStandardMaterial({ color: 0xd4a548, metalness: 1, roughness: .28 });
const hull = new THREE.MeshStandardMaterial({ color: 0xb3241c, metalness: .1, roughness: .45 });
const shellGeo = new THREE.CylinderGeometry(1, 1, 1, 8); shellGeo.rotateZ(Math.PI / 2);   // axis along X
const SHELL = { rifle: [.0045, .024, brass], shotgun: [.0085, .03, hull], sniper: [.0055, .036, brass] };
// ejection port on the right of the receiver (gun space: sight line y = 0, receiver z = 0, muzzle -Z)
const PORT = { rifle: [.022, -.03, -.06], shotgun: [.026, -.035, -.09], sniper: [.022, -.03, -.03] };
const FLASH = { rifle: [.13, .2, 45], shotgun: [.19, .3, 70], sniper: [.17, .3, 65] };   // star size, flame length, ms
const bump = (k, c, w) => { const x = (k - c) / w; return Math.exp(-x * x); };

// opts.shared: render into another renderer (solo) instead of owning a canvas (saves battery: one GPU context)
export function createViewmodel(canvas, opts = {}) {
  let R = null, q = quality(settings.gfx);
  if (!opts.shared) {
    R = new THREE.WebGLRenderer({ canvas, alpha: true, antialias: q.aa, powerPreference: 'default' });
    R.setPixelRatio(q.dpr); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.1;
  }
  const T = vmTextures();
  const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(52, 1, .01, 10);
  if (R) scene.environment = envFor(R);
  scene.add(new THREE.HemisphereLight(0xffffff, 0x404858, .7));
  const dl = new THREE.DirectionalLight(0xfff2e0, 1.5); dl.position.set(1, 2, 1.5); scene.add(dl);
  const rimL = new THREE.DirectionalLight(0x8fc8ff, 1.1); rimL.position.set(-1.5, .8, -2); scene.add(rimL);   // cool edge light on the gun's far side
  const flashL = new THREE.PointLight(0xffb060, 0, 2.5); scene.add(flashL);
  const rig = new THREE.Group(); scene.add(rig);
  const add = map => ({ map, blending: THREE.AdditiveBlending, depthWrite: false, depthTest: false, transparent: true, toneMapped: false });
  const flash = new THREE.Sprite(new THREE.SpriteMaterial(add(T.star))); flash.renderOrder = 10;
  // two crossed flame planes along the barrel: the flash has length and volume, not just a flat star
  const flameMat = new THREE.MeshBasicMaterial({ ...add(T.flame), side: THREE.DoubleSide });
  const fgeo = new THREE.PlaneGeometry(1, 1); fgeo.translate(0, .5, 0); fgeo.rotateX(-Math.PI / 2);   // base at the muzzle, length along -Z
  const flame = new THREE.Group(); flame.renderOrder = 10;
  for (let i = 0; i < 2; i++) { const m = new THREE.Mesh(fgeo, flameMat); m.rotation.z = i * Math.PI / 2; m.renderOrder = 10; flame.add(m); }
  // pooled muzzle smoke and spent casings (live in the scene, not on the gun, so they drift free of recoil)
  const smoke = [], shells = [];
  for (let i = 0; i < 10; i++) { const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.smoke, color: 0xc8c8cc, transparent: true, depthWrite: false, toneMapped: false })); s.visible = false; scene.add(s); smoke.push({ s, t: 9, life: 1, v: new V() }); }
  for (let i = 0; i < 12; i++) { const m = new THREE.Mesh(shellGeo, brass); m.visible = false; scene.add(m); shells.push({ m, t: 9, v: new V(), w: new V() }); }
  let si = 0, hi = 0;
  let gun = null, w = 'rifle', kick = 0, kickV = 0, adsA = 0, adsT = 0, rel = null, flashT0 = -1e9, raf = 0, last = performance.now(), pump = 0, want = 'rifle', lastDraw = 0, raiseT = -1e9, shotN = 0;
  let pitch = 0, pitchV = 0, yaw = 0, yawV = 0, roll = 0, rollV = 0, pumpAt = 0, ejectAt = 0, boltAt = 0;
  const sway = { x: 0, y: 0 }, swayT = { x: 0, y: 0 }, hip = new V(), hipP = new V(.12, -.15, -.7), hipL = new V(.2, -.14, -.74), ADS = new V(0, -.016, -.36), tv = new V(), tq = new THREE.Quaternion();
  async function setWeapon(name) {
    want = name; const g = await buildGun(name); if (want !== name) return;
    if (gun) rig.remove(gun); gun = g; w = name; rig.add(gun);
    gun.add(flash); flash.position.copy(gun.userData.muzzle); flash.visible = false;
    gun.add(flame); flame.position.copy(gun.userData.muzzle); flame.visible = false;
    rel = null; pumpAt = ejectAt = boltAt = 0; raiseT = performance.now();     // new weapon comes up from below
  }
  function resize() {
    const W = (canvas && canvas.clientWidth) || innerWidth, H = (canvas && canvas.clientHeight) || innerHeight;
    if (R) R.setSize(W, H, false); cam.aspect = W / H; cam.fov = cam.aspect < 1 ? 68 : 50; cam.updateProjectionMatrix();
  }
  addEventListener('resize', resize);
  function muzzleWorld(out) { out.copy(gun.userData.muzzle); return gun.localToWorld(out); }
  function puff(big) {
    if (q.fx < .8) return;
    const p = smoke[si++ % smoke.length]; muzzleWorld(p.s.position); p.t = 0; p.life = big ? 1.1 : .75; p.big = big;
    p.v.set((Math.random() - .5) * .04, .05 + Math.random() * .05, -.05 - Math.random() * .05); p.s.visible = true; p.s.material.rotation = Math.random() * 6;
  }
  function eject() {
    if (!gun || q.fx < .8) return;
    const [r, l, mat] = SHELL[w], s = shells[hi++ % shells.length], pt = PORT[w];
    s.m.material = mat; s.m.scale.set(l, r, r); s.t = 0; s.m.visible = true; sfx.casing();
    s.m.position.set(pt[0], pt[1], pt[2]); gun.localToWorld(s.m.position);
    rig.getWorldQuaternion(tq); s.m.quaternion.copy(tq);
    s.v.set(1.1 + Math.random() * .5, 1 + Math.random() * .5, .15 + Math.random() * .2).applyQuaternion(tq);
    s.w.set((Math.random() - .5) * 30, (Math.random() - .5) * 30, 10 + Math.random() * 20);
  }
  function spring(x, v, k, d, dt) { return v + (-x * k - v * d) * dt; }
  function update() {
    const now = performance.now(), dt = Math.min(.05, (now - last) / 1000); last = now;
    if (!gun) return false;
    // recoil: springs for push-back, muzzle climb, a random yaw and a roll; the gun snaps back with a little overshoot
    kickV = spring(kick, kickV, 220, 20, dt); kick += kickV * dt;
    pitchV = spring(pitch, pitchV, 240, 18, dt); pitch += pitchV * dt;
    yawV = spring(yaw, yawV, 200, 18, dt); yaw += yawV * dt;
    rollV = spring(roll, rollV, 200, 16, dt); roll += rollV * dt;
    adsA += (adsT - adsA) * Math.min(1, dt * 14);
    sway.x += (swayT.x - sway.x) * Math.min(1, dt * 8); sway.y += (swayT.y - sway.y) * Math.min(1, dt * 8); swayT.x *= .9; swayT.y *= .9;
    const t = now / 1000, bob = (1 - adsA) * .004, portrait = cam.aspect < 1, steady = 1 - adsA * .55;
    const p = hip.copy(portrait ? hipP : hipL).lerp(ADS, adsA);
    p.x += Math.sin(t * 1.3) * bob + sway.x * (1 - adsA * .7); p.y += Math.sin(t * 2.6) * bob * .6 + sway.y * (1 - adsA * .7); p.z += kick * .8 * steady;
    let rx = pitch * steady + (1 - adsA) * .02, ry = yaw * steady + (1 - adsA) * .09, rz = roll * steady + (1 - adsA) * -.05;
    // reload: tilt in, magazine out (drop), magazine in (bump), charging handle (pull back), tilt out
    if (rel) {
      const k = Math.min(1, (now - rel.t0) / rel.dur), tilt = Math.min(1, k / .15, (1 - k) / .15);
      const ts = tilt * tilt * (3 - 2 * tilt);
      rx += -.38 * ts + .1 * bump(k, .58, .035); rz += .48 * ts; p.y -= .07 * ts + .03 * bump(k, .3, .06) - .02 * bump(k, .58, .035); p.z += .04 * ts + .05 * bump(k, .8, .045);
      rz -= .12 * bump(k, .8, .05);
      if (k >= 1) rel = null;
    }
    // weapon raise after a swap
    if (now - raiseT < 360) { const k = (now - raiseT) / 360, e = 1 - Math.pow(1 - k, 3); p.y -= (1 - e) * .24; rx -= (1 - e) * .7; rz += (1 - e) * .3; }
    // shotgun pump / sniper bolt cycle after the shot
    if (pumpAt && now >= pumpAt) { pumpAt = 0; pump = 1; }
    if (boltAt && now >= boltAt) { boltAt = 0; pump = 1; }
    if (w === 'shotgun' && gun.userData.fore) { pump *= Math.pow(.0005, dt); gun.userData.fore.position.z = gun.userData.muzzle.z * .55 + pump * .08; }
    if (w === 'sniper' && pump > .01) { pump *= Math.pow(.002, dt); rz += -.18 * Math.sin(pump * Math.PI); p.z += .03 * Math.sin(pump * Math.PI); }
    if (ejectAt && now >= ejectAt) { ejectAt = 0; eject(); }
    rig.position.copy(p); rig.rotation.set(rx, ry, rz);
    // muzzle flash: bright on the first frame, then shrinks and fades within ~50 ms
    const FL = FLASH[w], fs = FL[0], fl = FL[1], fa = (now - flashT0) / FL[2];
    flash.visible = flame.visible = fa < 1;
    if (fa < 1) {
      const f = 1 - fa * .6;
      flash.scale.setScalar(fs * f * (.85 + Math.random() * .3) * (adsA > .5 ? .75 : 1)); flash.material.rotation = Math.random() * 6; flash.material.opacity = 1 - fa * fa;
      flame.scale.set(fl * .45 * f, fl * .45 * f, fl * f * (.8 + Math.random() * .4)); flame.rotation.z = Math.random() * 3; flameMat.opacity = .9 * (1 - fa * fa);
      flash.getWorldPosition(flashL.position); flashL.intensity = 5 * (1 - fa);
    } else flashL.intensity = 0;
    for (const s of smoke) {
      if (!s.s.visible) continue; s.t += dt; const k = s.t / s.life;
      if (k >= 1) { s.s.visible = false; continue; }
      s.s.position.addScaledVector(s.v, dt); s.v.multiplyScalar(1 - dt * .8);
      s.s.scale.setScalar((s.big ? .05 : .035) + k * (s.big ? .22 : .14)); s.s.material.opacity = (s.big ? .3 : .22) * Math.min(1, s.t * 20) * (1 - k);
    }
    for (const s of shells) {
      if (!s.m.visible) continue; s.t += dt;
      if (s.t > .7) { s.m.visible = false; continue; }
      s.v.y -= 9.8 * dt; s.m.position.addScaledVector(s.v, dt); s.m.rotation.x += s.w.x * dt; s.m.rotation.y += s.w.y * dt; s.m.rotation.z += s.w.z * dt;
    }
    return true;
  }
  function frame() {
    raf = requestAnimationFrame(frame);
    const now = performance.now();
    if (q.fps < 60 && now - lastDraw < 1000 / q.fps - 2) return; lastDraw = now;
    if (update()) R.render(scene, cam);
  }
  return {
    setWeapon, resize, scene, cam, update,
    start() { q = quality(settings.gfx); resize(); setWeapon(w); if (R) { cancelAnimationFrame(raf); last = performance.now(); frame(); } },
    stop() { cancelAnimationFrame(raf); raf = 0; if (R) R.clear(); },
    fire(k = 1) {
      const now = performance.now(), r = () => Math.random() - .5;
      kick = Math.min(kick, .02); kickV += (.9 + Math.random() * .25) * k;
      pitchV += (1.5 + Math.random() * .5) * k; yawV += r() * 1.2 * k; rollV += r() * 2.2 * k;
      flashT0 = now; shotN++;
      if (w === 'rifle') { eject(); if (shotN % 2 === 0) puff(false); }
      else { puff(true); if (w === 'shotgun') { pumpAt = now + 250; ejectAt = now + 330; } else { boltAt = now + 380; ejectAt = now + 520; } }
    },
    reload(ms) { rel = { t0: performance.now(), dur: ms }; },
    ads(on) { adsT = on ? 1 : 0; },
    swayBy(dx, dy) { swayT.x = Math.max(-.04, Math.min(.04, swayT.x - dx * .02)); swayT.y = Math.max(-.03, Math.min(.03, swayT.y + dy * .02)); },
    muzzleNDC() { if (!gun) return { x: .35, y: -.45 }; const v = muzzleWorld(tv); v.project(cam); return { x: v.x, y: v.y }; }
  };
}

/* ---------- menu showcase ---------- */
export function createShowcase(canvas) {
  const q = quality(settings.gfx);
  const R = new THREE.WebGLRenderer({ canvas, alpha: true, antialias: true });
  R.setPixelRatio(Math.min(q.dpr, 1.5)); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.15;
  const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(28, 2, .1, 20); scene.environment = envFor(R);
  cam.position.set(0, .12, 2.4); cam.lookAt(0, 0, 0);
  const k = new THREE.DirectionalLight(0xffffff, 2.2); k.position.set(2, 3, 2); scene.add(k);
  const rim = new THREE.DirectionalLight(0x2ef2ff, 4); rim.position.set(-3, 1, -2); scene.add(rim);
  const holder = new THREE.Group(); scene.add(holder); let cur = null, raf = 0, spin = 0, drag = null, want = null, lastT = 0;
  async function setWeapon(w) {
    want = w; const g = (await buildGun(w, false)).clone(); if (want !== w) return;
    if (cur) holder.remove(cur); cur = g; const bb = new THREE.Box3().setFromObject(cur), s = 1.55 / (bb.max.z - bb.min.z);
    cur.scale.setScalar(s); cur.position.copy(bb.getCenter(new V()).multiplyScalar(-s)); holder.add(cur);
  }
  canvas.addEventListener('pointerdown', e => drag = e.clientX); addEventListener('pointerup', () => drag = null);
  canvas.addEventListener('pointermove', e => { if (drag != null) { spin += (e.clientX - drag) * .01; drag = e.clientX; } });
  function frame(t) {
    raf = requestAnimationFrame(frame);
    if (t - lastT < 32) return; lastT = t;                       // 30 fps is plenty for a turntable
    const W = canvas.clientWidth, H = canvas.clientHeight; if (!W || !H) return;
    if (canvas.width !== Math.round(W * R.getPixelRatio())) { R.setSize(W, H, false); cam.aspect = W / H; cam.updateProjectionMatrix(); }
    if (drag == null) spin += .012;
    holder.rotation.set(.1, Math.PI / 2 + Math.sin(spin) * .7, 0);
    holder.position.y = Math.sin(t / 900) * .015;
    R.render(scene, cam);
  }
  return { setWeapon, start() { cancelAnimationFrame(raf); raf = requestAnimationFrame(frame); }, stop() { cancelAnimationFrame(raf); } };
}
