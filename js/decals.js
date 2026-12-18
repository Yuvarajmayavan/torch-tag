// Bullet marks that stay where a shot landed.
//  Solo (three.js): holes, hot rims, scorches and shield ripples that stick to the robot's animated skeleton,
//    to its shield or to the floor. Two instanced draw calls for every mark, a fixed pool, no allocations per shot.
//  Multiplayer (canvas 2D): an impact burst and a short "laser burn" drawn on the hit person's body, following
//    their tracked torso on screen. Sprites are drawn once into small canvases and reused.
import * as THREE from 'three';

const V = THREE.Vector3;
const rnd = () => Math.random() - .5;

/* ======================================================================================================
   SOLO
   ====================================================================================================== */
export const MARK_CAP = { high: 64, balanced: 40, saver: 20 };     // marks alive at once per graphics level
export const LITE_CAP = 24;                                          // light mode (small GPU) / AR: fewer, rigid marks
const REFINE = { high: 3, balanced: 2, saver: 1 };                  // exact (skinned mesh) hit tests per frame
// marks stay ~6 s on the robot (then fade 0.6 s); the oldest is reused when the cap is reached
const MAXN = 64, LIFE = 6, FADE = .6;

// atlas cells (4 x 2): 0 rifle hole, 1 sniper punch + dent, 2 pellet hole, 3 scorch, 4 floor chip, 5 hot rim, 6 ripple ring, 7 soft glow
const CELL = { rifle: 0, sniper: 1, pellet: 2, scorch: 3, chip: 4, rim: 5, ring: 6, glow: 7 };
// per weapon: dark cell, size (m), smallest size on screen (radians: a mark never shrinks below this, so it reads at 3-8 m on a
// phone), hot rim size (x size), seconds the rim glows, rim colour, sparks, punch-through
const LOOK = {
  rifle:   { cell: CELL.rifle, size: .1, ang: .018, rim: 1.75, heat: 1.35, hc: 0xff7a1e, spark: 6, exit: 0 },
  shotgun: { cell: CELL.pellet, size: .07, ang: .012, rim: 1.6, heat: 1.0, hc: 0xff6418, spark: 3, exit: 0 },
  sniper:  { cell: CELL.sniper, size: .2, ang: .03, rim: 1.35, heat: 1.8, hc: 0xffa040, spark: 10, exit: 14 },
  pistol:  { cell: CELL.rifle, size: .085, ang: .016, rim: 1.7, heat: 1.2, hc: 0xff7a1e, spark: 5, exit: 0 },
  nade:    { cell: CELL.scorch, size: .55, ang: 0, rim: .8, heat: 2.5, hc: 0xff5010, spark: 0, exit: 0 }
};
const GROUND = { rifle: .2, shotgun: .13, sniper: .38, pistol: .16 };          // floor chip size (m)

/* ---------- atlas drawn in code (512 x 256) ---------- */
let ATLAS = null;
function cells(x) {
  const C = 128, at = (i, f) => { x.save(); x.translate((i % 4) * C, (i >> 2) * C); f(); x.restore(); };
  const rg = (r0, r1, stops, cx = 64, cy = 64) => { const g = x.createRadialGradient(cx, cy, r0, cx, cy, r1); for (const [o, c] of stops) g.addColorStop(o, c); return g; };
  const disc = (r, fill, cx = 64, cy = 64) => { x.fillStyle = fill; x.beginPath(); x.arc(cx, cy, r, 0, 6.2832); x.fill(); };
  const ragged = (r, j, fill, n = 22) => { x.fillStyle = fill; x.beginPath(); for (let k = 0; k <= n; k++) { const a = k / n * 6.2832, rr = r * (1 + (Math.random() - .5) * j); k ? x.lineTo(64 + Math.cos(a) * rr, 64 + Math.sin(a) * rr) : x.moveTo(64 + Math.cos(a) * rr, 64 + Math.sin(a) * rr); } x.fill(); };
  const rays = (n, r0, r1, w, c) => { x.strokeStyle = c; x.lineWidth = w; for (let k = 0; k < n; k++) { const a = Math.random() * 6.2832, l = r0 + Math.random() * (r1 - r0); x.beginPath(); x.moveTo(64 + Math.cos(a) * r0 * .8, 64 + Math.sin(a) * r0 * .8); x.lineTo(64 + Math.cos(a) * l, 64 + Math.sin(a) * l); x.stroke(); } };
  // 0 rifle: soot halo, bright bare-metal lip (reads on dark armour), burnt ring, big black hole (reads on light armour)
  at(0, () => { disc(62, rg(18, 62, [[0, 'rgba(16,12,10,.8)'], [.55, 'rgba(22,18,14,.38)'], [1, 'rgba(22,18,14,0)']])); ragged(36, .16, 'rgba(214,206,194,1)'); ragged(29, .2, 'rgba(48,38,30,1)'); disc(23, rg(0, 23, [[0, 'rgba(0,0,0,1)'], [.85, 'rgba(6,4,3,1)'], [1, 'rgba(20,12,8,1)']])); });
  // 1 sniper: wide dent (lit top-left, shadowed bottom-right), cracks, big punched hole
  at(1, () => {
    disc(60, rg(14, 60, [[0, 'rgba(18,14,10,.7)'], [.7, 'rgba(18,14,10,.25)'], [1, 'rgba(18,14,10,0)']]));
    rays(9, 24, 58, 2, 'rgba(10,8,6,.8)');
    x.lineWidth = 9; x.strokeStyle = 'rgba(200,195,185,.75)'; x.beginPath(); x.arc(64, 64, 36, 3.4, 5.6); x.stroke();
    x.strokeStyle = 'rgba(10,8,6,.8)'; x.beginPath(); x.arc(64, 64, 36, .25, 2.5); x.stroke();
    ragged(33, .18, 'rgba(206,198,186,1)'); ragged(28, .2, 'rgba(46,36,30,1)'); disc(23, rg(0, 23, [[0, 'rgba(0,0,0,1)'], [.8, 'rgba(6,4,3,1)'], [1, 'rgba(40,30,24,1)']]));
  });
  // 2 pellet: small ragged hole
  at(2, () => { disc(58, rg(10, 58, [[0, 'rgba(20,16,12,.75)'], [1, 'rgba(20,16,12,0)']])); ragged(32, .35, 'rgba(208,198,186,1)', 14); ragged(23, .4, 'rgba(0,0,0,1)', 12); });
  // 3 scorch: soot blot with streaks
  at(3, () => {
    for (let k = 0; k < 16; k++) { const a = Math.random() * 6.2832, d = Math.random() * 18, r = 18 + Math.random() * 26; disc(r, rg(0, r, [[0, 'rgba(10,8,6,.45)'], [1, 'rgba(10,8,6,0)']], 64 + Math.cos(a) * d, 64 + Math.sin(a) * d), 64 + Math.cos(a) * d, 64 + Math.sin(a) * d); }
    rays(22, 14, 60, 2.5, 'rgba(10,8,6,.5)'); disc(16, 'rgba(6,5,4,.7)');
  });
  // 4 floor chip: dust ring, dark pit, scattered chips
  at(4, () => {
    disc(58, rg(8, 58, [[0, 'rgba(40,34,28,.55)'], [.5, 'rgba(70,62,52,.25)'], [1, 'rgba(70,62,52,0)']]));
    for (let k = 0; k < 18; k++) { const a = Math.random() * 6.2832, d = 14 + Math.random() * 40; disc(1 + Math.random() * 2.5, 'rgba(25,20,16,.7)', 64 + Math.cos(a) * d, 64 + Math.sin(a) * d); }
    ragged(11, .5, 'rgba(8,6,5,.95)', 12);
  });
  // 5 hot rim: white ring (tinted orange in the shader), hot core
  at(5, () => { disc(62, rg(0, 62, [[0, 'rgba(255,255,255,.75)'], [.3, 'rgba(255,255,255,1)'], [.5, 'rgba(255,255,255,.6)'], [1, 'rgba(255,255,255,0)']])); });
  // 6 ripple ring
  at(6, () => { disc(62, rg(38, 62, [[0, 'rgba(255,255,255,0)'], [.62, 'rgba(255,255,255,1)'], [.8, 'rgba(255,255,255,.35)'], [1, 'rgba(255,255,255,0)']])); });
  // 7 soft glow
  at(7, () => { disc(62, rg(0, 62, [[0, 'rgba(255,255,255,1)'], [.25, 'rgba(255,255,255,.7)'], [.6, 'rgba(255,255,255,.15)'], [1, 'rgba(255,255,255,0)']])); });
}
function atlas() {
  if (ATLAS) return ATLAS;
  const c = typeof document !== 'undefined' && document.createElement ? document.createElement('canvas') : null;
  if (c && c.getContext) {
    c.width = 512; c.height = 256; const x = c.getContext('2d');
    if (x) { cells(x); ATLAS = new THREE.CanvasTexture(c); ATLAS.colorSpace = THREE.SRGBColorSpace; return ATLAS; }
  }
  ATLAS = new THREE.DataTexture(new Uint8Array([255, 255, 255, 255]), 1, 1); ATLAS.needsUpdate = true;   // no canvas (tests)
  return ATLAS;
}

