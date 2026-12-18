// Bullet marks on robots (solo): every robot hit leaves a mark that reads on a phone, in the gyro view and in AR.
// Real robot GLBs + three 0.160. three is not part of the site (it comes from a CDN import map), so this test needs it
// installed OUTSIDE the repo, in any node_modules folder above it, e.g.:
//   cd .. && npm i three@0.160.0        (then: node tests/marks.mjs)
// Without three it prints a skip line and exits 0.
let THREE;
try { THREE = await import('three'); } catch (e) { console.log('skip  tests/marks.mjs: three@0.160 not installed above the repo'); process.exit(0); }
const { readFileSync } = await import('node:fs');
const { GLTFLoader } = await import('three/addons/loaders/GLTFLoader.js');
const { MeshoptDecoder } = await import('three/addons/libs/meshopt_decoder.module.js');
const { clone: skClone } = await import('three/addons/utils/SkeletonUtils.js');
// node stand-ins: canvas for the atlas, no image loading (the GLBs' textures fail quietly)
class FakeCanvas { constructor() { this.width = 300; this.height = 150; this.style = {}; } getContext() { return null; } addEventListener() { } }
const fakeImg = () => { const h = {}; return { addEventListener: (k, f) => { h[k] = f; }, removeEventListener() { }, set src(v) { setTimeout(() => h.error && h.error({}), 0); }, style: {} }; };
globalThis.document = globalThis.document || { createElement: t => t === 'img' ? fakeImg() : new FakeCanvas(), createElementNS: (ns, t) => t === 'img' ? fakeImg() : new FakeCanvas() };
globalThis.self = globalThis;
globalThis.Image = globalThis.Image || class { set src(v) { setTimeout(() => { if (String(v).startsWith('data:image/webp')) { this.height = 1; this.onload && this.onload(); } else this.onerror && this.onerror({}); }, 0); } };
const warn = console.warn; console.warn = () => { };
const { createDecals, MARK_CAP, LITE_CAP } = await import(new URL('../js/decals.js', import.meta.url));

let fails = 0; const ok = (c, m) => { if (!c) fails++; console.log(c ? 'ok  ' : 'FAIL', m); };
await MeshoptDecoder.ready;
const loader = new GLTFLoader(); loader.setMeshoptDecoder(MeshoptDecoder);
const load = async n => { const b = readFileSync(new URL(`../assets/models/${n}.glb`, import.meta.url)); return loader.parseAsync(b.buffer.slice(b.byteOffset, b.byteOffset + b.byteLength), ''); };

// the solo game's robots and hit zones (copied from js/solo.js TYPES)
const FLOOR = -1.5;
const QUAD = [[0, 1.0, .45, .26, 1], [0, 1.02, 0, .62, 0], [.72, .42, .72, .3, -1], [-.72, .42, .72, .3, -1], [.72, .42, -.72, .3, -1], [-.72, .42, -.72, .3, -1]];
const TRILO = [[0, 2.2, .8, .34, 1], [0, 2.25, .3, .62, 0], [0, 2.25, -.75, .75, 0], [.95, 2.25, -.4, .42, 0], [-.95, 2.25, -.4, .42, 0], [.85, 1.5, -.3, .42, -1], [-.85, 1.5, -.3, .42, -1], [.85, .6, -.1, .38, -1], [-.85, .6, -.1, .38, -1]];
const TYPES = {
  drone: { model: 'Enemy_EyeDrone', scale: .95, clip: 'Idle', y: 0, hits: [[0, -.03, .36, .17, 1], [0, 0, -.02, .5, 0]] },
  wasp: { model: 'Enemy_EyeDrone', scale: .55, clip: 'Charging', y: .4, hits: [[0, 0, 0, .5, 0]] },
  walker: { model: 'Enemy_QuadShell', scale: 1.05, clip: 'Walk', y: FLOOR, hits: QUAD },
  brute: { model: 'Enemy_Trilobite', scale: 1.25, clip: 'Walk', y: FLOOR, hits: TRILO }
};
const scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(48, 2392 / 1080, .05, 300); scene.add(camera);
const D = createDecals(scene, null, 'balanced');
const robots = [];
for (const k in TYPES) {
  const T = TYPES[k], g0 = await load(T.model), g = new THREE.Group(), model = skClone(g0.scene); g.add(model); model.scale.setScalar(T.scale); scene.add(g);
  model.updateMatrixWorld(true); model.traverse(o => { if (o.isSkinnedMesh) { o.computeBoundingSphere(); o.boundingSphere.radius *= 1.2; } });
  const mixer = new THREE.AnimationMixer(model); mixer.clipAction(g0.animations.find(a => a.name === T.clip) || g0.animations[0]).play();
  const meshes = []; model.traverse(o => { if (o.isMesh) meshes.push(o); });
  robots.push({ k, T, g, model, mixer, meshes }); D.prepare(model);
}
console.warn = warn;

