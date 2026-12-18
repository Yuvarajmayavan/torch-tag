// First-person guns (Quaternius CC0 models) with gloved hands, recoil, ADS, sway, inspect, staged magazine reloads,
// muzzle flash + menu showcase. Every mesh and vector is made once; the per-frame code allocates nothing.
import * as THREE from 'three';
import { instance, envFor, quality } from './assets.js';
import { settings } from './ui.js';
import { sfx } from './audio.js';

const V = THREE.Vector3;
const MODEL = { rifle: ['Gun_Rifle', -Math.PI / 2, .78], shotgun: ['Gun_Shotgun', Math.PI / 2, .82], sniper: ['Gun_Sniper', -Math.PI / 2, 1.02] };
const glove = new THREE.MeshStandardMaterial({ color: 0x1d2128, roughness: .85, metalness: .05 });
const sleeve = new THREE.MeshStandardMaterial({ color: 0x2c3a50, roughness: .9 });
const magMat = new THREE.MeshStandardMaterial({ color: 0x24282f, roughness: .55, metalness: .35 });
const cyl = new THREE.CylinderGeometry(1, 1, 1, 14), box = new THREE.BoxGeometry(1, 1, 1);
// magazine: the sniper's own magazine is cut out of the model (its separate part under the receiver, found by its
// bounds in model space); the rifle gets a modelled magazine that only shows while it is out of the gun.
// fr = mag well position as a fraction of gun length from the muzzle; size in gun units (w, h, d); tilt = forward rake
const MAG = {
  rifle: { fr: .6, size: [.026, .1, .05], tilt: .18 },
  sniper: { fr: .6, size: [.022, .07, .045], tilt: 0, part: b => b.mn[0] >= .1 && b.mx[0] <= .34 && b.mn[1] <= -.15 && b.mx[1] <= .05 && b.mx[2] - b.mn[2] < .08 },
  shotgun: { fr: .58, port: true }
};