/* ---------- one instanced pass: matrix + per-instance alpha/cell + colour ---------- */
const VS = `attribute vec2 iA; attribute vec3 iC; varying vec2 vUv; varying float vA; varying vec3 vC;
void main() {
  float c = iA.y; vA = iA.x; vC = iC;
  vUv = vec2((uv.x + mod(c, 4.0)) * .25, (uv.y + 1.0 - floor(c / 4.0)) * .5);
  gl_Position = projectionMatrix * modelViewMatrix * instanceMatrix * vec4(position, 1.0);
}`;
const FS = `uniform sampler2D map; varying vec2 vUv; varying float vA; varying vec3 vC;
void main() {
  vec4 t = texture2D(map, vUv);
  gl_FragColor = vec4(t.rgb * vC, t.a * vA);
  #include <colorspace_fragment>
}`;
function pass(scene, blending, order) {
  const g = new THREE.PlaneGeometry(1, 1);
  const aA = new Float32Array(MAXN * 2), aC = new Float32Array(MAXN * 3);
  const bA = new THREE.InstancedBufferAttribute(aA, 2).setUsage(THREE.DynamicDrawUsage), bC = new THREE.InstancedBufferAttribute(aC, 3).setUsage(THREE.DynamicDrawUsage);
  g.setAttribute('iA', bA); g.setAttribute('iC', bC);
  const mat = new THREE.ShaderMaterial({ uniforms: { map: { value: atlas() } }, vertexShader: VS, fragmentShader: FS, blending, transparent: true, depthWrite: false, depthTest: true,
    polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4, toneMapped: false });
  const m = new THREE.InstancedMesh(g, mat, MAXN); m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
  m.count = 0; m.visible = false; m.frustumCulled = false; m.renderOrder = order; m.name = 'decals'; scene.add(m);
  return { m, aA, aC, bA, bC };
}