const O = new THREE.Vector3(), dir = new THREE.Vector3(), c = new THREE.Vector3(), rc = new THREE.Vector3(), end = new THREE.Vector3(), M4 = new THREE.Matrix4(), P = new THREE.Vector3(), Nz = new THREE.Vector3();
const raySphere = (cen, r) => { rc.subVectors(cen, O); const b = rc.dot(dir), q = rc.lengthSq() - b * b; return b < 0 || q > r * r ? -1 : b - Math.sqrt(r * r - q); };
const ray = new THREE.Raycaster();
// put robot r at 3-8 m in a random direction, random facing and animation time
function stage(r, only = true) {
  if (only) for (const o of robots) o.g.visible = o === r;
  const dist = 3 + Math.random() * 5, yaw = Math.random() * 6.283;
  r.g.position.set(Math.sin(yaw) * dist, r.T.y, -Math.cos(yaw) * dist); r.g.lookAt(0, r.T.y, 0); r.g.rotateY((Math.random() - .5) * 2.5);
  r.mixer.update(Math.random() * 2); scene.updateMatrixWorld(true); D.sync();
}
// an aim-assisted shot as solo.js fires it: the ray bends to a hit zone (anywhere inside it), the hit point is where it enters the zone sphere
function assisted(r) {
  const h = r.T.hits[(Math.random() * r.T.hits.length) | 0];
  c.set(h[0] + (Math.random() - .5) * h[3] * 1.4, h[1] + (Math.random() - .5) * h[3] * 1.4, h[2] + (Math.random() - .5) * h[3] * 1.4).multiplyScalar(r.T.scale).applyMatrix4(r.g.matrixWorld);
  dir.copy(c).sub(O).normalize();
  let best = 1e9; for (const z of r.T.hits) { c.set(z[0], z[1], z[2]).multiplyScalar(r.T.scale).applyMatrix4(r.g.matrixWorld); const t = raySphere(c, z[3] * r.T.scale); if (t > 0 && t < best) best = t; }
  if (best > 1e8) return null;
  end.copy(O).addScaledVector(dir, best);
  ray.set(O, dir); const exact = ray.intersectObjects(r.meshes, false).length > 0;
  return { exact };
}
const newest = () => { let s = null; for (const x of D.slots) if (x.on && (!s || x.t < s.t)) s = x; return s; };
const surfDist = (r, p) => {   // distance from p to the robot's skinned surface (brute force, near triangles only)
  const tri = new THREE.Triangle(), cp = new THREE.Vector3(), va = new THREE.Vector3(), vb = new THREE.Vector3(), vc = new THREE.Vector3(); let best = 1e9;
  for (const m of r.meshes) { const I = m.geometry.index.array; for (let f = 0; f < I.length; f += 3) { m.getVertexPosition(I[f], va).applyMatrix4(m.matrixWorld); if (va.distanceToSquared(p) > 1) continue; m.getVertexPosition(I[f + 1], vb).applyMatrix4(m.matrixWorld); m.getVertexPosition(I[f + 2], vc).applyMatrix4(m.matrixWorld); tri.set(va, vb, vc).closestPointToPoint(p, cp); best = Math.min(best, cp.distanceTo(p)); } }
  return best;
};

