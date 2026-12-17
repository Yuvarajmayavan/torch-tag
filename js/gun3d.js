// 3D first-person guns (our own designs, built from simple shapes) + the menu showcase.
import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';

const V = THREE.Vector3;
let M = null;
function mats() {
  if (M) return M;
  const S = (c, m = .6, r = .38) => new THREE.MeshStandardMaterial({ color: c, metalness: m, roughness: r });
  M = {
    body: S(0x2a303b, .55, .42), dark: S(0x14171d, .5, .55), white: S(0xdfe6ee, .25, .45), steel: S(0x9aa6b4, .9, .22),
    accent: new THREE.MeshStandardMaterial({ color: 0x2ef2ff, emissive: 0x2ef2ff, emissiveIntensity: 1.6 }),
    glove: S(0x1b1f26, .1, .8), sleeve: S(0x33435c, .05, .85), stripe: S(0x2ef2ff, .1, .6),
    lens: new THREE.MeshPhysicalMaterial({ color: 0x9fe8ff, transparent: true, opacity: .25, roughness: 0, metalness: 0, transmission: 0 }),
    dot: new THREE.MeshBasicMaterial({ color: 0xff2040 })
  };
  return M;
}
const G = { box: new THREE.BoxGeometry(1, 1, 1), cyl: new THREE.CylinderGeometry(1, 1, 1, 18), sph: new THREE.SphereGeometry(1, 16, 12) };
function box(g, m, w, h, d, x, y, z, rx = 0, ry = 0, rz = 0) { const o = new THREE.Mesh(G.box, m); o.scale.set(w, h, d); o.position.set(x, y, z); o.rotation.set(rx, ry, rz); g.add(o); return o; }
function tube(g, m, r, len, x, y, z) { const o = new THREE.Mesh(G.cyl, m); o.scale.set(r, len, r); o.rotation.x = Math.PI / 2; o.position.set(x, y, z); g.add(o); return o; }

function rail(g, z0, len, y) { box(g, M.dark, .03, .012, len, 0, y, z0 - len / 2); for (let z = z0 - .01; z > z0 - len; z -= .022) box(g, M.body, .034, .008, .01, 0, y + .009, z); }
function stock(g0, long) {
  const g = new THREE.Group(); g.name = 'stock'; g0.add(g);
  tube(g, M.dark, .016, .12, 0, .02, .16);
  box(g, M.body, .046, .085, long ? .2 : .16, 0, -.005, long ? .3 : .28);
  box(g, M.white, .048, .03, .1, 0, .025, .27);
  box(g, M.dark, .05, .1, .025, 0, -.01, long ? .41 : .37);
}
function grip(g) { box(g, M.dark, .036, .11, .046, 0, -.07, .06, -.32); box(g, M.dark, .006, .03, .06, 0, -.04, .0); }
function redDot(g, y, z) {
  box(g, M.dark, .03, .016, .06, 0, y, z);
  box(g, M.body, .006, .045, .05, -.018, y + .03, z); box(g, M.body, .006, .045, .05, .018, y + .03, z); box(g, M.body, .042, .008, .05, 0, y + .055, z);
  const l = new THREE.Mesh(new THREE.PlaneGeometry(.03, .036), M.lens); l.position.set(0, y + .032, z - .02); g.add(l);
  const d = new THREE.Mesh(G.sph, M.dot); d.scale.setScalar(.0016); d.position.set(0, y + .032, z - .021); g.add(d);
  return y + .032;                                  // sight line height
}