/* ---------- exact hit on an animated robot: skin its vertices on the CPU (once per mesh per frame) and test the ray ---------- */
const GEO = new WeakMap(), MESHES = new WeakMap();
function geoData(g) {
  let d = GEO.get(g); if (d) return d;
  const p = g.attributes.position, n = p.count, si = g.attributes.skinIndex, sw = g.attributes.skinWeight;
  d = { n, base: new Float32Array(n * 3), w: new Float32Array(n * 3), si: si ? new Uint16Array(n * 4) : null, sw: si ? new Float32Array(n * 4) : null, idx: g.index ? g.index.array : null, bm: null, mesh: null, stamp: -1 };
  for (let i = 0; i < n; i++) { d.base[i * 3] = p.getX(i); d.base[i * 3 + 1] = p.getY(i); d.base[i * 3 + 2] = p.getZ(i); }
  if (si) for (let i = 0; i < n; i++) { d.si[i * 4] = si.getX(i); d.si[i * 4 + 1] = si.getY(i); d.si[i * 4 + 2] = si.getZ(i); d.si[i * 4 + 3] = si.getW(i); d.sw[i * 4] = sw.getX(i); d.sw[i * 4 + 1] = sw.getY(i); d.sw[i * 4 + 2] = sw.getZ(i); d.sw[i * 4 + 3] = sw.getW(i); }
  GEO.set(g, d); return d;
}
function meshesOf(root) {
  let a = MESHES.get(root); if (a) return a;
  a = []; root.traverse(o => { if (o.isMesh && !o.isInstancedMesh && o.geometry && o.geometry.attributes.position && !(o.material && o.material.blending === THREE.AdditiveBlending)) a.push(o); });
  MESHES.set(root, a); return a;
}
const _A = new THREE.Matrix4(), _B = new THREE.Matrix4(), _S = new THREE.Sphere();
// world positions of every vertex as drawn (three's skinning: matrixWorld * bindMatrixInverse * sum(w * bone * boneInverse) * bindMatrix)
function skinWorld(mesh, d, stamp) {
  if (d.mesh === mesh && d.stamp === stamp) return;
  d.mesh = mesh; d.stamp = stamp;
  const B = d.base, W = d.w, n = d.n;
  if (mesh.isSkinnedMesh && d.si) {
    const sk = mesh.skeleton, nb = sk.bones.length;
    if (!d.bm || d.bm.length < nb * 16) d.bm = new Float32Array(nb * 16);
    for (let b = 0; b < nb; b++) {
      _A.multiplyMatrices(sk.bones[b].matrixWorld, sk.boneInverses[b]).multiply(mesh.bindMatrix).premultiply(mesh.bindMatrixInverse).premultiply(mesh.matrixWorld);
      const e = _A.elements, o = b * 16; for (let k = 0; k < 16; k++) d.bm[o + k] = e[k];
    }
    const M = d.bm, SI = d.si, SW = d.sw;
    for (let i = 0; i < n; i++) {
      const x = B[i * 3], y = B[i * 3 + 1], z = B[i * 3 + 2]; let X = 0, Y = 0, Z = 0;
      for (let k = 0; k < 4; k++) {
        const w = SW[i * 4 + k]; if (w === 0) continue; const o = SI[i * 4 + k] * 16;
        X += w * (M[o] * x + M[o + 4] * y + M[o + 8] * z + M[o + 12]); Y += w * (M[o + 1] * x + M[o + 5] * y + M[o + 9] * z + M[o + 13]); Z += w * (M[o + 2] * x + M[o + 6] * y + M[o + 10] * z + M[o + 14]);
      }
      W[i * 3] = X; W[i * 3 + 1] = Y; W[i * 3 + 2] = Z;
    }
  } else {
    const e = mesh.matrixWorld.elements;
    for (let i = 0; i < n; i++) { const x = B[i * 3], y = B[i * 3 + 1], z = B[i * 3 + 2]; W[i * 3] = e[0] * x + e[4] * y + e[8] * z + e[12]; W[i * 3 + 1] = e[1] * x + e[5] * y + e[9] * z + e[13]; W[i * 3 + 2] = e[2] * x + e[6] * y + e[10] * z + e[14]; }
  }
}
const HIT = { t: 0, mesh: null, d: null, a: 0, b: 0, c: 0, u: 0, v: 0, flip: 1, p: new V(), n: new V(), tg: new V() };
// nearest triangle of `root` along the ray (o, dir) within maxT; fills HIT
function rayRobot(root, o, dir, maxT, stamp) {
  const list = meshesOf(root); let best = maxT, bm = null, bd = null, ba = 0, bb = 0, bc = 0, bu = 0, bv = 0;
  const ox = o.x, oy = o.y, oz = o.z, dx = dir.x, dy = dir.y, dz = dir.z;
  for (let iM = 0; iM < list.length; iM++) {
    const mesh = list[iM]; if (!mesh.visible) continue;
    const bs = mesh.isSkinnedMesh ? (mesh.boundingSphere || mesh.computeBoundingSphere() || mesh.boundingSphere) : (mesh.geometry.boundingSphere || (mesh.geometry.computeBoundingSphere(), mesh.geometry.boundingSphere));
    if (bs) { _S.copy(bs).applyMatrix4(mesh.matrixWorld); const cx = _S.center.x - ox, cy = _S.center.y - oy, cz = _S.center.z - oz, tc = cx * dx + cy * dy + cz * dz, q = cx * cx + cy * cy + cz * cz - tc * tc; if (q > _S.radius * _S.radius || tc + _S.radius < 0) continue; }
    const d = geoData(mesh.geometry); skinWorld(mesh, d, stamp);
    const W = d.w, I = d.idx, nt = I ? I.length / 3 : d.n / 3;
    for (let f = 0; f < nt; f++) {
      const a = I ? I[f * 3] : f * 3, b = I ? I[f * 3 + 1] : f * 3 + 1, c = I ? I[f * 3 + 2] : f * 3 + 2;
      const ax = W[a * 3], ay = W[a * 3 + 1], az = W[a * 3 + 2];
      const e1x = W[b * 3] - ax, e1y = W[b * 3 + 1] - ay, e1z = W[b * 3 + 2] - az, e2x = W[c * 3] - ax, e2y = W[c * 3 + 1] - ay, e2z = W[c * 3 + 2] - az;
      const px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x, det = e1x * px + e1y * py + e1z * pz;
      if (det > -1e-9 && det < 1e-9) continue;
      const inv = 1 / det, sx = ox - ax, sy = oy - ay, sz = oz - az, u = (sx * px + sy * py + sz * pz) * inv; if (u < 0 || u > 1) continue;
      const qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x, v = (dx * qx + dy * qy + dz * qz) * inv; if (v < 0 || u + v > 1) continue;
      const t = (e2x * qx + e2y * qy + e2z * qz) * inv; if (t > 1e-4 && t < best) { best = t; bm = mesh; bd = d; ba = a; bb = b; bc = c; bu = u; bv = v; }
    }
  }
  if (!bm) return false;
  const W = bd.w; HIT.t = best; HIT.mesh = bm; HIT.d = bd; HIT.a = ba; HIT.b = bb; HIT.c = bc; HIT.u = bu; HIT.v = bv;
  HIT.p.set(ox + dx * best, oy + dy * best, oz + dz * best);
  const e1x = W[bb * 3] - W[ba * 3], e1y = W[bb * 3 + 1] - W[ba * 3 + 1], e1z = W[bb * 3 + 2] - W[ba * 3 + 2], e2x = W[bc * 3] - W[ba * 3], e2y = W[bc * 3 + 1] - W[ba * 3 + 1], e2z = W[bc * 3 + 2] - W[ba * 3 + 2];
  HIT.n.set(e1y * e2z - e1z * e2y, e1z * e2x - e1x * e2z, e1x * e2y - e1y * e2x).normalize();
  HIT.flip = 1; if (HIT.n.dot(dir) > 0) { HIT.n.negate(); HIT.flip = -1; }
  HIT.tg.set(e1x, e1y, e1z).normalize();
  return true;
}
// the bone that moves the hit triangle the most (weights summed over its three corners)
const BW = new Float32Array(256);
function boneOf(mesh, d, a, b, c) {
  if (!mesh.isSkinnedMesh || !d.si) return mesh;
  const bones = mesh.skeleton.bones; let top = -1, tw = 0;
  for (let j = 0; j < 3; j++) { const v = j === 0 ? a : j === 1 ? b : c; for (let k = 0; k < 4; k++) { const w = d.sw[v * 4 + k]; if (!w) continue; const i = d.si[v * 4 + k]; BW[i] += w; if (BW[i] > tw) { tw = BW[i]; top = i; } } }
  for (let j = 0; j < 3; j++) { const v = j === 0 ? a : j === 1 ? b : c; for (let k = 0; k < 4; k++) BW[d.si[v * 4 + k]] = 0; }
  return top >= 0 && bones[top] ? bones[top] : mesh;
}
// one vertex as drawn this frame (bone matrices composed once per mesh per sync, only the bones used)
const MESHC = new WeakMap();
function skinVert(mesh, d, i, stamp, out) {
  const x = d.base[i * 3], y = d.base[i * 3 + 1], z = d.base[i * 3 + 2];
  if (!mesh.isSkinnedMesh || !d.si) return out.set(x, y, z).applyMatrix4(mesh.matrixWorld);
  const sk = mesh.skeleton, nb = sk.bones.length;
  let c = MESHC.get(mesh); if (!c || c.st.length < nb) { c = { bm: new Float32Array(nb * 16), st: new Int32Array(nb).fill(-1) }; MESHC.set(mesh, c); }
  let X = 0, Y = 0, Z = 0;
  for (let k = 0; k < 4; k++) {
    const w = d.sw[i * 4 + k]; if (w === 0) continue; const b = d.si[i * 4 + k], o = b * 16, M = c.bm;
    if (c.st[b] !== stamp) {
      c.st[b] = stamp; _A.multiplyMatrices(sk.bones[b].matrixWorld, sk.boneInverses[b]).multiply(mesh.bindMatrix).premultiply(mesh.bindMatrixInverse).premultiply(mesh.matrixWorld);
      const e = _A.elements; for (let q = 0; q < 16; q++) M[o + q] = e[q];
    }
    X += w * (M[o] * x + M[o + 4] * y + M[o + 8] * z + M[o + 12]); Y += w * (M[o + 1] * x + M[o + 5] * y + M[o + 9] * z + M[o + 13]); Z += w * (M[o + 2] * x + M[o + 6] * y + M[o + 10] * z + M[o + 14]);
  }
  return out.set(X, Y, Z);
}
/* ---------- surface samples for the fallback: a few hundred vertices of each mesh, stored in the space of the bone that moves
   them the most (with their normals). Any shot that hit a robot's hit zone but missed its exact triangles (aim assist bends the
   shot to a zone, the zone is a bit wider than the armour) or came after this frame's exact-test budget still leaves a mark:
   it goes on the sample nearest the shot, riding that bone. No skinning needed: one bone matrix per sample, no allocations. */