// 1) gyro view, every graphics level: assisted shots, many of which miss the exact mesh -> a mark every time
for (const [lvl, lite, name] of [['high', false, 'high'], ['balanced', false, 'balanced'], ['saver', false, 'saver'], ['balanced', { rigid: true }, 'AR (rigid, 1 exact test a frame)'], ['balanced', { rigid: true, exact: 0 }, 'light mode (rigid, surface only)']]) {
  D.setLevel(lvl, lite); D.clear(); D.exact = D.near = 0;
  let shots = 0, marks = 0, missMesh = 0, missMarked = 0, gaps = [], offRay = [], rigid = 0;
  for (let i = 0; i < 400; i++) {
    const r = robots[i % robots.length]; stage(r);
    const s0 = assisted(r); if (!s0) continue; shots++; if (!s0.exact) missMesh++;
    const live0 = D.live, did = D.hit(r.model, end, null, ['rifle', 'rifle', 'shotgun', 'sniper'][i % 4], { robot: true, dir, origin: O });
    const s = newest();
    if (did && s && s.t === 0 && s.owner === r.model) { marks++; if (!s0.exact) missMarked++; if (!s.mesh) rigid++;
      if (i % 5 === 0) { D.matrixOf(s, M4); P.setFromMatrixPosition(M4); Nz.setFromMatrixColumn(M4, 2).normalize(); P.addScaledVector(Nz, -s.size * 0 - .012 * (s.size ? 1 : 0)); gaps.push(surfDist(r, P)); rc.subVectors(P, O); offRay.push(Math.sqrt(Math.max(0, rc.lengthSq() - rc.dot(dir) ** 2))); } }
    D.update(1 / 30);
  }
  gaps.sort((a, b) => a - b); offRay.sort((a, b) => a - b);
  const q = (a, f) => a[Math.min(a.length - 1, Math.floor(a.length * f))];
  ok(marks === shots && missMarked === missMesh, `${name}: ${marks}/${shots} assisted shots leave a mark (${missMesh} missed the exact mesh, all marked; exact ${D.exact}, surface fallback ${D.near})`);
  ok(q(gaps, .5) < .02 && q(gaps, .95) < .06, `${name}: marks sit on the armour (gap to surface median ${(q(gaps, .5) * 100).toFixed(1)} cm, 95% ${(q(gaps, .95) * 100).toFixed(1)} cm)`);
  ok(q(offRay, .5) < .06 && q(offRay, .95) < .3, `${name}: marks land where the shot went (off the shot line: median ${(q(offRay, .5) * 100).toFixed(0)} cm, 95% ${(q(offRay, .95) * 100).toFixed(0)} cm)`);
  if (lite) ok(rigid === marks, `${name}: every mark rides a bone rigidly (no per-frame triangle rebuild): ${rigid}/${marks}`);
}

// 2) exact-test budget spent: four robots hit in one frame (1 exact test per frame) -> four marks
D.setLevel('balanced', { rigid: true, exact: 1 }); D.clear();
for (const r of robots) r.g.visible = true;
let five = 0, tries = 0;
for (let f = 0; f < 40; f++) {
  for (const r of robots) stage(r, false);
  for (const r of robots) { if (!assisted(r)) continue; tries++; if (D.hit(r.model, end, null, 'rifle', { robot: true, dir, origin: O }) && newest().t === 0) five++; }
  D.update(1 / 30);
}
ok(five === tries, `every robot hit in the same frame is marked after the exact budget is spent: ${five}/${tries}`);

// 3) life: on for ~6 s, fades over 0.6 s, gone after; hot rim glows for the first second
D.setLevel('balanced', false); D.clear(); const r0 = robots[2]; for (const r of robots) r.g.visible = r === r0;
stage(r0); assisted(r0); D.hit(r0.model, end, null, 'rifle', { robot: true, dir, origin: O }); const sL = newest();
const alphaAt = (pass, t) => { while (sL.t < t - 1e-6 && sL.on) { D.update(1 / 30); } scene.updateMatrixWorld(true); D.sync(); return pass.count ? pass.geometry.attributes.iA.array[0] : 0; };
const hotA = alphaAt(D.passes.hot, .9), darkA3 = alphaAt(D.passes.dark, 3), darkA59 = alphaAt(D.passes.dark, 5.8), on65 = (alphaAt(D.passes.dark, 6.7), sL.on);
ok(hotA > .9 && darkA3 > .9 && darkA59 > .2 && !on65, `life: hot rim at 0.9 s (alpha ${hotA.toFixed(2)}), dark hole at 3 s (${darkA3.toFixed(2)}) and 5.8 s (${darkA59.toFixed(2)}), gone by 6.7 s`);
ok(MARK_CAP.saver >= 16 && LITE_CAP >= 20 && LITE_CAP <= 32, `caps: high ${MARK_CAP.high}, balanced ${MARK_CAP.balanced}, saver ${MARK_CAP.saver}, light mode ${LITE_CAP}`);

