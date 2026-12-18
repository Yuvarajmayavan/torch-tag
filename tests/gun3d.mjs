// First-person guns + gloved arms: builds every weapon with hands (real GLBs from assets/models) and steps every
// animation frame by frame — shots (trigger pull, recoil, pump, sniper bolt, pistol slide + slide lock), tactical and
// empty reloads (magazine out / in hand / new one in, shotgun shell by shell), weapon switch, inspect, aim — checking
// for NaN in every matrix, triangle budgets and heap growth (no per-frame allocations). No GPU needed.
// run: node tests/gun3d.mjs [node_modules dir that holds three 0.160]   (default /tmp/jt/node_modules)
import fs from 'fs'; import os from 'os'; import path from 'path'; import v8 from 'v8'; import vmMod from 'vm';
import { fileURLToPath, pathToFileURL } from 'url';
const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const NM = path.resolve(process.argv[2] || '/tmp/jt/node_modules');
if (!fs.existsSync(path.join(NM, 'three'))) { console.log('SKIP: three not found in', NM); process.exit(0); }
// the game's modules import 'three' by bare name (importmap in the browser): run a copy next to a node_modules link
const TMP = fs.mkdtempSync(path.join(os.tmpdir(), 'tt-gun3d-'));
fs.cpSync(path.join(ROOT, 'js'), path.join(TMP, 'js'), { recursive: true }); fs.symlinkSync(NM, path.join(TMP, 'node_modules'));