const SAMP = new WeakMap(), MAXS = 420, _N3 = new THREE.Matrix3(), _VV = new V(), _NV = new V();
function samplesOf(mesh) {
  const g = mesh.geometry; let sd = SAMP.get(g); if (sd) return sd;
  const p = g.attributes.position, nrm = g.attributes.normal, n = p.count, d = geoData(g), sk = mesh.isSkinnedMesh && d.si ? mesh.skeleton : null;
  const step = Math.max(1, Math.ceil(n / MAXS)), list = [];
  for (let i = 0; i < n; i += step) {
    let b = -1, bw = 0;
    if (sk) for (let k = 0; k < 4; k++) { const w = d.sw[i * 4 + k]; if (w > bw) { bw = w; b = d.si[i * 4 + k]; } }
    if (sk && (b < 0 || !sk.bones[b])) continue;
    list.push([b, i]);
  }
  list.sort((a, c) => a[0] - c[0]);                 // grouped by bone: one bone matrix per group
  const m = list.length, data = new Float32Array(m * 6), groups = [];
  for (let j = 0; j < m; j++) {
    const [b, i] = list[j];
    _VV.fromBufferAttribute(p, i); if (nrm) _NV.fromBufferAttribute(nrm, i); else _NV.set(0, 0, 1);
    if (sk) { _A.multiplyMatrices(sk.boneInverses[b], mesh.bindMatrix); _VV.applyMatrix4(_A); _NV.applyMatrix3(_N3.getNormalMatrix(_A)).normalize(); }
    data[j * 6] = _VV.x; data[j * 6 + 1] = _VV.y; data[j * 6 + 2] = _VV.z; data[j * 6 + 3] = _NV.x; data[j * 6 + 4] = _NV.y; data[j * 6 + 5] = _NV.z;
    const gl = groups[groups.length - 1];
    if (!gl || gl.b !== b) groups.push({ b, from: j, to: j + 1, r: _VV.length() }); else { gl.to = j + 1; gl.r = Math.max(gl.r, _VV.length()); }
  }
  sd = { data, groups }; SAMP.set(g, sd); return sd;
}
const NEAR = { anchor: null, p: new V(), n: new V() };
// the surface sample of `root` that best fits the ray (o, dir): close to the line, facing the shooter, nearest along the ray. Fills NEAR.
const GQ = new Float32Array(256), GI = new Int32Array(256), GM = new Int32Array(256);
function nearestSurface(root, o, dir) {
  const list = meshesOf(root); let best = 1e9, bestBack = 1e9, any = false, ng = 0;
  const ox = o.x, oy = o.y, oz = o.z, dx = dir.x, dy = dir.y, dz = dir.z;
  NEAR.anchor = null;
  // bone groups, nearest to the shot line first (insertion sort, no allocations): the first ones set a tight best and
  // most of the others are skipped whole
  for (let iM = 0; iM < list.length; iM++) {
    const mesh = list[iM]; if (!mesh.visible) continue;
    const gs = samplesOf(mesh).groups, bones = mesh.isSkinnedMesh && mesh.skeleton ? mesh.skeleton.bones : null;
    for (let iG = 0; iG < gs.length && ng < 256; iG++) {
      const gr = gs[iG], bone = bones && gr.b >= 0 ? bones[gr.b] : mesh; if (!bone) continue;
      const e = bone.matrixWorld.elements, sc = Math.sqrt(e[0] * e[0] + e[1] * e[1] + e[2] * e[2]) || 1;
      const cx = e[12] - ox, cy = e[13] - oy, cz = e[14] - oz, tc = cx * dx + cy * dy + cz * dz, q = Math.sqrt(Math.max(0, cx * cx + cy * cy + cz * cz - tc * tc)) - gr.r * sc;
      let k = ng++; while (k > 0 && GQ[k - 1] > q) { GQ[k] = GQ[k - 1]; GI[k] = GI[k - 1]; GM[k] = GM[k - 1]; k--; }
      GQ[k] = q; GI[k] = iG; GM[k] = iM;
    }
  }
  for (let iq = 0; iq < ng; iq++) {
    const q = GQ[iq]; if (q > 0 && q * q > Math.min(best, bestBack)) break;     // sorted: every later group is further still
    const mesh = list[GM[iq]], sd = samplesOf(mesh), D6 = sd.data, gr = sd.groups[GI[iq]], bones = mesh.isSkinnedMesh && mesh.skeleton ? mesh.skeleton.bones : null;
    const bone = bones && gr.b >= 0 ? bones[gr.b] : mesh, e = bone.matrixWorld.elements, sc = Math.sqrt(e[0] * e[0] + e[1] * e[1] + e[2] * e[2]) || 1;
    {
      for (let j = gr.from; j < gr.to; j++) {
        const k = j * 6, x = D6[k], y = D6[k + 1], z = D6[k + 2];
        const px = e[0] * x + e[4] * y + e[8] * z + e[12], py = e[1] * x + e[5] * y + e[9] * z + e[13], pz = e[2] * x + e[6] * y + e[10] * z + e[14];
        const rx = px - ox, ry = py - oy, rz = pz - oz, t = rx * dx + ry * dy + rz * dz; if (t < .05) continue;
        const score = rx * rx + ry * ry + rz * rz - t * t + .02 * t;          // off the line, and a little: further away
        if (score >= best && (any || score >= bestBack)) continue;
        const nx = e[0] * D6[k + 3] + e[4] * D6[k + 4] + e[8] * D6[k + 5], ny = e[1] * D6[k + 3] + e[5] * D6[k + 4] + e[9] * D6[k + 5], nz = e[2] * D6[k + 3] + e[6] * D6[k + 4] + e[10] * D6[k + 5];
        const facing = (nx * dx + ny * dy + nz * dz) / sc;
        if (facing < .25) { if (score < best) { best = score; any = true; NEAR.anchor = bone; NEAR.p.set(px, py, pz); NEAR.n.set(nx, ny, nz); } }
        else if (!any && score < bestBack) { bestBack = score; NEAR.anchor = bone; NEAR.p.set(px, py, pz); NEAR.n.set(nx, ny, nz); }   // only if nothing faces us
      }
    }
  }
  if (!NEAR.anchor) return false;
  NEAR.n.normalize(); if (NEAR.n.dot(dir) > 0) NEAR.n.negate();
  // slide onto the shot line along the panel's plane when the line passes close by (flat armour: the exact spot)
  const den = NEAR.n.x * dx + NEAR.n.y * dy + NEAR.n.z * dz;
  if (den < -.3) {
    const t = ((NEAR.p.x - ox) * NEAR.n.x + (NEAR.p.y - oy) * NEAR.n.y + (NEAR.p.z - oz) * NEAR.n.z) / den;
    const qx = ox + dx * t - NEAR.p.x, qy = oy + dy * t - NEAR.p.y, qz = oz + dz * t - NEAR.p.z;
    if (t > 0 && qx * qx + qy * qy + qz * qz < .06 * .06) NEAR.p.set(ox + dx * t, oy + dy * t, oz + dz * t);
  }
  return true;
}
function centerOf(root, out) {
  const list = meshesOf(root); if (!list.length) return root.getWorldPosition(out);
  const m = list[0], bs = m.isSkinnedMesh ? (m.boundingSphere || m.geometry.boundingSphere) : m.geometry.boundingSphere;
  if (!bs) return m.getWorldPosition(out);
  return out.copy(bs.center).applyMatrix4(m.matrixWorld);
}
function attached(o) { while (o.parent) o = o.parent; return o.isScene === true; }

