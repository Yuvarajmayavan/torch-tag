// First-person guns (Quaternius CC0 models) with gloved hands, recoil, reload, ADS, muzzle flash + menu showcase.
import * as THREE from 'three';
import { instance, envFor, quality } from './assets.js';
import { settings } from './ui.js';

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
// opts.shared: render into another renderer (solo) instead of owning a canvas (saves battery: one GPU context)
export function createViewmodel(canvas, opts = {}) {
  let R = null;
  if (!opts.shared) {
    const q = quality(settings.gfx);
    R = new THREE.WebGLRenderer({ canvas, alpha: true, antialias: q.aa, powerPreference: 'default' });
    R.setPixelRatio(q.dpr); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.1;
  }
  const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(52, 1, .01, 10);
  if (R) scene.environment = envFor(R);
  scene.add(new THREE.HemisphereLight(0xffffff, 0x404858, .7));
  const dl = new THREE.DirectionalLight(0xffffff, 1.5); dl.position.set(1, 2, 1.5); scene.add(dl);
  const flashL = new THREE.PointLight(0xffb060, 0, 2.5); scene.add(flashL);
  const rig = new THREE.Group(); scene.add(rig);
  const c = document.createElement('canvas'); c.width = c.height = 128; const x = c.getContext('2d');
  for (let i = 0; i < 7; i++) { x.save(); x.translate(64, 64); x.rotate(i / 7 * Math.PI * 2); const g2 = x.createLinearGradient(0, 0, 60, 0); g2.addColorStop(0, 'rgba(255,240,200,1)'); g2.addColorStop(1, 'rgba(255,120,20,0)'); x.fillStyle = g2; x.beginPath(); x.moveTo(0, -7); x.lineTo(62, 0); x.lineTo(0, 7); x.fill(); x.restore(); }
  const gr = x.createRadialGradient(64, 64, 0, 64, 64, 40); gr.addColorStop(0, '#fff'); gr.addColorStop(.4, 'rgba(255,210,120,.9)'); gr.addColorStop(1, 'rgba(255,120,30,0)'); x.fillStyle = gr; x.fillRect(0, 0, 128, 128);
  const flash = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), blending: THREE.AdditiveBlending, depthWrite: false, depthTest: false, transparent: true }));
  let gun = null, w = 'rifle', kick = 0, kickV = 0, adsA = 0, adsT = 0, rel = null, flashT = 0, raf = 0, last = performance.now(), pump = 0, want = 'rifle', lastDraw = 0;
  const sway = { x: 0, y: 0 }, swayT = { x: 0, y: 0 };
  async function setWeapon(name) {
    want = name; const g = await buildGun(name); if (want !== name) return;
    if (gun) rig.remove(gun); gun = g; w = name; rig.add(gun); gun.add(flash); flash.position.copy(gun.userData.muzzle); flash.visible = false; rel = null;
  }
  function resize() {
    const W = (canvas && canvas.clientWidth) || innerWidth, H = (canvas && canvas.clientHeight) || innerHeight;
    if (R) R.setSize(W, H, false); cam.aspect = W / H; cam.fov = cam.aspect < 1 ? 68 : 50; cam.updateProjectionMatrix();
  }
  addEventListener('resize', resize);
  function update() {
    const now = performance.now(), dt = Math.min(.05, (now - last) / 1000); last = now;
    if (!gun) return false;
    kickV += (-kick * 220 - kickV * 22) * dt; kick += kickV * dt;
    adsA += (adsT - adsA) * Math.min(1, dt * 14);
    sway.x += (swayT.x - sway.x) * Math.min(1, dt * 8); sway.y += (swayT.y - sway.y) * Math.min(1, dt * 8); swayT.x *= .9; swayT.y *= .9;
    const t = now / 1000, bob = (1 - adsA) * .004, portrait = cam.aspect < 1;
    const hip = portrait ? new V(.12, -.15, -.7) : new V(.2, -.14, -.74), ads = new V(0, -.016, -.36);
    const p = hip.lerp(ads, adsA);
    p.x += Math.sin(t * 1.3) * bob + sway.x * (1 - adsA * .7); p.y += Math.sin(t * 2.6) * bob * .6 + sway.y * (1 - adsA * .7); p.z += kick * .06;
    let rx = kick * .09 + (1 - adsA) * .02, ry = (1 - adsA) * .09, rz = (1 - adsA) * -.05;
    if (rel) {
      const k = Math.min(1, (now - rel.t0) / rel.dur), sN = Math.sin(k * Math.PI);
      rx += -.4 * sN; rz += .5 * sN; p.y -= .08 * sN; p.z += .05 * sN;
      if (k >= 1) rel = null;
    }
    if (w === 'shotgun' && gun.userData.fore) { pump *= .88; gun.userData.fore.position.z = gun.userData.muzzle.z * .55 + pump * .08; }
    rig.position.copy(p); rig.rotation.set(rx, ry, rz);
    flash.visible = now < flashT; flashL.intensity = flash.visible ? 4 : 0;
    if (flash.visible) { flash.scale.setScalar((.13 + Math.random() * .07) * (w === 'shotgun' ? 1.4 : 1)); flash.material.rotation = Math.random() * 6; flash.getWorldPosition(flashL.position); }
    return true;
  }
  function frame() {
    raf = requestAnimationFrame(frame);
    const q = quality(settings.gfx), now = performance.now();
    if (q.fps < 60 && now - lastDraw < 1000 / q.fps - 2) return; lastDraw = now;
    if (update()) R.render(scene, cam);
  }
  return {
    setWeapon, resize, scene, cam, update,
    start() { resize(); setWeapon(w); if (R) { cancelAnimationFrame(raf); last = performance.now(); frame(); } },
    stop() { cancelAnimationFrame(raf); raf = 0; if (R) R.clear(); },
    fire(k = 1) { kick = 0; kickV = 1.6 * k + Math.random() * .3; flashT = performance.now() + 50; if (w === 'shotgun') setTimeout(() => pump = 1, 250); },
    reload(ms) { rel = { t0: performance.now(), dur: ms }; },
    ads(on) { adsT = on ? 1 : 0; },
    swayBy(dx, dy) { swayT.x = Math.max(-.04, Math.min(.04, swayT.x - dx * .02)); swayT.y = Math.max(-.03, Math.min(.03, swayT.y + dy * .02)); },
    muzzleNDC() { if (!gun) return { x: .35, y: -.45 }; const v = gun.userData.muzzle.clone(); gun.localToWorld(v); v.project(cam); return { x: v.x, y: v.y }; }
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