export function buildGun(w) {
  mats(); const g = new THREE.Group(), parts = { sight: .1, muzzle: new V(), mag: null, pump: null };
  if (w === 'rifle') {
    box(g, M.body, .046, .07, .22, 0, 0, 0); box(g, M.white, .048, .03, .2, 0, -.018, -.005);
    box(g, M.body, .05, .05, .28, 0, .055, -.03); rail(g, .1, .42, .087);
    box(g, M.body, .058, .062, .27, 0, .05, -.29);
    for (let i = 0; i < 5; i++) box(g, M.dark, .06, .012, .03, 0, .045, -.2 - i * .045);
    box(g, M.accent, .061, .004, .2, 0, .07, -.28);
    tube(g, M.steel, .011, .2, 0, .05, -.5); tube(g, M.dark, .018, .07, 0, .05, -.62);
    parts.mag = new THREE.Group(); g.add(parts.mag);
    box(parts.mag, M.dark, .034, .07, .07, 0, -.065, -.07); box(parts.mag, M.dark, .034, .06, .07, 0, -.125, -.085, .22); box(parts.mag, M.white, .036, .05, .068, 0, -.175, -.108, .38);
    grip(g); stock(g, false); box(g, M.steel, .02, .012, .03, .03, .07, .05);
    parts.sight = redDot(g, .1, -.02); parts.muzzle.set(0, .05, -.66);
  } else if (w === 'shotgun') {
    box(g, M.body, .05, .08, .3, 0, .01, -.02); box(g, M.white, .052, .028, .26, 0, -.02, -.02);
    rail(g, .08, .3, .058);
    tube(g, M.steel, .019, .5, 0, .04, -.42); tube(g, M.dark, .015, .42, 0, .0, -.36);
    parts.pump = new THREE.Group(); g.add(parts.pump);
    box(parts.pump, M.dark, .06, .055, .18, 0, .005, -.36); for (let i = 0; i < 6; i++) box(parts.pump, M.body, .062, .006, .012, 0, .005, -.29 - i * .025);
    box(g, M.accent, .053, .004, .14, 0, .045, -.06);
    for (let i = 0; i < 4; i++) tube(g, M.accent, .006, .03, .03, -.01 - i * .0, -.05 - i * .035);
    grip(g); stock(g, false); tube(g, M.dark, .022, .04, 0, .04, -.68);
    parts.sight = redDot(g, .07, -.04); parts.muzzle.set(0, .04, -.7);
  } else {
    box(g, M.body, .05, .075, .3, 0, 0, -.02); box(g, M.white, .052, .03, .28, 0, -.02, -.02);
    box(g, M.body, .056, .06, .3, 0, .04, -.32); box(g, M.accent, .057, .004, .26, 0, .065, -.32);
    tube(g, M.steel, .012, .48, 0, .04, -.68); tube(g, M.dark, .02, .09, 0, .04, -.95);
    parts.mag = new THREE.Group(); g.add(parts.mag); box(parts.mag, M.dark, .032, .07, .07, 0, -.07, -.06);
    box(g, M.dark, .028, .02, .08, 0, .085, -.02); box(g, M.dark, .028, .02, .02, 0, .1, .0); box(g, M.dark, .028, .02, .02, 0, .1, -.09);
    tube(g, M.dark, .024, .26, 0, .125, -.05); tube(g, M.dark, .032, .05, 0, .125, -.19); tube(g, M.dark, .03, .04, 0, .125, .1);
    const l = new THREE.Mesh(new THREE.CircleGeometry(.02, 20), M.lens); l.position.set(0, .125, -.216); l.rotation.y = Math.PI; g.add(l);
    box(g, M.steel, .05, .01, .01, .035, .03, .06); const k = new THREE.Mesh(G.sph, M.steel); k.scale.setScalar(.012); k.position.set(.06, .03, .06); g.add(k);
    grip(g); stock(g, true);
    parts.sight = .125; parts.muzzle.set(0, .04, -1);
  }
  // hands + sleeves
  const hand = (x, y, z, rx, ry, rz) => { const h = new THREE.Group(); h.position.set(x, y, z); h.rotation.set(rx, ry, rz); g.add(h); box(h, M.glove, .07, .06, .1, 0, 0, 0); box(h, M.glove, .03, .02, .08, -.028, .03, -.02); tube(h, M.sleeve, .042, .42, 0, -.02, .26); return h; };
  hand(.028, -.08, .07, -.35, .15, .2);
  hand(-.01, -.01, w === 'sniper' ? -.3 : -.3, .1, .35, -.5);
  if (parts.pump) parts.pumpHand = g.children[g.children.length - 1];
  return { g, parts };
}