// createDecals(scene, F, gfx): F = the effect system from fx.js (sparks, smoke, debris, glow), gfx = 'saver' | 'balanced' | 'high'
export function createDecals(scene, F = null, gfx = 'balanced') {
  const dark = pass(scene, THREE.NormalBlending, 0), hot = pass(scene, THREE.AdditiveBlending, 0);
  const S = [];
  // a mark on a robot's skin keeps its triangle (mesh, corners a b c, barycentric u v, offset ox oy in the triangle's plane, roll):
  // it is rebuilt each frame from the skinned corners, so it bends and slides exactly with the armour
  for (let i = 0; i < MAXN; i++) S.push({ on: false, owner: null, anchor: null, local: new THREE.Matrix4(), mesh: null, gd: null, ia: 0, ib: 0, ic: 0, bu: 0, bv: 0, ox: 0, oy: 0, flip: 1, roll: 0, size: 1, lift: 0, cell: 0, a0: 1, t: 0, life: LIFE, hcell: -1, hsize: 1, heat: 0, hc: new THREE.Color(), grow: 0, hotOnly: false, cool: true });
  const D = { cap: MARK_CAP.balanced, refine: REFINE.balanced, lite: false, frame: 0, used: 0, live: 0, exact: 0, near: 0, F };
  const P = new V(), N = new V(), R = new V(), O = new V(), DIR = new V(), C = new V(), T1 = new V(), Q = new THREE.Quaternion(), Q2 = new THREE.Quaternion(), SC = new V(), M = new THREE.Matrix4(), MI = new THREE.Matrix4();
  const ZUP = new V(0, 0, 1), UP = new V(0, 1, 0), HOTW = new THREE.Color(1, .93, .78), DEEP = new THREE.Color(.55, .06, 0), CC = new THREE.Color();
  const last = { root: null, frame: -1, p: new V(), n: new V(), tg: new V(), bt: new V(), anchor: null, mesh: null, d: null, a: 0, b: 0, c: 0, u: 0, v: 0, flip: 1 };
  const TRI = { mesh: null, d: null, a: 0, b: 0, c: 0, u: 0, v: 0, ox: 0, oy: 0, flip: 1 };
  const SA = new V(), SB = new V(), SC2 = new V(), E1 = new V(), E2 = new V(), NN = new V(), TT = new V(), BT = new V(), XX = new V(), YY = new V();
  let syncN = 0;
  // o.rigid (small GPU or AR room tracking): marks ride their bone rigidly (no per-frame triangle rebuild), at most LITE_CAP of them.
  // o.exact: exact skinned-mesh tests per frame (default by level; 0 = surface samples only, ~15-40 us a hit instead of 0.2-0.6 ms)
  D.setLevel = (g, o = null) => {
    const lite = !!(o && (o === true || o.rigid)), ex = o && o.exact != null ? o.exact : null;
    D.lite = lite; D.cap = lite ? Math.min(LITE_CAP, MARK_CAP[g] || LITE_CAP) : MARK_CAP[g] || MARK_CAP.balanced;
    D.refine = ex != null ? ex : lite ? 1 : REFINE[g] || REFINE.balanced;
    for (let i = 0; i < MAXN; i++) { const x = S[i]; if (!x.on) continue; if (i >= D.cap) { x.on = false; D.live--; } else if (lite && x.mesh) { matrixOf(x, M); x.local.multiplyMatrices(MI.copy(x.anchor.matrixWorld).invert(), M); x.mesh = null; } }
  };
  D.setLevel(gfx);

  function take() {
    let s = null, old = -1;
    for (let i = 0; i < D.cap; i++) { const x = S[i]; if (!x.on) { s = x; break; } const k = x.t / x.life; if (k > old) { old = k; s = x; } }   // free slot, or the one nearest its end
    if (!s.on) D.live++;
    s.on = true; s.t = 0; s.life = LIFE; s.owner = null; s.anchor = null; s.mesh = null; s.gd = null; s.hcell = -1; s.heat = 0; s.grow = 0; s.hotOnly = false; s.a0 = 1; s.hsize = 1; s.cool = true;
    return s;
  }
  // world placement p + n (facing n, random roll, size) stored relative to `anchor` (null: world)
  function place(s, anchor, p, n, size, lift) {
    Q.setFromUnitVectors(ZUP, n); Q2.setFromAxisAngle(ZUP, Math.random() * 6.2832); Q.multiply(Q2);
    T1.copy(p).addScaledVector(n, lift); SC.set(size, size, size); M.compose(T1, Q, SC);
    // anchor.matrixWorld as last drawn: the same pose the hit was found on (the next frames carry the mark along)
    if (anchor) s.local.multiplyMatrices(MI.copy(anchor.matrixWorld).invert(), M);
    else s.local.copy(M);
    s.anchor = anchor;
  }
  // locate the exact spot on the robot's mesh; fills P (point), N (normal), returns the anchor (bone) or null
  function locate(root, point, o, cluster) {
    const stamp = D.frame;
    if (o.dir) DIR.copy(o.dir).normalize();
    else if (o.origin) { if (point) DIR.copy(point); else centerOf(root, DIR); DIR.sub(o.origin).normalize(); }
    else return null;
    if (o.origin) O.copy(o.origin); else O.copy(point || centerOf(root, O)).addScaledVector(DIR, -3);
    // more pellets of the same shot on the same robot: lay them on the plane of the exact hit (a tight cluster, no extra mesh tests)
    if (last.root === root && last.frame === stamp && (cluster || D.used >= D.refine)) {
      const den = DIR.dot(last.n); if (den < -1e-3) {
        const t = T1.copy(last.p).sub(O).dot(last.n) / den; P.copy(O).addScaledVector(DIR, t);
        if (t > 0 && P.distanceToSquared(last.p) < .35 * .35) {
          N.copy(last.n); T1.copy(P).sub(last.p);
          TRI.mesh = last.mesh; TRI.d = last.d; TRI.a = last.a; TRI.b = last.b; TRI.c = last.c; TRI.u = last.u; TRI.v = last.v; TRI.flip = last.flip; TRI.ox = T1.dot(last.tg); TRI.oy = T1.dot(last.bt);
          return last.anchor;
        }
      }
    }
    let ok = false;
    if (D.used < D.refine) {          // exact: skin the robot (once per mesh per frame) and test its triangles
      D.used++;
      ok = rayRobot(root, O, DIR, 200, stamp);
      if (!ok && point) {             // the hit sphere is wider than the armour: aim from the sphere point at the robot's middle,
        centerOf(root, C); T1.copy(C).sub(point); const L = T1.length();     // kept only if that spot is close to where the shot went
        if (L > 1e-3) { T1.divideScalar(L); ok = rayRobot(root, point, T1, L + 1, stamp); if (ok) { R.subVectors(HIT.p, O); const t = R.dot(DIR); ok = R.lengthSq() - t * t < .18 * .18; } }
      }
    }
    if (ok) {
      D.exact++;
      P.copy(HIT.p); N.copy(HIT.n);
      const anchor = boneOf(HIT.mesh, HIT.d, HIT.a, HIT.b, HIT.c);
      TRI.mesh = HIT.mesh.isSkinnedMesh && HIT.d.si ? HIT.mesh : null; TRI.d = HIT.d; TRI.a = HIT.a; TRI.b = HIT.b; TRI.c = HIT.c; TRI.u = HIT.u; TRI.v = HIT.v; TRI.flip = HIT.flip; TRI.ox = TRI.oy = 0;
      last.root = root; last.frame = stamp; last.p.copy(P); last.n.copy(N); last.anchor = anchor;
      last.mesh = TRI.mesh; last.d = HIT.d; last.a = HIT.a; last.b = HIT.b; last.c = HIT.c; last.u = HIT.u; last.v = HIT.v; last.flip = HIT.flip;
      last.tg.copy(HIT.tg); last.bt.crossVectors(HIT.n, HIT.tg);   // tangent frame (as the skin frame is rebuilt in sync)
      return anchor;
    }
    // missed the triangles (or no exact test left this frame): the surface point nearest the shot, riding its bone
    if (!nearestSurface(root, O, DIR)) return null;
    D.near++;
    P.copy(NEAR.p); N.copy(NEAR.n); TRI.mesh = null;
    last.root = root; last.frame = stamp; last.p.copy(P); last.n.copy(N); last.anchor = NEAR.anchor; last.mesh = null; last.d = null;
    last.tg.set(N.y, -N.x, 0); if (last.tg.lengthSq() < 1e-6) last.tg.set(1, 0, 0); last.tg.normalize(); last.bt.crossVectors(N, last.tg);
    return NEAR.anchor;
  }
  // a bullet hit something.
  //  robot:  D.hit(e.model, point, null, weapon, { robot: true, head, dir: ray.d, origin: ray.o })   (exact spot found on the skinned mesh)
  //  shield: D.hit(e.shield.m, point, null, weapon, { shield: true })
  //  grenade on a robot: D.hit(e.model, null, null, 'nade', { robot: true, origin: blastPoint })
  //  any mesh, spot already known: D.hit(mesh, point, normal, weapon, { exact: true })
  D.hit = (target, point, normal, weapon = 'rifle', o = {}) => {
    if (!target) return false;
    const L = LOOK[weapon] || LOOK.rifle, q = F ? F.fx || 1 : 1;
    if (o.shield) return shieldHit(target, point, L);
    let anchor = null; TRI.mesh = null;
    if (o.exact && point && normal) { P.copy(point); N.copy(normal).normalize(); anchor = target; }
    else anchor = locate(target, point, o, weapon === 'shotgun');
    if (!anchor) { return false; }
    // never smaller than L.ang radians as seen by the shooter: a mark must read on a phone at 3-8 m
    const head = !!o.head, size = Math.max(L.size * (head ? 1.2 : 1) * (.85 + Math.random() * .3), L.ang * (o.origin ? P.distanceTo(o.origin) : 5));
    const s = take(); s.owner = target; s.cell = L.cell; s.a0 = weapon === 'nade' ? .8 : .95;
    s.hcell = weapon === 'nade' ? CELL.glow : CELL.rim; s.hsize = L.rim; s.heat = L.heat * (head ? 1.25 : 1); s.hc.set(head ? 0xffb040 : L.hc);
    place(s, anchor, P, N, size, weapon === 'nade' ? .02 : .012);
    s.size = size; s.mesh = null;
    if (TRI.mesh && !D.lite) { s.mesh = TRI.mesh; s.gd = TRI.d; s.ia = TRI.a; s.ib = TRI.b; s.ic = TRI.c; s.bu = TRI.u; s.bv = TRI.v; s.ox = TRI.ox; s.oy = TRI.oy; s.flip = TRI.flip; s.roll = Math.random() * 6.2832; s.size = size; s.lift = weapon === 'nade' ? .02 : .012; }
    // sparks bounce off along the reflected ray, a wisp of smoke curls out of the hole, a chip of armour flies
    if (F) {
      R.copy(DIR).addScaledVector(N, -2 * DIR.dot(N));
      if (weapon === 'nade') { F.smoke && F.smoke.emit(P, { life: 1.4, s0: .15, s1: .7, v: T1.copy(N).multiplyScalar(.4).add(UP), c: 0x1c1b1d, c1: 0x5a5a5e, a0: .5, drag: 1.2, up: .3 }); return true; }
      const ns = Math.max(2, Math.round((L.spark + (head ? 10 : 0)) * q));
      F.spark && F.spark.emit(P, ns, head ? 8 : 6, 1.5, { dir: R, cone: .35, life: head ? .5 : .35, color: head ? 0xffe8b0 : 0xffb060 });
      if (head && F.glow) F.glow.emit(P, { life: .12, s0: .5, s1: 1.3, c: 0xfff0b0 });
      if (F.smoke && !F.lite && Math.random() < .55 * q) F.smoke.emit(T1.copy(P).addScaledVector(N, .03), { life: 1.1 + Math.random() * .5, s0: .04, s1: .3 + size, v: C.copy(N).multiplyScalar(.2).addScaledVector(UP, .35), c: 0x4a4a4e, c1: 0x8c8c90, a0: .32, drag: 1.4, up: .25, delay: .06 });
      if (F.debris && Math.random() < (weapon === 'sniper' || head ? .7 : .25) * q) F.debris.emit(P, weapon === 'sniper' ? 2 : 1, .12, { dir: R });
      if (L.exit) {                      // punch-through: hot metal sprays out of the back
        C.copy(P).addScaledVector(DIR, .25);
        F.spark && F.spark.emit(C, Math.round(L.exit * q), 9, .5, { dir: DIR, cone: .25, life: .45, color: 0xffc070 });
        F.smoke && F.smoke.emit(C, { life: .6, s0: .1, s1: .6, v: T1.copy(DIR).multiplyScalar(2), c: 0x55565a, c1: 0x9a9a9e, a0: .35, drag: 3 });
      }
    }
    return true;
  };
  function shieldHit(m, point, L) {
    if (!point) return false;
    m.getWorldPosition(C); N.copy(point).sub(C); if (N.lengthSq() < 1e-8) return false; N.normalize();
    const r = Math.max(.4, C.distanceTo(point));
    let s = take(); s.owner = m; s.hotOnly = true; s.hcell = CELL.ring; s.hc.set(0x5fc8ff); s.heat = .45; s.life = .45; s.grow = 1; s.hsize = 1; s.cool = false;
    place(s, m, point, N, Math.min(1.4, .55 * r) * (L === LOOK.sniper ? 1.5 : 1), .01);
    s = take(); s.owner = m; s.hotOnly = true; s.hcell = CELL.glow; s.hc.set(0x8fe0ff); s.heat = 1.2; s.life = 1.2; s.hsize = 1; s.cool = false;
    place(s, m, point, N, (L === LOOK.sniper ? .45 : L === LOOK.shotgun ? .16 : .24), .012);
    return true;
  }
  // a shot or a blast on the floor. weapon: 'rifle' | 'shotgun' | 'sniper' | 'nade'; dir = bullet direction (chips bounce off along the reflection)
  D.ground = (point, weapon = 'rifle', size = 1, dir = null) => {
    if (!point) return false;
    const y = F && F.floor != null ? F.floor : point.y; P.set(point.x, y, point.z);
    const s = take(); s.owner = null;
    if (weapon === 'nade') { s.life = 3; s.cell = CELL.scorch; s.a0 = .85; s.hcell = CELL.glow; s.hc.set(0xff5a10); s.heat = 2.5; s.hsize = .45; place(s, null, P, UP, 2.2 * size, .015); return true; }
    s.cell = CELL.chip; s.a0 = .8; s.hcell = CELL.rim; s.hc.set(0xff8a30); s.heat = weapon === 'sniper' ? .9 : .5; s.hsize = .45;
    place(s, null, P, UP, (GROUND[weapon] || GROUND.rifle) * (.8 + Math.random() * .4), .006);
    if (F && dir) { R.copy(dir); R.y = Math.abs(R.y); F.debris && Math.random() < .3 * (F.fx || 1) && F.debris.emit(P, 1, .1, { dir: R }); F.spark && F.spark.emit(P, 3, 4, 1.5, { dir: R, cone: .4, life: .25 }); }
    return true;
  };
  // marks on this robot / shield go away (fade seconds: 0 = at once)
  D.clearFor = (owner, fade = 0) => {
    for (const s of S) if (s.on && s.owner === owner) { if (fade > 0) { s.life = Math.min(s.life, s.t + fade); s.heat = Math.min(s.heat, s.t + fade); } else { s.on = false; D.live--; } }
  };
  D.clear = () => { for (const s of S) s.on = false; D.live = 0; dark.m.count = hot.m.count = 0; dark.m.visible = hot.m.visible = false; };
  D.update = dt => {
    D.frame++; D.used = 0;
    if (!D.live) return;
    for (let i = 0; i < MAXN; i++) { const s = S[i]; if (!s.on) continue; s.t += dt; if (s.t >= s.life) { s.on = false; D.live--; } }
  };
  // instance matrices from the bones as they are drawn this frame (runs inside render, after the scene's matrices update)
  // the mark's matrix from its triangle as skinned this frame (position, normal, tangent; size; roll)
  function skinMatrix(s, out) {
    const d = s.gd, m = s.mesh;
    skinVert(m, d, s.ia, syncN, SA); skinVert(m, d, s.ib, syncN, SB); skinVert(m, d, s.ic, syncN, SC2);
    E1.subVectors(SB, SA); E2.subVectors(SC2, SA); NN.crossVectors(E1, E2); const nl = NN.length(); if (nl < 1e-12) return false;
    NN.multiplyScalar(s.flip / nl); TT.copy(E1).normalize(); BT.crossVectors(NN, TT);
    const c = Math.cos(s.roll), si = Math.sin(s.roll), z = s.size;
    XX.copy(TT).multiplyScalar(c).addScaledVector(BT, si); YY.crossVectors(NN, XX);
    const px = SA.x + E1.x * s.bu + E2.x * s.bv + TT.x * s.ox + BT.x * s.oy + NN.x * s.lift, py = SA.y + E1.y * s.bu + E2.y * s.bv + TT.y * s.ox + BT.y * s.oy + NN.y * s.lift, pz = SA.z + E1.z * s.bu + E2.z * s.bv + TT.z * s.ox + BT.z * s.oy + NN.z * s.lift;
    out.set(XX.x * z, YY.x * z, NN.x * z, px, XX.y * z, YY.y * z, NN.y * z, py, XX.z * z, YY.z * z, NN.z * z, pz, 0, 0, 0, 1);
    return true;
  }
  // where mark s is drawn this frame
  function matrixOf(s, out) {
    if (s.mesh && skinMatrix(s, out)) return out;
    return s.anchor ? out.multiplyMatrices(s.anchor.matrixWorld, s.local) : out.copy(s.local);
  }
  D.matrixOf = matrixOf;
  D.sync = () => {
    let jd = 0, jh = 0; syncN++;
    if (D.live) for (let i = 0; i < MAXN; i++) { const s = S[i];
      if (!s.on) continue;
      if (s.anchor && !attached(s.anchor)) { s.on = false; D.live--; continue; }   // robot gone back to the pool / shield dropped
      matrixOf(s, M);
      const fade = Math.min(1, s.t * 40, (s.life - s.t) / FADE);
      if (!s.hotOnly && fade > .004) {
        dark.m.setMatrixAt(jd, M); dark.aA[jd * 2] = s.a0 * fade; dark.aA[jd * 2 + 1] = s.cell; dark.aC[jd * 3] = dark.aC[jd * 3 + 1] = dark.aC[jd * 3 + 2] = 1; jd++;
      }
      if (s.hcell >= 0 && s.t < s.heat) {
        const k = 1 - s.t / s.heat;                       // 1 white-hot -> 0 cold
        // bullet holes: white-hot, then held bright orange for about a second, then cooling to dull red and out
        if (s.cool) { if (k > .75) CC.copy(s.hc).lerp(HOTW, (k - .75) / .25); else if (k > .3) CC.copy(s.hc); else CC.copy(DEEP).lerp(s.hc, k / .3); }
        else CC.copy(s.hc);
        const g = s.grow ? .25 + .75 * (1 - k * k) : s.hsize * (s.cool ? .8 + .2 * k : 1);
        if (s.grow) M.scale(SC.set(g * s.hsize, g * s.hsize, 1)); else M.scale(SC.set(g, g, 1));
        hot.m.setMatrixAt(jh, M); hot.aA[jh * 2] = (s.grow ? k : s.cool ? Math.min(1, k / .3) : Math.pow(k, 1.3)) * Math.min(1, s.t * 40 + .3, (s.life - s.t) / FADE); hot.aA[jh * 2 + 1] = s.hcell;
        hot.aC[jh * 3] = CC.r; hot.aC[jh * 3 + 1] = CC.g; hot.aC[jh * 3 + 2] = CC.b; jh++;
      }
    }
    flush(dark, jd); flush(hot, jh);
  };
  function flush(p, j) { p.m.count = j; p.m.visible = j > 0; if (j) { p.m.instanceMatrix.needsUpdate = true; p.bA.needsUpdate = true; p.bC.needsUpdate = true; } }
  const prevBR = scene.onBeforeRender;
  scene.onBeforeRender = function (...a) { prevBR.apply(this, a); D.sync(); };
  // build the skinning tables for a robot ahead of the fight (else done on its first hit)
  D.prepare = root => {
    for (const m of meshesOf(root)) { geoData(m.geometry); samplesOf(m); }      // (+ surface samples for the fallback)
    centerOf(root, C); for (let i = 0; i < 60; i++) { O.set(C.x + Math.sin(i) * 6, C.y + 1, C.z + Math.cos(i) * 6); DIR.copy(C).sub(O).normalize(); nearestSurface(root, O, DIR); }   // JIT-warm the fallback
  };
  // loading-time warm-up: one mark of each pass in front of the camera, so both shaders compile with the rest
  D.warm = (on = true) => {
    if (!on) { D.clear(); return; }
    P.set(0, 0, -6); N.set(0, 0, 1);
    let s = take(); s.cell = CELL.rifle; s.hcell = CELL.rim; s.heat = 1; s.hc.set(0xff7a1e); s.t = .1; place(s, null, P, N, .3, 0);
    s = take(); s.hotOnly = true; s.hcell = CELL.ring; s.heat = 1; s.grow = 1; s.hc.set(0x5fc8ff); s.t = .1; P.x = .5; place(s, null, P, N, .3, 0);
    D.sync();
  };
  D.count = () => D.live;
  D.slots = S;
  D.passes = { dark: dark.m, hot: hot.m };
  if (F) F.marks = D;
  return D;
}