// split the triangles of one mesh into (rest, parts matching test(bbox)) by connected pieces; shares the attributes
function splitParts(mesh, test) {
  const geo = mesh.geometry, pos = geo.attributes.position, idx = geo.index; if (!idx) return null;
  const n = pos.count, ids = new Map(), vid = new Int32Array(n);
  for (let i = 0; i < n; i++) {
    const k = Math.round(pos.getX(i) * 2000) + ',' + Math.round(pos.getY(i) * 2000) + ',' + Math.round(pos.getZ(i) * 2000);
    let v = ids.get(k); if (v === undefined) { v = ids.size; ids.set(k, v); } vid[i] = v;
  }
  const par = new Int32Array(ids.size); for (let i = 0; i < par.length; i++) par[i] = i;
  const find = x => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
  const I = idx.array, T = I.length;
  for (let t = 0; t < T; t += 3) { const a = find(vid[I[t]]), b = find(vid[I[t + 1]]), c = find(vid[I[t + 2]]); par[b] = a; par[find(c)] = a; }
  const bb = new Map();
  for (let t = 0; t < T; t++) {
    const r = find(vid[I[t]]); let b = bb.get(r); if (!b) bb.set(r, b = { mn: [9, 9, 9], mx: [-9, -9, -9] });
    const i = I[t], p = [pos.getX(i), pos.getY(i), pos.getZ(i)];
    for (let d = 0; d < 3; d++) { if (p[d] < b.mn[d]) b.mn[d] = p[d]; if (p[d] > b.mx[d]) b.mx[d] = p[d]; }
  }
  const pick = new Set(), box = new THREE.Box3();
  for (const [r, b] of bb) if (test(b)) { pick.add(r); box.expandByPoint(new V(...b.mn)).expandByPoint(new V(...b.mx)); }
  if (!pick.size) return null;
  const keep = [], part = [];
  for (let t = 0; t < T; t += 3) (pick.has(find(vid[I[t]])) ? part : keep).push(I[t], I[t + 1], I[t + 2]);
  const mk = list => { const g = new THREE.BufferGeometry(); for (const k in geo.attributes) g.setAttribute(k, geo.attributes[k]); g.setIndex(list); return g; };
  return { rest: mk(keep), part: mk(part), box };
}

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
    const ud = { muzzle, len, fore: null, mag: null, magH: 0, anchor: null, low: (bb.min.y - sightY) };
    if (hands) {
      const hand = (x, y, z, rx, ry, rz2, slv) => { const h = new THREE.Group(); h.position.set(x, y, z); h.rotation.set(rx, ry, rz2); g.add(h);
        const m = new THREE.Mesh(box, glove); m.scale.set(.06, .055, .095); h.add(m);
        const f = new THREE.Mesh(box, glove); f.scale.set(.05, .02, .06); f.position.set(-.02, .028, -.03); h.add(f);
        const a = new THREE.Mesh(cyl, sleeve); a.scale.set(.038, slv, .038); a.rotation.x = Math.PI / 2; a.position.set(0, -.015, slv / 2 + .03); h.add(a); return h; };
      hand(.012, gripY, gripZ, -.45, .1, .15, .38);
      const fore = ud.fore = hand(-.012, muzzleY - sightY - .045, muzzle.z * .55, .15, .5, -.6, .45);
      fore.userData.rest = fore.position.clone();
      // magazine pivot: origin = top centre of the magazine, sitting in the mag well
      const M = MAG[w], wellZ = (bb.min.z + L * M.fr) - rz, wellY = (bb.min.y - sightY) * .42;
      ud.anchor = new V(0, wellY, wellZ);
      if (!M.port) {
        const pivot = new THREE.Group(); pivot.position.copy(ud.anchor); g.add(pivot);
        let cut = null;
        if (M.part) inner.traverse(o => { if (!cut && o.isMesh) { const r = splitParts(o, M.part); if (r) cut = { o, r }; } });
        if (cut) {
          // real magazine from the model: same transform as its mesh, re-based on the pivot
          cut.o.geometry = cut.r.rest;
          const m = new THREE.Mesh(cut.r.part, cut.o.material);
          const pb = cut.r.box.clone().applyMatrix4(cut.o.matrixWorld);
          pb.min.add(inner.position); pb.max.add(inner.position);
          ud.anchor.set((pb.min.x + pb.max.x) / 2, pb.max.y, (pb.min.z + pb.max.z) / 2); pivot.position.copy(ud.anchor);
          cut.o.matrixWorld.decompose(m.position, m.quaternion, m.scale); m.position.add(inner.position).sub(ud.anchor);
          pivot.add(m); ud.magH = pb.max.y - pb.min.y; ud.magOwn = true;
        } else {
          const [mw, mh, md] = M.size, m = new THREE.Mesh(box, magMat); m.scale.set(mw, mh, md); m.position.set(0, -mh / 2, 0);
          const lip = new THREE.Mesh(box, magMat); lip.scale.set(mw * 1.15, .008, md * 1.05); lip.position.set(0, -mh + .004, 0);
          pivot.add(m, lip); pivot.rotation.x = M.tilt; ud.magH = mh; ud.magOwn = false; pivot.visible = false;
        }
        ud.mag = pivot;
      }
    }
    g.userData = ud;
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
const ease = k => k <= 0 ? 0 : k >= 1 ? 1 : k * k * (3 - 2 * k);                 // smoothstep
const easeIO = k => k <= 0 ? 0 : k >= 1 ? 1 : k < .5 ? 4 * k * k * k : 1 - Math.pow(-2 * k + 2, 3) / 2;
const ADS_MS = { rifle: 190, shotgun: 210, sniper: 250 };
const DROP_G = new V(0, -9.8, 0);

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
  // pooled muzzle smoke, spent casings and dropped magazines (live in the scene, not on the gun, so they fall free)
  const smoke = [], shells = [], drops = [];
  for (let i = 0; i < 10; i++) { const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.smoke, color: 0xc8c8cc, transparent: true, depthWrite: false, toneMapped: false })); s.visible = false; scene.add(s); smoke.push({ s, t: 9, life: 1, v: new V() }); }
  for (let i = 0; i < 12; i++) { const m = new THREE.Mesh(shellGeo, brass); m.visible = false; scene.add(m); shells.push({ m, t: 9, v: new V(), w: new V() }); }
  for (let i = 0; i < 2; i++) { const g = new THREE.Group(); g.visible = false; scene.add(g); drops.push({ g, t: 9, v: new V(), w: new V(), src: null }); }
  // a shotgun shell held in the off hand while loading
  const handShell = new THREE.Mesh(shellGeo, hull); handShell.scale.set(.03, .0085, .0085); handShell.rotation.y = Math.PI / 2; handShell.visible = false;
  let si = 0, hi = 0, di = 0;
  let gun = null, w = 'rifle', kick = 0, kickV = 0, adsP = 0, adsT = 0, adsMs = 190, adsA = 0, baseFov = 50, fovSet = 0;
  let rel = null, flashT0 = -1e9, raf = 0, last = performance.now(), pump = 0, want = 'rifle', lastDraw = 0, raiseT = -1e9, lowerT = 0, shotN = 0, inspT = 0, inspOut = 0;
  let pitch = 0, pitchV = 0, yaw = 0, yawV = 0, roll = 0, rollV = 0, pumpAt = 0, ejectAt = 0, boltAt = 0;
  // phone motion: lag sway follows rotation speed, step bob follows linear acceleration
  const sw = { x: 0, y: 0, vx: 0, vy: 0, tx: 0, ty: 0, r: 0 }; let bobE = 0, bobPh = 0;
  const hip = new V(), hipP = new V(.12, -.15, -.7), hipL = new V(.2, -.14, -.74), ADS = new V(0, -.016, -.36), RELP = new V(.1, -.1, -.6), tv = new V(), tq = new THREE.Quaternion();
  // reload hand targets (gun space), filled per weapon in attach()
  const P = { REST: new V(), WELL: new V(), LOW: new V(), POUCH: new V(), CH: new V(), CHP: new V(), BOLT: new V(), BOLTP: new V(), PORT: new V(), PORTL: new V() };
  const hp = new V(), hp2 = new V(), magHand = new V();
  function attach(g, name) {
    if (gun) { rig.remove(gun); if (gun.userData.mag) { gun.userData.mag.visible = !!gun.userData.magOwn; gun.userData.mag.position.copy(gun.userData.anchor); } if (gun.userData.fore) gun.userData.fore.position.copy(gun.userData.fore.userData.rest); }
    gun = g; w = name; rig.add(gun);
    gun.add(flash); flash.position.copy(gun.userData.muzzle); flash.visible = false;
    gun.add(flame); flame.position.copy(gun.userData.muzzle); flame.visible = false;
    gun.add(handShell); handShell.visible = false;
    const u = gun.userData, a = u.anchor, mh = u.magH || .06;
    if (u.fore) P.REST.copy(u.fore.userData.rest);
    if (a) {
      P.WELL.set(a.x - .005, a.y - mh - .03, a.z + .01); P.LOW.copy(P.WELL).y -= .07;
      P.POUCH.set(-.1, a.y - .3, a.z + .22);
      P.CH.set(-.04, .004, a.z + .02); P.CHP.copy(P.CH).z += .075;
      P.BOLT.set(.045, -.012, a.z + .1); P.BOLTP.copy(P.BOLT).z += .06; P.BOLTP.y += .015;
      P.PORT.set(-.005, u.low * .45, a.z - .02); P.PORTL.copy(P.PORT).y -= .06; P.PORTL.z -= .03;
    }
    rel = null; pumpAt = ejectAt = boltAt = 0; inspT = 0;
  }
  const sleep = ms => new Promise(r => setTimeout(r, ms));
  async function setWeapon(name, instant) {
    want = name; const p = buildGun(name);
    if (gun && !instant && name !== w) { lowerT = performance.now(); await Promise.all([p, sleep(170)]); }
    const g = await p; if (want !== name) return;
    attach(g, name); lowerT = 0; raiseT = performance.now();     // new weapon comes up from below
  }
  function resize() {
    const W = (canvas && canvas.clientWidth) || innerWidth, H = (canvas && canvas.clientHeight) || innerHeight;
    if (R) R.setSize(W, H, false); cam.aspect = W / H; baseFov = cam.aspect < 1 ? 68 : 50; fovSet = 0; cam.fov = baseFov; cam.updateProjectionMatrix();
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
  // magazine released: a copy of it falls out of the gun with gravity and spin
  function dropMag() {
    const m = gun && gun.userData.mag; if (!m) return;
    const d = drops[di++ % drops.length];
    if (d.src !== m) { d.g.clear(); m.children.forEach(c => d.g.add(c.clone())); d.src = m; }
    m.updateWorldMatrix(true, false); m.matrixWorld.decompose(d.g.position, d.g.quaternion, d.g.scale);
    rig.getWorldQuaternion(tq); d.v.set(-.15 + Math.random() * .1, -.6, .25).applyQuaternion(tq);
    d.w.set((Math.random() - .5) * 6, (Math.random() - .5) * 4, 3 + Math.random() * 3); d.t = 0; d.g.visible = true;
  }
  function spring(x, v, k, d, dt) { return v + (-x * k - v * d) * dt; }
  // hand position along a key-framed path: kf = [[k, Vector3], ...]
  function path(kf, k, out) {
    if (k <= kf[0][0]) return out.copy(kf[0][1]);
    for (let i = 1; i < kf.length; i++) if (k <= kf[i][0]) { const a = kf[i - 1], b = kf[i]; return out.copy(a[1]).lerp(b[1], ease((k - a[0]) / Math.max(1e-4, b[0] - a[0]))); }
    return out.copy(kf[kf.length - 1][1]);
  }
  // build the reload key frames once per reload (not per frame)
  function plan(o, dur) {
    const p = o.plan, kf = [], marks = { out: 2, pouch: 2, in: 2, rest: 1, pump: 2 };
    if (w === 'shotgun') {
      const n = Math.max(1, o.need), intro = p.intro / dur, sh = p.shell / dur, tail = (p.intro + n * p.shell) / dur;
      kf.push([0, P.REST], [intro, P.POUCH]);
      for (let i = 0; i < n; i++) { const s0 = intro + i * sh; kf.push([s0 + sh * .45, P.PORTL], [s0 + sh * p.at, P.PORT], [s0 + sh * .78, P.PORT], [s0 + sh, P.POUCH]); }
      kf.push([tail + (1 - tail) * .6, P.REST], [1, P.REST]);
      marks.rest = tail; marks.pump = o.empty ? tail + p.outro / dur * p.pump : 2; marks.intro = intro; marks.sh = sh; marks.n = n;
    } else {
      const s = o.empty ? p.empty : p.tac;
      kf.push([0, P.REST]);
      if (s.open != null) kf.push([s.open * .55, P.BOLT], [s.open, P.BOLTP]);
      kf.push([s.grab, P.WELL], [s.out, P.LOW], [s.pouch, P.POUCH], [s.back, P.LOW], [s.in, P.WELL]);
      if (s.close != null) kf.push([s.in + (s.close - s.in) * .55, P.BOLTP], [s.close, P.BOLT]);
      if (s.bolt != null) kf.push([s.charge, P.CH], [s.bolt, P.CHP]);
      kf.push([s.rest, P.REST], [1, P.REST]);
      Object.assign(marks, { out: s.out, pouch: s.pouch, in: s.in, rest: s.rest, open: s.open, close: s.close, bolt: s.bolt });
    }
    return { kf, m: marks };
  }
  function update() {
    const now = performance.now(), dt = Math.min(.05, (now - last) / 1000); last = now;
    if (!gun) return false;
    const u = gun.userData;
    // recoil: springs for push-back, muzzle climb, a random yaw and a roll; the gun snaps back with a little overshoot
    kickV = spring(kick, kickV, 220, 20, dt); kick += kickV * dt;
    pitchV = spring(pitch, pitchV, 240, 18, dt); pitch += pitchV * dt;
    yawV = spring(yaw, yawV, 200, 18, dt); yaw += yawV * dt;
    rollV = spring(roll, rollV, 200, 16, dt); roll += rollV * dt;
    // aim down sights: timed and eased (gun position and the view model FOV move together)
    adsP = Math.max(0, Math.min(1, adsP + (adsT ? 1 : -1) * dt * 1000 / adsMs)); adsA = easeIO(adsP);
    const fov = baseFov * (1 - .16 * adsA); if (Math.abs(fov - fovSet) > .02) { fovSet = fov; cam.fov = fov; cam.updateProjectionMatrix(); }
    // lag sway (critically damped spring towards the motion target) + step bob + idle breathing
    sw.vx = spring(sw.x - sw.tx, sw.vx, 90, 19, dt); sw.x += sw.vx * dt; sw.vy = spring(sw.y - sw.ty, sw.vy, 90, 19, dt); sw.y += sw.vy * dt;
    sw.tx *= Math.pow(.02, dt); sw.ty *= Math.pow(.02, dt); bobE *= Math.pow(.15, dt); bobPh += dt * (6 + bobE * 2.5);
    const t = now / 1000, portrait = cam.aspect < 1, free = 1 - adsA * .75, steady = 1 - adsA * .55;
    const bob = Math.min(1, bobE / 2.5) * .006 * free, br = (1 - adsA * .8);
    const p = hip.copy(portrait ? hipP : hipL).lerp(ADS, adsA);
    p.x += sw.x * free + Math.sin(bobPh) * bob; p.y += sw.y * free - Math.abs(Math.cos(bobPh)) * bob * .8 + Math.sin(t * 1.55) * .0022 * br; p.z += kick * .8 * steady;
    let rx = pitch * steady + (1 - adsA) * .02 + Math.sin(t * 1.55 + 1.2) * .006 * br - sw.y * 1.2 * free,
      ry = yaw * steady + (1 - adsA) * .09 + sw.x * 1.6 * free, rz = roll * steady + (1 - adsA) * -.05 + sw.r * free;
    // reload: tilt in, magazine out (drops), hand to the pouch and back with a fresh one, slap, charging handle / bolt, tilt out
    const fore = u.fore;
    if (rel) {
      const k = Math.min(1, (now - rel.t0) / rel.dur), m = rel.p.m;
      let wgt = 1; if (rel.cancel) { wgt = 1 - (now - rel.cancel) / 160; if (wgt <= 0) { finishReload(); wgt = 0; } }
      if (rel) {
        const shot = w === 'shotgun', tin = shot ? m.intro : .12, rest = m.rest;
        const ts = ease(Math.min(k / tin, 1, (1 - k) / Math.max(.05, 1 - rest))) * wgt;
        p.lerp(RELP, ts * .55);
        rx += (shot ? -.1 : -.26) * ts; rz += (shot ? .75 : .52) * ts; ry += (shot ? -.25 : 0) * ts;
        if (!shot) {
          const sl = bump(k, m.in + .01, .025) * wgt; p.y += .014 * sl; rx += .07 * sl;                // slap the mag home
          if (m.bolt) { const b = bump(k, m.bolt + .01, .03) * wgt; p.z += .025 * b; rz -= .1 * b; }   // charging handle released
          if (m.open) { const b = bump(k, m.open, .03) * wgt + bump(k, m.close, .03) * wgt; p.z += .015 * b; rz += .06 * b; }
          if (u.mag && k >= m.out && !rel.dropped && !rel.cancel) { rel.dropped = true; dropMag(); }
        } else if (k >= m.pump && !rel.pumped) { rel.pumped = true; pump = 1; }
        if (fore) {
          path(rel.p.kf, k, hp); hp2.copy(P.REST).lerp(hp, wgt); fore.position.copy(hp2);
        }
        if (u.mag) {
          const out = !rel.cancel && k >= m.out && k < m.in, inHand = out && k >= m.pouch;
          if (inHand) { u.mag.visible = true; magHand.copy(hp2); magHand.y += u.magH + .03; u.mag.position.copy(magHand); }
          else { u.mag.position.copy(u.anchor); u.mag.visible = out ? false : !!u.magOwn; }
        }
        if (shot) {     // shell rides in the hand from the pouch, then slides into the loading port
          const j = (k - m.intro) / m.sh, i = Math.floor(j), f = j - i;
          const show = !rel.cancel && i >= 0 && i < m.n && f > .15 && f < .78;
          handShell.visible = show;
          if (show) { handShell.position.copy(hp2); handShell.position.y += .035; if (f > .5) handShell.position.z -= (f - .5) * .1; }
        }
        if (k >= 1) finishReload();
      }
    }
    // weapon swap: old gun dips out of view, new one comes up
    if (lowerT) { const k = ease((now - lowerT) / 170); p.y -= k * .24; rx -= k * .7; rz += k * .3; }
    if (now - raiseT < 360) { const k = (now - raiseT) / 360, e = 1 - Math.pow(1 - k, 3); p.y -= (1 - e) * .24; rx -= (1 - e) * .7; rz += (1 - e) * .3; }
    // inspect: turn the gun to show its side, tip it up, then settle back
    if (inspT) {
      let k = (now - inspT) / 2600, wgt = 1;
      if (inspOut) { wgt = 1 - (now - inspOut) / 200; if (wgt <= 0) { inspT = inspOut = 0; wgt = 0; } }
      if (k >= 1) { inspT = 0; k = 1; }
      const a = ease(Math.min(1, k / .18)) * ease(Math.min(1, (1 - k) / .18)) * wgt, mid = ease((k - .45) / .2) * a;
      p.x -= .09 * a; p.y += .035 * a; p.z += .1 * a;
      ry += 1.15 * a - .5 * mid; rz += .55 * a - 1.15 * mid; rx += .12 * a + .25 * mid;
    }
    // shotgun pump / sniper bolt cycle after the shot
    if (pumpAt && now >= pumpAt) { pumpAt = 0; pump = 1; }
    if (boltAt && now >= boltAt) { boltAt = 0; pump = 1; }
    if (w === 'shotgun' && fore) { pump *= Math.pow(.0005, dt); if (!rel) fore.position.z = P.REST.z + pump * .08; else fore.position.z += pump * .08; }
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
    for (const d of drops) {
      if (!d.g.visible) continue; d.t += dt;
      if (d.t > 1) { d.g.visible = false; continue; }
      d.v.addScaledVector(DROP_G, dt * .6); d.g.position.addScaledVector(d.v, dt); d.g.rotation.x += d.w.x * dt; d.g.rotation.y += d.w.y * dt; d.g.rotation.z += d.w.z * dt;
    }
    return true;
  }
  function finishReload() {
    rel = null; handShell.visible = false;
    const u = gun && gun.userData; if (!u) return;
    if (u.fore) u.fore.position.copy(P.REST);
    if (u.mag) { u.mag.position.copy(u.anchor); u.mag.visible = !!u.magOwn; }
  }
  function frame() {
    raf = requestAnimationFrame(frame);
    const now = performance.now();
    if (q.fps < 60 && now - lastDraw < 1000 / q.fps - 2) return; lastDraw = now;
    if (update()) R.render(scene, cam);
  }
  const stopInspect = () => { if (inspT && !inspOut) inspOut = performance.now(); };
  return {
    setWeapon, resize, scene, cam, update,
    start() { q = quality(settings.gfx); resize(); setWeapon(w, true); if (R) { cancelAnimationFrame(raf); last = performance.now(); frame(); } },
    stop() { cancelAnimationFrame(raf); raf = 0; if (R) R.clear(); },
    fire(k = 1) {
      const now = performance.now(), r = () => Math.random() - .5;
      stopInspect();
      kick = Math.min(kick, .02); kickV += (.9 + Math.random() * .25) * k;
      pitchV += (1.5 + Math.random() * .5) * k; yawV += r() * 1.2 * k; rollV += r() * 2.2 * k;
      flashT0 = now; shotN++;
      if (w === 'rifle') { eject(); if (shotN % 2 === 0) puff(false); }
      else { puff(true); if (w === 'shotgun') { pumpAt = now + 250; ejectAt = now + 330; } else { boltAt = now + 380; ejectAt = now + 520; } }
    },
    // reload(ms, { w, empty, need, plan }) — plan is hud.RPLAN[w]; old callers may pass only ms
    reload(ms, o) {
      stopInspect(); inspT = 0;
      if (!gun || !o || !o.plan) { rel = { t0: performance.now(), dur: ms, p: { kf: [[0, P.REST], [1, P.REST]], m: { out: 2, pouch: 2, in: 2, rest: .85, pump: 2, intro: .15, sh: 1, n: 0 } } }; return; }
      rel = { t0: performance.now(), dur: ms, p: plan(o, ms), dropped: false, pumped: false, cancel: 0 };
    },
    // stop the reload animation (shotgun fired mid-load, weapon switched): blend back to the grip
    cancelReload() { if (rel && !rel.cancel) rel.cancel = performance.now(); },
    ads(on, wn) { adsT = on ? 1 : 0; adsMs = ADS_MS[wn || w] || 200; if (on) stopInspect(); },
    adsAmount: () => adsA,
    inspect() { if (!rel && !lowerT) { inspT = performance.now(); inspOut = 0; } },
    stopInspect,
    // phone rotation rate (deg/s) and linear acceleration size (m/s²) from devicemotion
    motion(ra, rb, rg, acc) {
      const s = (screen.orientation && screen.orientation.angle === 270) ? -1 : 1;
      const yawR = rb * s, pitchR = rg * s;   // landscape: turning = rotation about the device x axis
      sw.tx = Math.max(-.045, Math.min(.045, sw.tx * .7 - yawR * .00009));
      sw.ty = Math.max(-.035, Math.min(.035, sw.ty * .7 + pitchR * .00007));
      sw.r = Math.max(-.08, Math.min(.08, -yawR * .00025));
      if (acc > .7) bobE = Math.min(4, bobE + (acc - .7) * .08);
    },
    swayBy(dx, dy) { sw.tx = Math.max(-.04, Math.min(.04, sw.tx - dx * .02)); sw.ty = Math.max(-.03, Math.min(.03, sw.ty + dy * .02)); },
    muzzleNDC() { if (!gun) return { x: .35, y: -.45 }; const v = muzzleWorld(tv); v.project(cam); return { x: v.x, y: v.y }; }
  };
}