function env(R, scene) { const pm = new THREE.PMREMGenerator(R); scene.environment = pm.fromScene(new RoomEnvironment(R), .04).texture; }

/* ---------- first-person view model ---------- */
export function createViewmodel(canvas) {
  const R = new THREE.WebGLRenderer({ canvas, alpha: true, antialias: true });
  R.setPixelRatio(Math.min(devicePixelRatio, 2)); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.1;
  const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(55, 1, .01, 10); env(R, scene);
  scene.add(new THREE.HemisphereLight(0xffffff, 0x404858, .8));
  const dl = new THREE.DirectionalLight(0xffffff, 1.4); dl.position.set(1, 2, 1); scene.add(dl);
  const flashL = new THREE.PointLight(0xffb060, 0, 2); scene.add(flashL);
  const rig = new THREE.Group(); scene.add(rig);
  const c = document.createElement('canvas'); c.width = c.height = 64; const x = c.getContext('2d');
  const gr = x.createRadialGradient(32, 32, 0, 32, 32, 32); gr.addColorStop(0, '#fff'); gr.addColorStop(.25, '#ffd27a'); gr.addColorStop(.6, 'rgba(255,120,30,.5)'); gr.addColorStop(1, 'rgba(255,80,0,0)'); x.fillStyle = gr; x.fillRect(0, 0, 64, 64);
  const flash = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), blending: THREE.AdditiveBlending, depthWrite: false, depthTest: false }));
  let gun = null, w = 'rifle', kick = 0, kickV = 0, adsA = 0, adsT = 0, rel = null, flashT = 0, raf = 0, sway = { x: 0, y: 0 }, swayT = { x: 0, y: 0 }, last = performance.now(), pump = 0;
  const cache = {};
  function setWeapon(name) {
    w = name; if (gun) rig.remove(gun.g);
    gun = cache[name] || (cache[name] = buildGun(name)); const st = gun.g.getObjectByName('stock'); if (st) st.visible = false; rig.add(gun.g); gun.g.add(flash); flash.position.copy(gun.parts.muzzle); flash.visible = false;
    rel = null;
  }
  function resize() { const W = canvas.clientWidth || innerWidth, H = canvas.clientHeight || innerHeight; R.setSize(W, H, false); cam.aspect = W / H; cam.fov = cam.aspect < 1 ? 70 : 52; cam.updateProjectionMatrix(); }
  addEventListener('resize', resize);
  function frame() {
    raf = requestAnimationFrame(frame);
    const now = performance.now(), dt = Math.min(.05, (now - last) / 1000); last = now;
    kickV += (-kick * 220 - kickV * 22) * dt; kick += kickV * dt;
    adsA += (adsT - adsA) * Math.min(1, dt * 14);
    sway.x += (swayT.x - sway.x) * Math.min(1, dt * 8); sway.y += (swayT.y - sway.y) * Math.min(1, dt * 8); swayT.x *= .9; swayT.y *= .9;
    const t = now / 1000, bob = (1 - adsA) * .004;
    const portrait = cam.aspect < 1;
    const hip = portrait ? new V(.13, -.2, -.62) : new V(.2, -.165, -.62), ads = new V(0, -gun.parts.sight, -.4);
    const p = hip.clone().lerp(ads, adsA);
    p.x += Math.sin(t * 1.3) * bob + sway.x * (1 - adsA * .7); p.y += Math.sin(t * 2.6) * bob * .6 + sway.y * (1 - adsA * .7);
    p.z += kick * .06;
    let rx = kick * .09 + (1 - adsA) * .03, ry = (1 - adsA) * .1, rz = (1 - adsA) * -.06;
    if (rel) {
      const k = Math.min(1, (now - rel.t0) / rel.dur), s = Math.sin(k * Math.PI);
      rx += -.35 * s; rz += .45 * s; p.y -= .07 * s;
      if (gun.parts.mag) gun.parts.mag.position.y = k > .25 && k < .75 ? -.25 * Math.sin((k - .25) / .5 * Math.PI) : 0;
      if (k >= 1) { rel = null; if (gun.parts.mag) gun.parts.mag.position.y = 0; }
    }
    if (gun.parts.pump) { pump *= .88; gun.parts.pump.position.z = pump * .07; if (gun.parts.pumpHand) gun.parts.pumpHand.position.z = -.3 + pump * .07; }
    rig.position.copy(p); rig.rotation.set(rx, ry, rz);
    flash.visible = now < flashT; flashL.intensity = flash.visible ? 3 : 0;
    if (flash.visible) { flash.scale.setScalar(.1 + Math.random() * .06); flash.material.rotation = Math.random() * 6; flashL.position.copy(flash.getWorldPosition(new V())); }
    R.render(scene, cam);
  }
  return {
    setWeapon, resize,
    start() { resize(); if (!gun) setWeapon(w); cancelAnimationFrame(raf); last = performance.now(); frame(); },
    stop() { cancelAnimationFrame(raf); raf = 0; R.clear(); },
    fire(k = 1) { kick = 0; kickV = 1.6 * k + Math.random() * .3; flashT = performance.now() + 45; if (w === 'shotgun') setTimeout(() => pump = 1, 250); },
    reload(ms) { rel = { t0: performance.now(), dur: ms }; },
    ads(on) { adsT = on ? 1 : 0; },
    swayBy(dx, dy) { swayT.x = Math.max(-.04, Math.min(.04, swayT.x - dx * .02)); swayT.y = Math.max(-.03, Math.min(.03, swayT.y + dy * .02)); },
    muzzleNDC() { if (!gun) return { x: .4, y: -.5 }; const v = gun.parts.muzzle.clone(); gun.g.localToWorld(v); v.project(cam); return { x: v.x, y: v.y }; }
  };
}