// 4) size on screen: at 8 m a rifle mark is still >= 12 CSS px on a 915 px wide landscape phone (66 degrees across)
D.clear(); let minPx = 1e9;
for (let i = 0; i < 60; i++) {
  const r = robots[i % robots.length]; stage(r); r.g.position.setLength(8); r.g.position.y = r.T.y; scene.updateMatrixWorld(true);
  if (!assisted(r)) continue; D.hit(r.model, end, null, 'rifle', { robot: true, dir, origin: O }); const s = newest(); D.matrixOf(s, M4); P.setFromMatrixPosition(M4);
  const px = s.size / P.distanceTo(O) * 180 / Math.PI * (915 / 66); minPx = Math.min(minPx, px); D.update(1 / 30);
}
ok(minPx >= 12, `rifle mark at 8 m is at least ${minPx.toFixed(1)} CSS px across (hot rim ~${(minPx * 1.75).toFixed(0)} px)`);

// 5) AR (WebXR) render path: three renders the scene once with an ArrayCamera (one view on a phone); the marks are synced in
//    scene.onBeforeRender, drawn by the instanced passes (never frustum-culled), and land inside the view
D.setLevel('balanced', true); D.clear();
const xrCam = new THREE.ArrayCamera([new THREE.PerspectiveCamera(60, 2392 / 1080, .1, 100)]); xrCam.cameras[0].viewport = new THREE.Vector4(0, 0, 911, 411);
const rig = new THREE.Group(); rig.position.set(0, -1.5, 0); scene.add(rig); rig.add(camera); camera.position.set(0, 1.5, 0);
let inView = 0, drawn = 0, total = 0;
for (let i = 0; i < 60; i++) {
  const r = robots[i % robots.length]; stage(r);
  camera.updateMatrixWorld(true); camera.getWorldPosition(O);
  if (!assisted(r)) continue; total++;
  camera.lookAt(end); camera.updateMatrixWorld(true);        // the crosshair is on the shot
  xrCam.matrixWorld.copy(camera.matrixWorld); xrCam.matrixWorldInverse.copy(camera.matrixWorldInverse); xrCam.cameras[0].matrixWorld.copy(camera.matrixWorld); xrCam.cameras[0].matrixWorldInverse.copy(camera.matrixWorldInverse); xrCam.projectionMatrix.copy(xrCam.cameras[0].projectionMatrix);
  D.hit(r.model, end, null, 'rifle', { robot: true, dir, origin: O });
  r.mixer.update(1 / 30); D.update(1 / 30);
  // what WebGLRenderer.render does for an XR frame: world matrices, then scene.onBeforeRender(renderer, scene, camera = the ArrayCamera)
  scene.updateMatrixWorld(); scene.onBeforeRender({}, scene, xrCam, null);
  const dk = D.passes.dark, ht = D.passes.hot, s = newest();
  if (dk.visible && ht.visible && dk.count >= 1 && ht.count >= 1 && !dk.frustumCulled && !ht.frustumCulled) drawn++;
  D.matrixOf(s, M4); P.setFromMatrixPosition(M4).project(xrCam.cameras[0]); if (Math.abs(P.x) < 1 && Math.abs(P.y) < 1 && P.z < 1) inView++;
}
ok(drawn === total, `AR render path: both mark passes drawn in ${drawn}/${total} XR frames (synced in onBeforeRender with an ArrayCamera, not frustum-culled)`);
ok(inView === total, `AR render path: the new mark is inside the AR view ${inView}/${total}`);

// 6) per-frame cost: light mode sync is one matrix multiply per mark (no skinning); exact test once per frame
D.setLevel('balanced', true); D.clear(); for (const r of robots) { r.g.visible = true; stage(r, false); }
for (let i = 0; i < LITE_CAP; i++) { const r = robots[i % robots.length]; assisted(r); D.hit(r.model, end, null, 'rifle', { robot: true, dir, origin: O }); if (i % 2) D.update(1 / 60); }
let t0 = performance.now(); for (let i = 0; i < 2000; i++) { scene.updateMatrixWorld(); D.sync(); } const liteSync = (performance.now() - t0) / 2000;
D.setLevel('high', false); D.clear();
for (let i = 0; i < 64; i++) { const r = robots[i % robots.length]; assisted(r); D.hit(r.model, end, null, 'rifle', { robot: true, dir, origin: O }); D.update(1 / 60); }
t0 = performance.now(); for (let i = 0; i < 500; i++) { scene.updateMatrixWorld(); D.sync(); } const fullSync = (performance.now() - t0) / 500;
ok(liteSync < fullSync, `sync per frame: light mode ${(liteSync * 1000).toFixed(0)} us (${LITE_CAP} rigid marks) vs high ${(fullSync * 1000).toFixed(0)} us (skinned triangles)`);

console.log(fails ? `${fails} FAILED` : 'all passed');
process.exit(fails ? 1 : 0);