/* ---------- menu showcase ---------- */
let SHEET = null;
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
  let touchT = performance.now(), running = false;
  canvas.addEventListener('pointerdown', e => { drag = e.clientX; touchT = performance.now(); if (!running) start(); }); addEventListener('pointerup', () => drag = null);
  canvas.addEventListener('pointermove', e => { if (drag != null) { spin += (e.clientX - drag) * .01; drag = e.clientX; } });
  function frame(t) {
    if (t - touchT > 20000 && drag == null) { running = false; raf = 0; return; }   // idle 20 s: park on the last frame (battery); a touch restarts it
    raf = requestAnimationFrame(frame);
    if (t - lastT < 48 || (SHEET || (SHEET = document.getElementById('sheet'))) && SHEET.classList.contains('on')) return; lastT = t;   // ~20 fps turntable; nothing while a sheet covers it
    const W = canvas.clientWidth, H = canvas.clientHeight; if (!W || !H) return;
    if (canvas.width !== Math.round(W * R.getPixelRatio())) { R.setSize(W, H, false); cam.aspect = W / H; cam.updateProjectionMatrix(); }
    if (drag == null) spin += .012;
    holder.rotation.set(.1, Math.PI / 2 + Math.sin(spin) * .7, 0);
    holder.position.y = Math.sin(t / 900) * .015;
    R.render(scene, cam);
  }
  function start() { cancelAnimationFrame(raf); touchT = performance.now(); running = true; raf = requestAnimationFrame(frame); }
  return { setWeapon, start, stop() { cancelAnimationFrame(raf); running = false; } };
}