// ---- browser stand-ins ----
globalThis.Image = class { set src(v) { this.width = this.height = 1; setTimeout(() => this.onload && this.onload(), 0); } addEventListener(t, f) { if (t === 'load') setTimeout(f, 0); } removeEventListener() { } };
globalThis.createImageBitmap = async () => ({ width: 1, height: 1, close() { } });
globalThis.self = globalThis;
const RReq = globalThis.Request;
globalThis.Request = class extends RReq { constructor(u, o) { super(typeof u === 'string' && !/^[a-z]+:/.test(u) ? 'http://local/' + u : u, o); } };
const realFetch = globalThis.fetch;
globalThis.fetch = async (u, o) => {
  const s = typeof u === 'string' ? u : u.url; if (s.startsWith('blob:') || s.startsWith('data:')) return realFetch(u, o);
  const p = path.join(ROOT, s.replace('http://local/', '').replace(/^\.?\//, '').replace(/^\.\.\//, ''));
  return new Response(fs.readFileSync(p), { status: 200 });
};
globalThis.ProgressEvent = class { constructor(t, o) { Object.assign(this, o, { type: t }); } };
const ctx2d = new Proxy({}, { get: (t, p) => p === 'createLinearGradient' || p === 'createRadialGradient' ? () => ({ addColorStop() { } }) : p === 'getImageData' ? () => ({ data: new Uint8ClampedArray(4) }) : (typeof p === 'string' ? () => { } : undefined), set: () => true });
const mkCanvas = () => ({ width: 1, height: 1, getContext: () => ctx2d, addEventListener() { }, style: {}, clientWidth: 900, clientHeight: 420 });
globalThis.document = { createElement: mkCanvas, createElementNS: mkCanvas, getElementById: () => null, querySelector: () => null, body: { classList: { contains: () => false, toggle() { } }, dataset: {} }, addEventListener() { } };
globalThis.addEventListener = () => { }; globalThis.removeEventListener = () => { };
globalThis.innerWidth = 900; globalThis.innerHeight = 420; globalThis.devicePixelRatio = 1;
globalThis.requestAnimationFrame = () => 0; globalThis.cancelAnimationFrame = () => { };
globalThis.screen = { orientation: { angle: 90 } };
globalThis.localStorage = { getItem: () => null, setItem() { }, removeItem() { } };
if (!globalThis.navigator) globalThis.navigator = {};
let T = 1000; Object.defineProperty(globalThis, 'performance', { value: { now: () => T }, configurable: true, writable: true });
const _warn = console.warn; console.warn = (...a) => { if (!String(a[0]).startsWith('THREE.')) _warn(...a); };

const G = await import(pathToFileURL(path.join(TMP, 'js/gun3d.js')));
const H = await import(pathToFileURL(path.join(TMP, 'js/hud.js')));
v8.setFlagsFromString('--expose-gc'); const gc = vmMod.runInNewContext('gc');

let fails = 0; const ok = (c, m) => { if (!c) fails++; console.log(c ? 'ok  ' : 'FAIL', m); };
const tris = o => { let n = 0; o.traverse(m => { if (!m.isMesh || !m.visible) return; const g = m.geometry, t = (g.index ? g.index.count : g.attributes.position.count) / 3; n += t * (m.isInstancedMesh ? m.count : 1); }); return n; };

// ---- static: every gun builds, budgets ----
for (const w of H.ORDER) {
  const g = await G.buildGun(w); const u = g.userData;
  ok(!!g && u.w === w && u.muzzle, `${w}: builds (${tris(g)} tris), has a muzzle`);
  if (w !== 'shotgun') ok(!!u.mag, `${w}: has a separate magazine to drop and swap`);
  if (w === 'shotgun') ok(!!u.pump, 'shotgun: separate pump forend');
  if (w === 'sniper') ok(!!u.bolt, 'sniper: separate bolt handle');
  if (w === 'pistol') ok(!!u.slide && tris(g) < 1500, `pistol: slide group, ${tris(g)} tris < 1500`);
}
ok(H.ORDER.includes('pistol') && H.W.pistol && H.RPLAN.pistol, 'hud: pistol in W, ORDER and RPLAN');

const vm = G.createViewmodel(null, { shared: true });
vm.resize && vm.resize();
const finite = M => { const e = M.elements || M; for (let i = 0; i < e.length; i++) if (!Number.isFinite(e[i])) return false; return true; };
let bad = '', frames = 0;
function check(tag) {
  const d = vm._debug();
  vm.scene.updateMatrixWorld(true);
  vm.scene.traverse(o => { if (!bad && !finite(o.matrixWorld)) bad = `${tag}: ${o.name || o.type} matrixWorld`; if (!bad && o.isInstancedMesh && !finite(o.instanceMatrix.array)) bad = `${tag}: arm instance matrix`; });
  if (!bad && d.LR && (!finite(d.LR.f) || !Number.isFinite(d.LR.p.x + d.LL.p.y + d.LR.q.w + d.LL.q.w))) bad = `${tag}: hand pose`;
}
function step(ms, tag) { for (let t = 0; t < ms; t += 16) { T += 16; vm.update(); frames++; check(tag); } }
const magVis = () => vm._debug().magState;

for (const w of H.ORDER) {
  await vm.setWeapon(w, true); step(400, w + ' draw');
  const W = H.W[w];
  if (w === H.ORDER[0]) {
    let armT = 0; for (const m of vm._debug().arms.meshes) armT += (m.geometry.index ? m.geometry.index.count : m.geometry.attributes.position.count) / 3 * m.count;
    ok(armT < 3000, `arms: ${armT} tris for both arms (< 3000), ${vm._debug().arms.meshes.length} instanced draw calls`);
  }
  // a full magazine of shots at the weapon's rate, the last one empty (slide lock on the pistol)
  for (let i = 0; i < W.mag; i++) { vm.fire(W.kick, i === W.mag - 1); step(Math.max(W.rate, 16), w + ' fire'); }
  if (w === 'pistol') { const s = vm._debug().gun.userData.slide; ok(s && s.position.z > .01, `pistol: slide locked back on empty (z ${s ? s.position.z.toFixed(3) : '-'})`); }
  step(500, w + ' settle');
  for (const empty of [false, true]) {
    const need = empty ? W.mag : 3; let d = W.reload, P = H.RPLAN[w];
    if (w === 'shotgun') d = H.shotgunPlan(need, empty).d;
    vm.reload(d, { w, empty, need, plan: P });
    const seen = new Set(); const t0 = T;
    while (T - t0 < d + 200) { T += 16; vm.update(); frames++; check(`${w} reload ${empty ? 'empty' : 'tac'}`); seen.add(magVis()); }
    if (w !== 'shotgun') ok(seen.has(false) && seen.has(true), `${w} ${empty ? 'empty' : 'tac'} reload: magazine leaves the gun and comes back`);
    if (w === 'pistol' && empty) { const s = vm._debug().gun.userData.slide; ok(Math.abs(s.position.z) < .004, 'pistol: slide released after the empty reload'); }
    ok(!vm._debug().rel, `${w} ${empty ? 'empty' : 'tac'} reload ends (${d} ms)`);
  }
  // cancelled reload (weapon switch mid-reload)
  vm.reload(W.reload, { w, empty: false, need: 2, plan: H.RPLAN[w] }); step(Math.min(700, W.reload / 2), w + ' reload'); vm.cancelReload(); step(400, w + ' cancel');
  ok(!vm._debug().rel && magVis() !== false, `${w}: cancelled reload puts the magazine back`);
  vm.ads(true, w); step(400, w + ' ads'); vm.fire(W.kick); step(300, w + ' ads fire'); vm.ads(false, w); step(400, w + ' hip');
  vm.inspect(); step(2600, w + ' inspect');
}
ok(!bad, bad ? 'NaN in ' + bad : `no NaN in ${frames} frames (every matrix, both hands, all weapons)`);

// ---- allocations: the same busy minute twice; the heap must not keep growing ----
async function busy() {
  for (const w of ['rifle', 'pistol']) {
    await vm.setWeapon(w, true);
    for (let r = 0; r < 4; r++) {
      for (let i = 0; i < 12; i++) { vm.fire(1, i === 11); for (let t = 0; t < 120; t += 16) { T += 16; vm.update(); } }
      vm.reload(H.W[w].reload, { w, empty: true, need: H.W[w].mag, plan: H.RPLAN[w] }); for (let t = 0; t < H.W[w].reload + 100; t += 16) { T += 16; vm.update(); }
    }
  }
}
await busy(); gc(); const h0 = process.memoryUsage().heapUsed;
await busy(); await busy(); gc(); const h1 = process.memoryUsage().heapUsed;
ok(h1 - h0 < 1.5e6, `heap growth over 2 more busy runs: ${((h1 - h0) / 1024).toFixed(0)} KB (< 1.5 MB)`);

// (the home page showcase needs a WebGL context: checked by reading, not here)
fs.rmSync(TMP, { recursive: true, force: true });
console.log(fails ? `${fails} FAILED` : 'all passed'); process.exit(fails ? 1 : 0);