/* ======================================================================================================
   MULTIPLAYER: hit marks drawn on people (canvas 2D, on the tracking overlay)
   ====================================================================================================== */
// mpMarks.use(track, gfx)              once per match (track = the js/track.js module)
// mpMarks.add(t, sx, sy, w, zone)      on a shot at track t, sx/sy = screen point (the crosshair); w = weapon; zone = 'head' | 'body' | 'legs'
// mpMarks.block(pid)                   the shot was stopped by that player's spawn shield: show a ripple instead of a burn
// mpMarks.draw(ctx, now)               each overlay frame, after the boxes (ctx already scaled to CSS pixels)
// Each mark is kept in the target's torso frame (shoulder middle, shoulder line, spine) so it rides on the body as they move.
const MPN = 24, MP_CAP = { high: 24, balanced: 16, saver: 8 }, MP_SPARKS = 8, MP_CLUSTER = 5;
const BURST = 160, SPARK_T = 420, BURN = 1000, GONE = 1400;
function mkCanvas(w, h) {
  if (typeof OffscreenCanvas !== 'undefined') return new OffscreenCanvas(w, h);
  if (typeof document !== 'undefined') { const c = document.createElement('canvas'); c.width = w; c.height = h; return c; }
  return null;
}
function sprite(s, draw) { const c = mkCanvas(s, s); if (!c) return null; const x = c.getContext('2d'); if (x) draw(x, s / 2); return c; }
function makeSprites() {
  const rad = (x, r, stops) => { const g = x.createRadialGradient(r, r, 0, r, r, r); for (const [o, c] of stops) g.addColorStop(o, c); x.fillStyle = g; x.fillRect(0, 0, r * 2, r * 2); };
  const streaks = x => (x2, r) => {
    x2.globalCompositeOperation = 'lighter';
    for (let k = 0; k < 9; k++) {
      const a = k / 9 * 6.2832 + Math.random() * .5, l = r * (.55 + Math.random() * .45), w = 1.5 + Math.random() * 2.5;
      const g = x2.createLinearGradient(r, r, r + Math.cos(a) * l, r + Math.sin(a) * l); g.addColorStop(0, 'rgba(255,250,220,1)'); g.addColorStop(.4, 'rgba(255,190,90,.8)'); g.addColorStop(1, 'rgba(255,120,40,0)');
      x2.strokeStyle = g; x2.lineWidth = w; x2.lineCap = 'round'; x2.beginPath(); x2.moveTo(r, r); x2.lineTo(r + Math.cos(a) * l, r + Math.sin(a) * l); x2.stroke();
    }
  };
  return {
    flash: sprite(64, (x, r) => rad(x, r, [[0, 'rgba(255,255,255,1)'], [.2, 'rgba(255,240,190,.9)'], [.5, 'rgba(255,160,60,.35)'], [1, 'rgba(255,120,40,0)']])),
    flashH: sprite(64, (x, r) => rad(x, r, [[0, 'rgba(255,255,255,1)'], [.25, 'rgba(255,225,120,.95)'], [.55, 'rgba(255,170,40,.4)'], [1, 'rgba(255,140,20,0)']])),
    streak: [0, 1, 2].map(i => sprite(128, streaks(i))),
    spark: sprite(16, (x, r) => rad(x, r, [[0, 'rgba(255,255,240,1)'], [.4, 'rgba(255,200,110,.8)'], [1, 'rgba(255,140,40,0)']])),
    burn: sprite(64, (x, r) => {   // scorched skin of the suit: dark core, charred ring, soft soot
      rad(x, r, [[0, 'rgba(10,6,4,.95)'], [.22, 'rgba(30,14,8,.9)'], [.4, 'rgba(60,24,10,.55)'], [.7, 'rgba(30,20,16,.2)'], [1, 'rgba(30,20,16,0)']]);
    }),
    hot: sprite(64, (x, r) => rad(x, r, [[0, 'rgba(255,240,200,1)'], [.18, 'rgba(255,170,60,.95)'], [.4, 'rgba(255,80,20,.55)'], [.7, 'rgba(200,30,10,.15)'], [1, 'rgba(160,20,0,0)']])),
    ring: sprite(64, (x, r) => rad(x, r, [[0, 'rgba(90,200,255,0)'], [.6, 'rgba(90,200,255,0)'], [.8, 'rgba(160,230,255,.95)'], [.9, 'rgba(90,200,255,.4)'], [1, 'rgba(90,200,255,0)']]))
  };
}
export const mpMarks = (() => {
  let TR = null, SP = null, cap = MP_CAP.balanced, nspark = 6;
  const S = [];
  for (let i = 0; i < MPN; i++) S.push({ on: false, t: null, pid: null, born: 0, ux: 0, uy: 0, bx: 0, by: 0, w: 'rifle', head: false, blk: false, st: 0, rot: 0, sp: new Float32Array(MP_SPARKS * 4), cl: new Float32Array(MP_CLUSTER * 2) });
  const F = { ox: 0, oy: 0, ax: 0, ay: 0, dx: 0, dy: 0, u: 0 };       // a body frame on screen: origin, across (half width), down (spine)
  const B = { ox: 0, oy: 0, ax: 0, ay: 0, dx: 0, dy: 0, u: 0 };
  let sx0 = 0, sy0 = 0, skx = 1, sky = 1;                               // video (0..1) -> screen, refreshed per draw
  const scr = () => { const a = TR.toScreen(0, 0), b = TR.toScreen(1, 1); sx0 = a[0]; sy0 = a[1]; skx = b[0] - a[0]; sky = b[1] - a[1]; };
  // torso frame of track t at the frame on screen; false if it has no torso. box frame always (when it has a box)
  function frames(t, now) {
    let okT = false, okB = false;
    if (!t || !t.box) return 0;
    const core = TR.core, vw = (core && core.vw) || 1280, vh = (core && core.vh) || 720;
    let ox = 0, oy = 0;
    if (core && core.offset) { const o = core.offset(t, TR.shown ? TR.shown() : now); ox = o[0]; oy = o[1]; }
    const parts = t.sh && t.sh.parts;
    if (parts) for (let i = 0; i < parts.length; i++) {
      const p = parts[i]; if (p.k !== 'p' || p.z !== 'body' || !p.pts || p.pts.length < 4) continue;
      const P = p.pts, kx = skx / vw, ky = sky / vh, cx = sx0 + ox * kx, cy = sy0 + oy * ky;    // video px -> screen: c + v * k
      const tx = cx + (P[0][0] + P[1][0]) / 2 * kx, ty = cy + (P[0][1] + P[1][1]) / 2 * ky, bx = cx + (P[2][0] + P[3][0]) / 2 * kx, by = cy + (P[2][1] + P[3][1]) / 2 * ky;
      F.ox = tx; F.oy = ty; F.ax = (P[0][0] - P[1][0]) / 2 * kx; F.ay = (P[0][1] - P[1][1]) / 2 * ky; F.dx = bx - tx; F.dy = by - ty; F.u = Math.hypot(F.dx, F.dy);
      okT = F.u > 4 && Math.abs(F.ax * F.dy - F.ay * F.dx) > 4; break;
    }
    const b = t.box, x0 = sx0 + (b.x0 + ox / vw) * skx, x1 = sx0 + (b.x1 + ox / vw) * skx, y0 = sy0 + (b.y0 + oy / vh) * sky, y1 = sy0 + (b.y1 + oy / vh) * sky;
    B.ox = (x0 + x1) / 2; B.oy = y0; B.ax = (x1 - x0) / 2; B.ay = 0; B.dx = 0; B.dy = y1 - y0; B.u = (y1 - y0) * .4;
    okB = B.ax > 2 && B.dy > 4;
    return (okT ? 1 : 0) | (okB ? 2 : 0);
  }
  const solve = (f, x, y, out, k) => {   // x,y = f.o + u*f.a + v*f.d
    const px = x - f.ox, py = y - f.oy, det = f.ax * f.dy - f.ay * f.dx;
    out[k] = (px * f.dy - py * f.dx) / det; out[k + 1] = (f.ax * py - f.ay * px) / det;
  };
  const UV = new Float32Array(4);
  const M = {
    use(track, gfx = 'balanced') { TR = track; cap = MP_CAP[gfx] || MP_CAP.balanced; nspark = gfx === 'saver' ? 3 : gfx === 'high' ? 8 : 6; if (!SP) SP = makeSprites(); M.clear(); },
    clear() { for (const s of S) { s.on = false; s.t = null; } },
    count() { let n = 0; for (const s of S) if (s.on) n++; return n; },
    add(t, sx, sy, w = 'rifle', zone = 'body', now = performance.now()) {
      if (!TR || !t) return false;
      scr(); const f = frames(t, now); if (!f) return false;
      let s = null, old = -1;
      for (let i = 0; i < cap; i++) { const x = S[i]; if (!x.on) { s = x; break; } if (now - x.born > old) { old = now - x.born; s = x; } }
      if (f & 1) solve(F, sx, sy, UV, 0); if (f & 2) solve(B, sx, sy, UV, 2);
      s.on = true; s.t = t; s.pid = t.pid; s.born = now; s.ux = f & 1 ? UV[0] : NaN; s.uy = UV[1]; s.bx = f & 2 ? UV[2] : NaN; s.by = UV[3];
      s.w = w; s.head = zone === 'head'; s.blk = false; s.st = Math.floor(Math.random() * 3); s.rot = Math.random() * 6.2832;
      for (let k = 0; k < MP_SPARKS; k++) { const a = Math.random() * 6.2832, v = .9 + Math.random() * 1.6; s.sp[k * 4] = Math.cos(a) * v; s.sp[k * 4 + 1] = Math.sin(a) * v - .6; s.sp[k * 4 + 2] = .5 + Math.random() * .5; s.sp[k * 4 + 3] = .6 + Math.random() * .4; }
      for (let k = 0; k < MP_CLUSTER; k++) { const a = k / MP_CLUSTER * 6.2832 + Math.random() * .8, r = k ? .05 + Math.random() * .06 : 0; s.cl[k * 2] = Math.cos(a) * r; s.cl[k * 2 + 1] = Math.sin(a) * r; }
      return true;
    },
    block(pid, now = performance.now()) { for (const s of S) if (s.on && s.pid === pid && now - s.born < 700) s.blk = true; },
    draw(ctx, now = performance.now()) {
      if (!TR || !SP || !SP.flash) return;
      let any = false; for (const s of S) if (s.on) { if (now - s.born > GONE) { s.on = false; s.t = null; } else any = true; }
      if (!any) return;
      scr(); ctx.save();
      for (const s of S) {
        if (!s.on) continue;
        const t = s.t; if (!t.box || now - t.seen > 500) continue;       // out of sight: not drawn (comes back if they do, until it expires)
        const fr = frames(t, now); let f = null, u = 0, v = 0;
        if ((fr & 1) && s.ux === s.ux) { f = F; u = s.ux; v = s.uy; } else if ((fr & 2) && s.bx === s.bx) { f = B; u = s.bx; v = s.by; }
        else if (fr & 1) { f = F; u = 0; v = .35; } else continue;
        const x = f.ox + u * f.ax + v * f.dx, y = f.oy + u * f.ay + v * f.dy, U = Math.max(14, Math.min(400, f.u)), a = now - s.born;
        const big = s.head ? 1.45 : s.w === 'sniper' ? 1.3 : s.w === 'shotgun' ? 1.1 : 1;
        if (s.blk) {                                                     // spawn shield took it: an energy ripple
          if (a < 600) { const k = a / 600, r = U * (.12 + .45 * k) * big; ctx.globalCompositeOperation = 'lighter'; ctx.globalAlpha = 1 - k; ctx.drawImage(SP.ring, x - r, y - r, r * 2, r * 2); }
          continue;
        }
        // the burn left on the body: dark scorch, glowing hot then cooling, gone after ~1.4 s
        if (a < GONE) {
          const n = s.w === 'shotgun' ? MP_CLUSTER : 1, r0 = U * (s.w === 'shotgun' ? .045 : s.w === 'sniper' ? .1 : .065) * (s.head ? 1.25 : 1);
          const fade = a < BURN ? 1 : 1 - (a - BURN) / (GONE - BURN), heat = Math.max(0, 1 - a / (BURN * .8));
          for (let k = 0; k < n; k++) {
            const cx = x + s.cl[k * 2] * U, cy = y + s.cl[k * 2 + 1] * U, r = r0 * (k ? .8 : 1);
            ctx.globalCompositeOperation = 'source-over'; ctx.globalAlpha = .85 * fade; ctx.drawImage(SP.burn, cx - r, cy - r, r * 2, r * 2);
            if (heat > 0) { const rh = r * (1.1 + .5 * heat); ctx.globalCompositeOperation = 'lighter'; ctx.globalAlpha = heat * heat; ctx.drawImage(SP.hot, cx - rh, cy - rh, rh * 2, rh * 2); }
          }
        }
        // impact: white flash, radial streaks, sparks thrown out and falling
        if (a < BURST) {
          const k = a / BURST, r = U * (.22 + .3 * k) * big, rs = U * (.3 + .55 * k) * big;
          ctx.globalCompositeOperation = 'lighter';
          ctx.globalAlpha = 1 - k; ctx.drawImage(s.head ? SP.flashH : SP.flash, x - r, y - r, r * 2, r * 2);
          ctx.globalAlpha = Math.pow(1 - k, 1.5); const st = SP.streak[s.st]; if (st) ctx.drawImage(st, x - rs, y - rs, rs * 2, rs * 2);
        }
        if (a < SPARK_T) {
          const ns = Math.min(MP_SPARKS, nspark + (s.head ? 3 : 0) + (s.w === 'sniper' ? 2 : 0)), q = a / 1000;
          ctx.globalCompositeOperation = 'lighter';
          for (let k = 0; k < ns; k++) {
            const life = s.sp[k * 4 + 3] * SPARK_T; if (a > life) continue;
            const sp = U * .9 * big, px = x + s.sp[k * 4] * sp * q, py = y + (s.sp[k * 4 + 1] * sp * q + U * 2.2 * q * q), r = 2 + 3 * s.sp[k * 4 + 2] * (1 - a / life);
            ctx.globalAlpha = 1 - a / life; ctx.drawImage(SP.spark, px - r, py - r, r * 2, r * 2);
          }
        }
      }
      ctx.restore();
    }
  };
  return M;
})();