/* ---------- menu showcase (slowly turning gun) ---------- */
export function createShowcase(canvas) {
  const R = new THREE.WebGLRenderer({ canvas, alpha: true, antialias: true });
  R.setPixelRatio(Math.min(devicePixelRatio, 2)); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.2;
  const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(30, 2, .1, 20); env(R, scene);
  cam.position.set(0, .05, 2.6); cam.lookAt(0, 0, 0);
  scene.add(new THREE.HemisphereLight(0xffffff, 0x203050, .9));
  const k = new THREE.DirectionalLight(0xffffff, 2); k.position.set(2, 2, 2); scene.add(k);
  const rim = new THREE.DirectionalLight(0x2ef2ff, 2.5); rim.position.set(-2, 1, -2); scene.add(rim);
  const holder = new THREE.Group(); scene.add(holder); let cur = null, raf = 0, spin = 0, drag = null;
  function setWeapon(w) {
    if (cur) holder.remove(cur);
    const b = buildGun(w); cur = b.g; cur.children.filter(c => c.isGroup && c.children.some(m => m.material === M.glove)).forEach(h => h.visible = false);
    const bb = new THREE.Box3().setFromObject(cur), s = 2.1 / Math.max(.4, bb.max.z - bb.min.z);
    cur.scale.setScalar(s); const c = bb.getCenter(new V()).multiplyScalar(s); cur.position.sub(c); holder.add(cur);
  }
  canvas.addEventListener('pointerdown', e => drag = e.clientX); addEventListener('pointerup', () => drag = null);
  canvas.addEventListener('pointermove', e => { if (drag != null) { spin += (e.clientX - drag) * .01; drag = e.clientX; } });
  function frame() {
    raf = requestAnimationFrame(frame);
    const W = canvas.clientWidth, H = canvas.clientHeight; if (!W || !H) return;
    if (canvas.width !== Math.round(W * R.getPixelRatio())) { R.setSize(W, H, false); cam.aspect = W / H; cam.updateProjectionMatrix(); }
    if (drag == null) spin += .006;
    holder.rotation.set(.12, Math.PI / 2 + Math.sin(spin) * .9, 0);
    holder.position.y = Math.sin(performance.now() / 900) * .02;
    R.render(scene, cam);
  }
  return { setWeapon, start() { cancelAnimationFrame(raf); frame(); }, stop() { cancelAnimationFrame(raf); } };
}
