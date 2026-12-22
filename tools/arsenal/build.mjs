// Builds the 12 guns of Room Wars from Gun Studio's parts: node build.mjs <gun-studio folder>
// Out: unity/Assets/Models/Arsenal/RW_<id>.glb (metres, muzzle +Z, right hand at the pose's grip) and Resources/arsenal.json.
// Nodes: Body, Mag, Slide, Pump (each a parent with one mesh per material zone) and MuzzleTip. Every vertex carries baked
// shade (how hidden it is) in its colour, so corners and joints are dark without any texture.
import fs from 'fs'; import path from 'path'; import { pathToFileURL, fileURLToPath } from 'url';
const here = path.dirname(fileURLToPath(import.meta.url)), gs = path.resolve(process.argv[2] || '../../../gun-studio');
const load = f => import(pathToFileURL(path.join(gs, f)).href);
const THREE = await load('vendor/three.js'), { Kit, slot } = await load('js/kit.js'), G = await load('js/guns.js'), P = await load('js/parts.js');
const { extras } = await import('./extra.mjs');
const X = extras(slot), PALM = { rifle: [-.125, .015], shotgun: [-.064, -.005], pistol: [-.037, .012] };
const studio = id => G.GUNS.find(g => g.id === id);
const base = id => X[id] ? { id, mounts: X[id].mounts, hold: X[id].hold } : studio(id);
// colours per zone; anything not listed comes from here
const Z = { body: ['#33373d', .35, .5], furn: ['#24272c', .1, .72], add: ['#1d2024', .3, .55], rubber: ['#121315', 0, .9], metal: ['#4a4e55', .85, .34], trim: ['#e0902a', .35, .4], void: ['#050506', 0, 1], brass: ['#c9973f', .95, .28], glow: ['#ff5a2a', 0, .5], lamp: ['#dfe9ff', .2, .2], glass: ['#20485c', .2, .08], clear: ['#5a6a74', .1, .2] };
const S = {
  pistol: { gun: 'adder', parts: { mag: 'standard' }, col: { body: '#3c4148', furn: '#1c1e22', trim: '#ff8a2b', glow: '#8dff5a' } },
  magnum: { gun: 'hammer', parts: { mag: 'standard' }, col: { body: '#8d9197', furn: '#2a2320', trim: '#c9973f', glow: '#ff4a3a' }, m: { body: [.9, .3] } },
  smg: { gun: 'hornet', parts: { sight: 'reflex', muzzle: 'comp', under: 'stop', side: null, mag: 'standard', stock: 'pdw' }, col: { body: '#4a5046', furn: '#23261f', trim: '#f0c12a', glow: '#ff3b30' } },
  spectre: { gun: 'hornet', parts: { sight: 'holo', muzzle: 'silencer', under: 'stop', side: 'laser', mag: 'extended', stock: 'wire' }, col: { body: '#1b1d21', furn: '#141518', add: '#101114', trim: '#7a5cff', glow: '#9d7bff' } },
  rifle: { gun: 'kestrel', parts: { sight: 'reddot', muzzle: 'birdcage', under: 'angled', side: 'torch', mag: 'standard', stock: 'tactical' }, col: { body: '#3a3f46', furn: '#a28a63', trim: '#e2711d', glow: '#ff3b30' } },
  burst: { gun: 'talon', parts: { sight: 'prism4', muzzle: 'comp', under: 'stubby', side: 'laser', mag: 'clear', stock: 'skeleton' }, col: { body: '#d7dade', furn: '#24272b', trim: '#1fb6ff', glow: '#2fd0ff' }, m: { body: [.15, .42] } },
  dmr: { gun: 'longbow', parts: { sight: 'variable', muzzle: 'silencerS', under: 'angled', side: null, mag: 'extended', stock: 'precision' }, col: { body: '#5c6148', furn: '#2c2f25', trim: '#d7b45a', glow: '#ffb02e' } },
  lmg: { gun: 'titan', parts: { sight: 'holo', muzzle: 'tank', under: 'bipod', side: null, mag: 'drum', stock: 'classic' }, col: { body: '#34383a', furn: '#4c5148', trim: '#c8452c', glow: '#ff4a2e' } },
  shotgun: { gun: 'mastiff', parts: { sight: 'iron', muzzle: 'crown', under: null, side: 'shells', mag: 'short', stock: 'classic' }, col: { body: '#2c3034', furn: '#6b3f22', trim: '#c3262c', glow: '#8dff5a' } },
  riot: { gun: 'mastiff', parts: { sight: 'reflex', muzzle: 'cone', under: 'stop', side: 'torch', mag: 'drum', stock: 'tactical' }, col: { body: '#24272b', furn: '#1a1c1f', trim: '#ffcc1f', glow: '#ffcc1f' } },
  sniper: { gun: 'longbow', parts: { sight: 'sniper', muzzle: 'tank', under: 'bipod', side: null, mag: 'standard', stock: 'precision' }, col: { body: '#4a5a63', furn: '#1f2326', trim: '#2fc4b2', glow: '#35e0c8' } },
  goliath: { gun: 'longbow', size: 1.02, parts: { sight: 'thermal', muzzle: 'hex', under: 'bipod', side: 'combo', mag: 'extended', stock: 'classic' }, col: { body: '#7a5236', furn: '#23201e', trim: '#ffb02e', glow: '#ff6a1a' } },
};
/* ---------- shapes ---------- */
const kitGun = b => {
  if (!X[b.id]) return G.buildGun(b);
  const k = new Kit(), m = new Kit(), p = new Kit(), all = new THREE.Group(); X[b.id].build(k, m, p, G.shapes);
  all.add(k.done('Body'), m.done('Slide')); if (Object.keys(p.zones).length) all.add(p.done('Pump')); return all;
};
// long triangles get split so the baked shade has points to live on
function split(pos, nor, uvs, max) {
  const out = { p: [], n: [] }, L = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]), mid = (a, b) => a.map((v, i) => (v + b[i]) / 2);
  const go = (P, N, d) => {
    const e = [L(P[0], P[1]), L(P[1], P[2]), L(P[2], P[0])], i = e.indexOf(Math.max(...e));
    if (d > 7 || e[i] <= max) { for (let k = 0; k < 3; k++) { out.p.push(...P[k]); out.n.push(...N[k]); } return; }
    const j = (i + 1) % 3, k = (i + 2) % 3, m = mid(P[i], P[j]), n = mid(N[i], N[j]);
    go([P[i], m, P[k]], [N[i], n, N[k]], d + 1); go([m, P[j], P[k]], [n, N[j], N[k]], d + 1);
  };
  const g = (a, i) => [a[i * 3], a[i * 3 + 1], a[i * 3 + 2]];
  for (let i = 0; i < pos.length / 3; i += 3) go([g(pos, i), g(pos, i + 1), g(pos, i + 2)], [g(nor, i), g(nor, i + 1), g(nor, i + 2)], 0);
  return out;
}
/* ---------- baked shade: rays through a voxel copy of the gun ---------- */
const DIRS = []; for (let i = 0; i < 40; i++) { const y = 1 - 2 * (i + .5) / 40, r = Math.sqrt(1 - y * y), a = i * 2.399963; DIRS.push([Math.cos(a) * r, y, Math.sin(a) * r]); }
function shade(parts) {
  const h = .28, lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9];
  for (const q of parts) for (let i = 0; i < q.p.length; i++) { lo[i % 3] = Math.min(lo[i % 3], q.p[i]); hi[i % 3] = Math.max(hi[i % 3], q.p[i]); }
  const n = lo.map((v, i) => Math.ceil((hi[i] - v) / h) + 3), vox = new Uint8Array(n[0] * n[1] * n[2]);
  const id = (x, y, z) => { const a = Math.floor((x - lo[0]) / h) + 1, b = Math.floor((y - lo[1]) / h) + 1, c = Math.floor((z - lo[2]) / h) + 1; return a < 0 || b < 0 || c < 0 || a >= n[0] || b >= n[1] || c >= n[2] ? -1 : a + n[0] * (b + n[1] * c); };
  for (const q of parts) { if (/glass|clear/.test(q.zone)) continue; const p = q.p; for (let t = 0; t < p.length; t += 9) {
    const l = Math.max(Math.hypot(p[t] - p[t + 3], p[t + 1] - p[t + 4], p[t + 2] - p[t + 5]), Math.hypot(p[t] - p[t + 6], p[t + 1] - p[t + 7], p[t + 2] - p[t + 8]), Math.hypot(p[t + 3] - p[t + 6], p[t + 4] - p[t + 7], p[t + 5] - p[t + 8])), s = Math.max(1, Math.ceil(l / (h * .7)));
    for (let a = 0; a <= s; a++) for (let b = 0; b <= s - a; b++) { const c = s - a - b, i = id((p[t] * a + p[t + 3] * b + p[t + 6] * c) / s, (p[t + 1] * a + p[t + 4] * b + p[t + 7] * c) / s, (p[t + 2] * a + p[t + 5] * b + p[t + 8] * c) / s); if (i >= 0) vox[i] = 1; }
  } }
  for (const q of parts) { q.c = new Float32Array(q.p.length / 3); const memo = new Map(); for (let v = 0; v < q.c.length; v++) {
    const P = [q.p[v * 3], q.p[v * 3 + 1], q.p[v * 3 + 2]], N = [q.n[v * 3], q.n[v * 3 + 1], q.n[v * 3 + 2]], key = P.concat(N).map(x => Math.round(x * 20)).join(); if (memo.has(key)) { q.c[v] = memo.get(key); continue; }
    let open = 0, all = 0; for (const d of DIRS) { const w = d[0] * N[0] + d[1] * N[1] + d[2] * N[2]; if (w < .15) continue; all += w; let free = 1; for (let s = .55; s < 4.2; s += .27) { const i = id(P[0] + N[0] * .35 + d[0] * s, P[1] + N[1] * .35 + d[1] * s, P[2] + N[2] * .35 + d[2] * s); if (i < 0) break; if (vox[i]) { free = s / 4.2 * .7; break; } } open += w * free; }
    const o = Math.pow(Math.max(.06, open / all), .85); memo.set(key, o); q.c[v] = o; } }
}
/* ---------- glb ---------- */
const lin = h => [1, 3, 5].map(i => { const c = parseInt(h.slice(i, i + 2), 16) / 255; return c <= .04045 ? c / 12.92 : ((c + .055) / 1.055) ** 2.4; });
function glb(nodes, mats) {
  const bin = []; let at = 0; const J = { asset: { version: '2.0', generator: 'Room Wars arsenal' }, scene: 0, scenes: [{ nodes: [0] }], nodes: [{ name: 'Gun', children: [] }], meshes: [], materials: [], accessors: [], bufferViews: [], buffers: [] };
  const mi = {}; for (const [k, m] of Object.entries(mats)) { mi[k] = J.materials.length; J.materials.push({ name: 'Z_' + k, pbrMetallicRoughness: { baseColorFactor: [...lin(m[0]), 1], metallicFactor: m[1], roughnessFactor: m[2] } }); }
  const put = (arr, type, comp, target, mm) => { const b = Buffer.from(arr.buffer, arr.byteOffset, arr.byteLength); J.bufferViews.push({ buffer: 0, byteOffset: at, byteLength: b.length, target }); bin.push(b); at += b.length; const pad = (4 - at % 4) % 4; if (pad) { bin.push(Buffer.alloc(pad)); at += pad; }
    J.accessors.push({ bufferView: J.bufferViews.length - 1, componentType: comp, count: arr.length / { SCALAR: 1, VEC3: 3, VEC4: 4 }[type], type, ...(mm || {}), ...(comp === 5121 ? { normalized: true } : {}) }); return J.accessors.length - 1; };
  for (const nd of nodes) {
    const i = J.nodes.length; J.nodes[0].children.push(i); J.nodes.push({ name: nd.name, translation: nd.at || [0, 0, 0], ...(nd.zones ? { children: [] } : {}) });
    for (const q of nd.zones || []) {
      const seen = new Map(), ix = [], p = [], n = [], c = [];
      for (let v = 0; v < q.p.length / 3; v++) { const a = [0, 1, 2].map(k => q.p[v * 3 + k]), b = [0, 1, 2].map(k => q.n[v * 3 + k]), key = a.map(x => x.toFixed(5)).concat(b.map(x => x.toFixed(2))).join(); let j = seen.get(key); if (j === undefined) { j = p.length / 3; seen.set(key, j); p.push(a[0] - nd.at[0], a[1] - nd.at[1], a[2] - nd.at[2]); n.push(...b); const g = Math.round(q.c[v] * 255); c.push(g, g, g, 255); } ix.push(j); }
      const lo = [0, 1, 2].map(k => Math.min(...p.filter((_, z) => z % 3 === k))), hi = [0, 1, 2].map(k => Math.max(...p.filter((_, z) => z % 3 === k)));
      const attributes = { POSITION: put(new Float32Array(p), 'VEC3', 5126, 34962, { min: lo.map(Math.fround), max: hi.map(Math.fround) }), NORMAL: put(new Float32Array(n), 'VEC3', 5126, 34962), COLOR_0: put(new Uint8Array(c), 'VEC4', 5121, 34962) };
      const big = p.length / 3 > 65535; const indices = put(big ? new Uint32Array(ix) : new Uint16Array(ix), 'SCALAR', big ? 5125 : 5123, 34963);
      J.meshes.push({ name: nd.name + '_' + q.zone, primitives: [{ attributes, indices, material: mi[q.zone] }] }); J.nodes[i].children.push(J.nodes.length); J.nodes.push({ name: nd.name + '_' + q.zone, mesh: J.meshes.length - 1 });
    }
  }
  const B = Buffer.concat(bin); J.buffers.push({ byteLength: B.length }); let js = Buffer.from(JSON.stringify(J)); js = Buffer.concat([js, Buffer.alloc((4 - js.length % 4) % 4, 32)]);
  const head = Buffer.alloc(20); head.writeUInt32LE(0x46546C67, 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(28 + js.length + B.length, 8); head.writeUInt32LE(js.length, 12); head.writeUInt32LE(0x4E4F534A, 16);
  const bh = Buffer.alloc(8); bh.writeUInt32LE(B.length, 0); bh.writeUInt32LE(0x004E4942, 4); return Buffer.concat([head, js, bh, B]);
}
/* ---------- all twelve ---------- */
const out = path.resolve(here, '../../unity/Assets/Models/Arsenal'); fs.mkdirSync(out, { recursive: true }); const cards = [];
for (const [id, d] of Object.entries(S)) {
  const b = base(d.gun), H = b.hold, size = d.size || H.size, sc = size * .01, palm = PALM[H.pose], dy = palm[0] - H.grip[1] * sc, dz = palm[1] - H.grip[0] * sc;
  const groups = { Body: [], Slide: [], Pump: [], Mag: [] }, root = new THREE.Group(), whole = kitGun(b); root.add(whole);
  const partG = {}; for (const s of ['sight', 'muzzle', 'mag', 'under', 'side', 'stock']) if (d.parts[s] && b.mounts[s]) { const g = P.buildPart(b, s, d.parts[s]); partG[s] = g; root.add(g); }
  root.updateMatrixWorld(true);
  root.traverse(o => {
    if (!o.isMesh) return; let top = o; while (top.parent && top.parent !== root && !['Body', 'Slide', 'Pump', 'Mag'].includes(top.name)) top = top.parent;
    const name = ['Slide', 'Pump', 'Mag'].includes(top.name) ? top.name : 'Body', g = o.geometry.index ? o.geometry.toNonIndexed() : o.geometry.clone(); g.applyMatrix4(o.matrixWorld);
    const s = split(g.attributes.position.array, g.attributes.normal.array, null, 4.4), zone = o.userData.zone; const L = groups[name], e = L.find(q => q.zone === zone); if (e) { for (const x of s.p) e.p.push(x); for (const x of s.n) e.n.push(x); } else L.push({ zone, p: s.p, n: s.n });
  });
  shade(Object.values(groups).flat());
  // the pistol's magazine sits inside the grip: light it as if it were outside, it is seen when it drops
  if (b.mounts.mag.inside) for (const q of groups.Mag) for (let i = 0; i < q.c.length; i++) q.c[i] = Math.max(q.c[i], .72);
  // studio space (cm, +X muzzle, +Z right) to glTF (m, +Z muzzle, -X right; Unity's importer mirrors X, so right ends up right)
  const conv = (x, y, z) => [-z * sc, y * sc + dy, x * sc + dz]; let tris = 0;
  const lo = [9, 9, 9], hi = [-9, -9, -9], mlo = [9, 9, 9], mhi = [-9, -9, -9];
  for (const [k, L] of Object.entries(groups)) for (const q of L) { for (let i = 0; i < q.p.length; i += 3) { const w = conv(q.p[i], q.p[i + 1], q.p[i + 2]), n = [-q.n[i + 2], q.n[i + 1], q.n[i]]; for (let j = 0; j < 3; j++) { q.p[i + j] = w[j]; q.n[i + j] = n[j]; lo[j] = Math.min(lo[j], w[j]); hi[j] = Math.max(hi[j], w[j]); if (k === 'Mag') { mlo[j] = Math.min(mlo[j], w[j]); mhi[j] = Math.max(mhi[j], w[j]); } } } tris += q.p.length / 9; }
  const mm = b.mounts.mag, mu = b.mounts.muzzle, end = partG.muzzle ? new THREE.Box3().setFromObject(partG.muzzle).max.x : mu.x, tip = conv(end, mu.y, 0), magAt = conv(mm.x, mm.y, 0);
  const cen = L => { const a = [9, 9, 9], c = [-9, -9, -9]; for (const q of L) for (let i = 0; i < q.p.length; i++) { a[i % 3] = Math.min(a[i % 3], q.p[i]); c[i % 3] = Math.max(c[i % 3], q.p[i]); } return a.map((v, i) => (v + c[i]) / 2); };
  const trimS = groups.Slide.filter(q => q.zone === 'trim'), hand = groups.Slide.length ? cen(trimS.length ? trimS : groups.Slide) : [0, 0, 0], pumpC = groups.Pump.length ? cen(groups.Pump) : null;
  const mats = {}; for (const [z, v] of Object.entries(Z)) { const c = d.col[z] || v[0], x = d.m?.[z]; mats[z] = [c, x ? x[0] : v[1], x ? x[1] : v[2]]; }
  const nodes = [{ name: 'Body', at: [0, 0, 0], zones: groups.Body }]; if (groups.Slide.length) nodes.push({ name: 'Slide', at: hand, zones: groups.Slide }); if (pumpC) nodes.push({ name: 'Pump', at: pumpC, zones: groups.Pump });
  nodes.push({ name: 'Mag', at: magAt, zones: groups.Mag }, { name: 'MuzzleTip', at: tip });
  const file = glb(nodes, mats); fs.writeFileSync(path.join(out, `RW_${id}.glb`), file);
  const sp = d.parts.sight, line = (sp ? b.mounts.sight.y + P.SIGHT_LINE[sp] * (b.mounts.sight.s || 1) : H.line) * sc + dy, V = a => ({ x: -a[0], y: a[1], z: a[2] });
  cards.push({ id, pose: H.pose, design: d.gun, muzzle: V(tip), sight: line, sightFit: sp || '', scope: P.SCOPES.includes(sp), mag: V(magAt), magLow: mlo[1], magFront: mhi[2], magBack: mlo[2], magSlope: 0, magHalf: (mhi[0] - mlo[0]) / 2, magTilt: mm.tilt || 0, magIn: !!mm.inside, handle: V(hand), pump: pumpC ? V(pumpC) : { x: 0, y: 0, z: 0 }, low: lo[1], back: lo[2], drum: d.parts.mag === 'drum' });
  console.log(id.padEnd(8), d.gun.padEnd(8), (file.length / 1024 | 0) + ' KB', tris | 0, 'tris', 'len', (hi[2] - lo[2]).toFixed(2), 'sight', line.toFixed(3), 'handle', cards.at(-1).handle.x.toFixed(3), cards.at(-1).handle.y.toFixed(3), cards.at(-1).handle.z.toFixed(3), 'mag', mlo[1].toFixed(3), mlo[2].toFixed(3), mhi[2].toFixed(3));
}
fs.writeFileSync(path.resolve(here, '../../unity/Assets/Resources/arsenal.json'), JSON.stringify({ guns: cards }, null, 1));
