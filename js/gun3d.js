// First-person guns with procedural tactical gloves and sleeves, recoil, ADS, sway, inspect, hand-animated reloads,
// pump / bolt / slide actions, muzzle flash + the menu showcase. Rifle, shotgun and sniper are Quaternius CC0 models;
// the VIPER-9 pistol, the gloves, sleeves, rifle magazine and sniper bolt handle are built here in code (original design).
// Every mesh, key frame and vector is made once (load, weapon switch or reload start); the per-frame code allocates nothing.
import * as THREE from 'three';
import { instance, envFor, quality } from './assets.js';
import { settings } from './ui.js';
import { sfx } from './audio.js';

const V = THREE.Vector3, Q = THREE.Quaternion, M4 = THREE.Matrix4;
const MODEL = { rifle: ['Gun_Rifle', -Math.PI / 2, .78], shotgun: ['Gun_Shotgun', Math.PI / 2, .82], sniper: ['Gun_Sniper', -Math.PI / 2, 1.02] };
const PI = Math.PI;

/* ---------- small geometry builder (flat arrays -> one non-indexed BufferGeometry with vertex colours) ---------- */
const CC = new THREE.Color(), _a = new V(), _b = new V(), _c = new V(), _n = new V(), _m3 = new THREE.Matrix3();
class GB {
  constructor() { this.P = []; this.N = []; this.C = []; this.m = null; this.col(0xffffff); }
  col(hex) { CC.setHex(hex); this.r = CC.r; this.g = CC.g; this.bl = CC.b; return this; }
  xf(m) { this.m = m; if (m) _m3.getNormalMatrix(m); return this; }
  // one triangle; na/nb/nc = vertex normals (the winding is fixed to face along them)
  tri(a, b, c, na, nb, nc) {
    _n.set(na[0] + nb[0] + nc[0], na[1] + nb[1] + nc[1], na[2] + nb[2] + nc[2]);
    _a.fromArray(a); _b.fromArray(b); _c.fromArray(c);
    const f = _b.clone().sub(_a).cross(_c.clone().sub(_a));
    if (f.dot(_n) < 0) { [b, c] = [c, b]; [nb, nc] = [nc, nb]; }
    for (const [p, n] of [[a, na], [b, nb], [c, nc]]) {
      _a.fromArray(p); _b.fromArray(n); if (this.m) { _a.applyMatrix4(this.m); _b.applyMatrix3(_m3); } _b.normalize();
      this.P.push(_a.x, _a.y, _a.z); this.N.push(_b.x, _b.y, _b.z); this.C.push(this.r, this.g, this.bl);
    }
    return this;
  }
  quad(a, b, c, d, na, nb, nc, nd) { this.tri(a, b, c, na, nb, nc); return this.tri(a, c, d, na, nc, nd); }
  // tube along z through rings [z, rx, ry, (cx, cy)]; smooth sides, flat caps; colour(ring index, side angle) optional
  tube(rings, seg, cap0 = true, cap1 = true, colour = null, phase = 0) {
    const R = rings.map(r => { const out = []; for (let j = 0; j < seg; j++) { const a = phase + j / seg * PI * 2, cx = r[3] || 0, cy = r[4] || 0; out.push([cx + r[1] * Math.cos(a), cy + r[2] * Math.sin(a), r[0], a]); } return out; });
    const nrm = (i, j) => {
      const r = rings[i], a = R[i][j][3], p = rings[Math.max(0, i - 1)], q = rings[Math.min(rings.length - 1, i + 1)];
      const dz = q[0] - p[0] || 1e-6, dr = ((q[1] + q[2]) - (p[1] + p[2])) / 2;
      return [Math.cos(a) * r[2], Math.sin(a) * r[1], -dr / dz * (r[1] + r[2]) / 2];
    };
    for (let i = 0; i < rings.length - 1; i++) for (let j = 0; j < seg; j++) {
      const k = (j + 1) % seg; if (colour) this.col(colour(i, R[i][j][3]));
      this.quad(R[i][j], R[i][k], R[i + 1][k], R[i + 1][j], nrm(i, j), nrm(i, k), nrm(i + 1, k), nrm(i + 1, j));
    }
    const cap = (i, s) => { const z = rings[i][0], c = [rings[i][3] || 0, rings[i][4] || 0, z], n = [0, 0, s]; if (colour) this.col(colour(i, -1)); for (let j = 0; j < seg; j++) this.tri(c, R[i][j], R[i][(j + 1) % seg], n, n, n); };
    const dir = Math.sign(rings[rings.length - 1][0] - rings[0][0]) || 1;
    if (cap0) cap(0, -dir); if (cap1) cap(rings.length - 1, dir);
    return this;
  }
  // flat-shaded prism: convex outline pts [[x, y], ...] in the xy plane, from z0 to z1
  prism(pts, z0, z1) {
    let A = 0; for (let i = 0; i < pts.length; i++) { const p = pts[i], q = pts[(i + 1) % pts.length]; A += p[0] * q[1] - q[0] * p[1]; }
    const s = A >= 0 ? 1 : -1;
    for (let i = 0; i < pts.length; i++) {
      const p = pts[i], q = pts[(i + 1) % pts.length], n = [s * (q[1] - p[1]), -s * (q[0] - p[0]), 0];
      this.quad([p[0], p[1], z0], [q[0], q[1], z0], [q[0], q[1], z1], [p[0], p[1], z1], n, n, n, n);
    }
    const cx = pts.reduce((t, p) => t + p[0], 0) / pts.length, cy = pts.reduce((t, p) => t + p[1], 0) / pts.length;
    for (const [z, d] of [[z0, Math.sign(z0 - z1)], [z1, Math.sign(z1 - z0)]]) { const n = [0, 0, d]; for (let i = 0; i < pts.length; i++) { const p = pts[i], q = pts[(i + 1) % pts.length]; this.tri([cx, cy, z], [p[0], p[1], z], [q[0], q[1], z], n, n, n); } }
    return this;
  }
  box(cx, cy, cz, sx, sy, sz) { const x = sx / 2, y = sy / 2; return this.prism([[cx - x, cy - y], [cx + x, cy - y], [cx + x, cy + y], [cx - x, cy + y]], cz - sz / 2, cz + sz / 2); }
  geo() {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(this.P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(this.N, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(this.C, 3));
    g.computeBoundingSphere(); return g;
  }
}
const tilt = (rx, ry = 0, rz = 0, x = 0, y = 0, z = 0) => new M4().makeRotationFromEuler(new THREE.Euler(rx, ry, rz)).setPosition(x, y, z);

/* ---------- gloves + sleeves: 3 instanced draw calls for both arms ---------- */
// hand frame: wrist centre at the origin, fingers along -Z, back of the hand +Y, palm -Y; right thumb on -X.
// The left hand is the same rig mirrored in x (its thumb and index on +X).
const AC = { glove: 0x2d3036, palm: 0x5b4a3a, guard: 0x141619, strap: 0x434a36, panel: 0x3d424a, sleeve: 0x34415a, cuff: 0x222a3a };
// index, middle, ring, pinky: knuckle x, y, z, rest yaw, segment lengths, width, height/width;  thumb: from the heel of the palm
const FING = [
  { x: -.0265, y: .002, z: -.092, yaw: .05, len: [.041, .025, .021], w: .0205, h: .88 },
  { x: -.0085, y: .003, z: -.096, yaw: 0, len: [.045, .028, .022], w: .021, h: .88 },
  { x: .0095, y: .002, z: -.093, yaw: -.05, len: [.042, .026, .021], w: .0198, h: .88 },
  { x: .0265, y: 0, z: -.085, yaw: -.13, len: [.034, .021, .019], w: .0178, h: .88 },
  { x: -.031, y: -.007, z: -.026, yaw: .72, roll: .95, len: [.042, .032, .027], w: .0235, h: .86 }
];
let ARMGEO = null;
function armGeo() {
  if (ARMGEO) return ARMGEO;
  // one finger segment: unit octagon along -Z from 0 to -1, rounded at both ends; underside in the palm leather colour
  const f = new GB().tube([[.06, .26, .26], [-.06, .5, .5], [-.86, .5, .5], [-1.02, .3, .3]], 8, true, true, (i, a) => a !== -1 && Math.sin(a) < -.4 ? AC.palm : AC.glove, PI / 8);
  // palm: rounded slab (leather underneath), hard knuckle guard, ribbed back panel, wrist cuff with a strap tab
  const p = new GB();
  p.tube([[.012, .035, .0165], [-.03, .0425, .0185], [-.07, .045, .0165], [-.1, .043, .0125]], 12, false, true, (i, a) => a !== -1 && Math.sin(a) < -.35 ? AC.palm : AC.glove);
  p.col(AC.guard).xf(tilt(0, PI / 2, 0, 0, .0135, -.083)).tube([[-.041, .009, .0055], [-.033, .012, .009], [.033, .012, .009], [.041, .009, .0055]], 6);
  p.xf(null).col(AC.panel).box(0, .0185, -.042, .05, .004, .012).box(0, .0175, -.058, .046, .004, .01);
  p.col(AC.strap).tube([[.02, .035, .021], [.008, .039, .024], [-.006, .038, .022]], 12, true, false);
  p.col(AC.guard).box(0, .024, .006, .026, .005, .016);
  // sleeve from the wrist (z = 0) back to past the elbow (+Z): rolled cuff, then the jacket sleeve
  const s = new GB().tube([[-.012, .038, .034], [.002, .044, .04], [.034, .044, .04], [.0345, .041, .037], [.24, .044, .041], [.56, .05, .046]], 12, true, true, i => i < 2 ? AC.cuff : AC.sleeve);
  return ARMGEO = { finger: f.geo(), palm: p.geo(), sleeve: s.geo() };
}
// finger shapes for the right hand: per finger [yaw, roll, curl1, curl2, curl3] (index, middle, ring, pinky, thumb)
const fs5 = (...a) => Float32Array.from(a.flat());
const SHAPE = {
  relax: fs5([0, 0, .3, .35, .2], [0, 0, .32, .38, .22], [0, 0, .35, .4, .22], [0, 0, .4, .42, .25], [0, 0, .15, .2, .15]),
  grip: fs5([.06, 0, .45, .7, .45], [0, 0, 1.45, 1.6, .95], [0, 0, 1.5, 1.6, .95], [0, 0, 1.55, 1.5, .9], [-.1, .2, .55, .55, .35]),
  wrap: fs5([0, 0, 1.05, 1.15, .75], [0, 0, 1.1, 1.2, .8], [0, 0, 1.15, 1.2, .8], [0, 0, 1.2, 1.2, .8], [.1, 0, .2, .25, .2]),
  mag: fs5([0, 0, 1.0, 1.25, .8], [0, 0, 1.15, 1.35, .85], [0, 0, 1.25, 1.35, .85], [0, 0, 1.3, 1.35, .85], [-.25, .3, .55, .45, .3]),
  pinch: fs5([.05, 0, .75, .95, .55], [0, 0, 1.4, 1.55, .95], [0, 0, 1.5, 1.6, .95], [0, 0, 1.55, 1.55, .9], [-.35, .45, .7, .55, .45]),
  flat: fs5([.05, 0, .08, .1, .05], [0, 0, .08, .1, .05], [-.04, 0, .1, .12, .06], [-.1, 0, .12, .12, .08], [.25, -.2, .05, .1, .05]),
  cup: fs5([0, 0, .9, 1.05, .7], [0, 0, 1.0, 1.15, .75], [0, 0, 1.05, 1.15, .75], [0, 0, 1.1, 1.15, .75], [.05, 0, .1, .15, .1]),
  claw: fs5([0, 0, .7, .9, .55], [0, 0, .75, .95, .6], [0, 0, .8, .95, .6], [0, 0, .85, .95, .6], [-.2, .35, .45, .4, .3])
};
// trigger pull: added to the index finger of the grip shape
const PULL = [0, 0, .18, .42, .3];

// a hand placement: c = palm centre (gun space), k = knuckle line direction (pinky -> index), u = back of the hand
const _x = new V(), _y = new V(), _z = new V(), _bm = new M4();
function mkPose(c, k, u, shape, left) {
  const p = { p: new V(), q: new Q(), f: new Float32Array(25) };
  _y.fromArray(u).normalize(); _x.fromArray(k).normalize(); if (!left) _x.negate();          // hand +X: pinky (right), index (left)
  _x.addScaledVector(_y, -_x.dot(_y)).normalize(); _z.crossVectors(_x, _y);
  _bm.makeBasis(_x, _y, _z); p.q.setFromRotationMatrix(_bm);
  p.p.fromArray(c).addScaledVector(_y, .016).addScaledVector(_z, .05);                      // palm centre -> wrist
  p.f.set(SHAPE[shape] || SHAPE.relax); return p;
}
const poseCopy = (o, a) => { o.p.copy(a.p); o.q.copy(a.q); o.f.set(a.f); return o; };
function poseMix(o, a, b, tp, tq, tf) {
  o.p.lerpVectors(a.p, b.p, tp); o.q.slerpQuaternions(a.q, b.q, tq);
  for (let i = 0; i < 25; i++) o.f[i] = a.f[i] + (b.f[i] - a.f[i]) * tf; return o;
}

function createArms(mat) {
  const G = armGeo(), root = new THREE.Object3D();
  const palms = new THREE.InstancedMesh(G.palm, mat, 2), sleeves = new THREE.InstancedMesh(G.sleeve, mat, 2), fingers = new THREE.InstancedMesh(G.finger, mat, 30);
  for (const m of [palms, sleeves, fingers]) { m.frustumCulled = false; m.instanceMatrix.setUsage(THREE.DynamicDrawUsage); }
  const hands = [1, -1].map(mir => {
    const h = new THREE.Object3D(); root.add(h);
    const fing = FING.map(D => {
      const base = new THREE.Object3D(); base.position.set(D.x * mir, D.y, D.z); base.rotation.order = 'YZX'; h.add(base);
      let par = base; const segs = [];
      for (let s = 0; s < 3; s++) {
        const g = new THREE.Object3D(); if (s) g.position.z = -D.len[s - 1]; par.add(g);
        const w = D.w * [1, .93, .86][s], ov = w * .32, vis = new THREE.Object3D();
        vis.position.z = ov; vis.scale.set(w, w * D.h, D.len[s] + ov + (s < 2 ? w * .2 : 0)); g.add(vis);
        segs.push(g, vis); par = g;
      }
      return { base, segs, D };
    });
    return { h, fing, mir };
  });
  // knuckle pads: proximal segments a shade darker
  for (let i = 0; i < 30; i++) fingers.setColorAt(i, CC.setScalar(i % 3 === 0 && i % 15 < 12 ? .72 : 1));
  const tq = new Q(), dir = new V(), wr = new V(), Z = new V(0, 0, 1), one = new V(1, 1, 1), M = new M4();
  return {
    meshes: [palms, sleeves, fingers],
    // poses R, L (gun space) and elbows (gun space) -> instance matrices
    set(R, L, eR, eL) {
      for (let k = 0; k < 2; k++) {
        const H = hands[k], P = k ? L : R, f = P.f, m = H.mir;
        H.h.position.copy(P.p); H.h.quaternion.copy(P.q);
        for (let i = 0; i < 5; i++) {
          const F = H.fing[i], D = F.D, o = i * 5;
          F.base.rotation.set(0, (D.yaw + f[o]) * m, ((D.roll || 0) + f[o + 1]) * m);
          F.segs[0].rotation.x = -f[o + 2]; F.segs[2].rotation.x = -f[o + 3]; F.segs[4].rotation.x = -f[o + 4];
        }
      }
      root.updateMatrixWorld(true);
      for (let k = 0; k < 2; k++) {
        const H = hands[k]; palms.setMatrixAt(k, H.h.matrixWorld);
        for (let i = 0; i < 5; i++) for (let s = 0; s < 3; s++) fingers.setMatrixAt(k * 15 + i * 3 + s, H.fing[i].segs[s * 2 + 1].matrixWorld);
        // the sleeve leaves the wrist towards the elbow (the wrist bends freely; the cuff hides the joint)
        wr.set(0, 0, .004).applyMatrix4(H.h.matrixWorld); dir.copy(k ? eL : eR).sub(wr).normalize();
        tq.setFromUnitVectors(Z, dir); M.compose(wr, tq, one); sleeves.setMatrixAt(k, M);
      }
      palms.instanceMatrix.needsUpdate = sleeves.instanceMatrix.needsUpdate = fingers.instanceMatrix.needsUpdate = true;
    },
    hand: k => hands[k].h
  };
}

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
  const mk = list => { const g = new THREE.BufferGeometry(); for (const k in geo.attributes) g.setAttribute(k, geo.attributes[k]); g.setIndex(list); g.computeBoundingSphere(); return g; };
  return { rest: mk(keep), part: mk(part), box };
}
// cut the matching piece out of a model mesh and hang it on a pivot group (gun space) at the piece's own place
function cutPart(g, test, pivotAt) {
  let r = null, o = null;
  g.traverse(x => { if (!r && x.isMesh) { const s = splitParts(x, test); if (s) { r = s; o = x; } } });
  if (!r) return null;
  o.geometry = r.rest;
  const pb = r.box.clone().applyMatrix4(o.matrixWorld), pivot = new THREE.Group(); pivotAt(pb, pivot.position);
  const m = new THREE.Mesh(r.part, o.material); o.matrixWorld.decompose(m.position, m.quaternion, m.scale); m.position.sub(pivot.position);
  pivot.add(m); g.add(pivot); return { pivot, box: pb };
}

// procedural parts share two materials (vertex colours): gun metal and polymer
let PMAT = null;
const procMats = () => PMAT || (PMAT = {
  metal: new THREE.MeshStandardMaterial({ vertexColors: true, metalness: .55, roughness: .42 }),
  poly: new THREE.MeshStandardMaterial({ vertexColors: true, metalness: .1, roughness: .7 })
});
const BRASS = 0xc9993f;

// rifle magazine (the model has none): slightly curved polymer magazine; pivot = top centre, hangs down -Y, front -Z
function rifleMag() {
  const b = new GB(), side = tilt(0, PI / 2, 0);
  b.xf(side).col(0x2a2d32).prism([[-.021, .004], [.021, .004], [.024, -.064], [-.017, -.064]], -.0115, .0115)
    .prism([[-.017, -.063], [.024, -.063], [.031, -.117], [-.009, -.117]], -.0115, .0115)
    .col(0x1d1f23).prism([[-.012, -.03], [.016, -.03], [.019, -.052], [-.01, -.052]], -.0125, .0125)          // grip panels
    .prism([[-.006, -.075], [.022, -.075], [.026, -.098], [-.003, -.098]], -.0125, .0125)
    .col(0x17181b).prism([[-.012, -.116], [.035, -.116], [.035, -.127], [-.012, -.127]], -.0135, .0135);       // base plate
  b.xf(null).col(BRASS).box(0, .006, -.006, .008, .006, .026);                                                     // top round
  const m = new THREE.Mesh(b.geo(), procMats().poly); m.name = 'mag'; return m;
}
// sniper bolt handle (right side): pivot on the bore axis line; lift = rotate about Z, pull = move +Z
function boltHandle() {
  const b = new GB().col(0x30343a);
  b.xf(tilt(0, PI / 2, 0, .006, 0, 0)).tube([[0, .0035, .0035], [.026, .0035, .0035]], 6);
  b.col(0x1c1e22).xf(tilt(0, PI / 2, 0, .032, -.004, 0)).tube([[-.006, .004, .004], [-.002, .0085, .0085], [.006, .0085, .0085], [.009, .005, .005]], 8);
  const m = new THREE.Mesh(b.geo(), procMats().metal); m.name = 'bolt'; return m;
}

/* ---------- VIPER-9: original procedural semi-auto pistol (slide, frame, grip, guard, sights, magazine) ---------- */
// gun space like the models: sight line y = 0, muzzle -Z, grip top at z = 0
const PISTOL = { len: .21, muzzle: [0, -.0185, -.174], anchor: [0, -.044, .014], rake: -.31, magH: .104 };
function buildPistol() {
  const g = new THREE.Group(), M = procMats();
  // frame: dust cover, rail, trigger guard, trigger, grip with panels, beavertail
  const f = new GB().col(0x22252a);
  f.prism([[-.0118, -.03], [.0118, -.03], [.0118, -.041], [.0085, -.045], [-.0085, -.045], [-.0118, -.041]], -.152, .03);
  f.col(0x191b1f).box(0, -.0475, -.118, .016, .005, .05);                                                                // accessory rail
  f.col(0x22252a).xf(tilt(-.35, 0, 0, 0, -.054, -.083)).box(0, 0, 0, .0105, .026, .007)                                  // trigger guard front
    .xf(null).box(0, -.0655, -.046, .0105, .0045, .068);                                                               // guard bottom
  f.col(0x30343a).xf(tilt(.25, 0, 0, 0, -.052, -.036)).box(0, 0, 0, .0055, .018, .0045);                                  // trigger
  const gx = tilt(PISTOL.rake, 0, 0, 0, -.04, .016);
  f.col(0x1e2025).xf(gx).prism([[-.0145, .004], [.0145, .004], [.0158, -.03], [.0158, -.085], [.0145, -.098], [-.0145, -.098], [-.0158, -.085], [-.0158, -.03]], -.0205, .0205);
  f.col(0x131417).xf(gx).box(.0161, -.052, .002, .0016, .055, .03).box(-.0161, -.052, .002, .0016, .055, .03);            // stippled grip panels
  f.col(0x22252a).xf(tilt(.15, 0, 0, 0, -.033, .036)).box(0, 0, 0, .02, .007, .026);                                       // beavertail
  const frame = new THREE.Mesh(f.geo(), M.poly); g.add(frame);
  // slide: chamfered top, rear serrations, ejection port, cyan accent line, sights, barrel crown
  const s = new GB().col(0x3a3e45);
  s.prism([[-.0132, -.03], [.0132, -.03], [.0132, -.0075], [.0085, -.0035], [-.0085, -.0035], [-.0132, -.0075]], -.168, .03);
  s.col(0x23262b); for (let i = 0; i < 5; i++) { const z = .004 + i * .0052; s.box(.0136, -.017, z, .0012, .019, .0024).box(-.0136, -.017, z, .0012, .019, .0024); }
  s.col(0x15171a).box(.0045, -.0033, -.04, .011, .0012, .036);                                                            // ejection port
  s.col(0x2aa7b8).box(.0134, -.024, -.09, .0012, .0018, .1).box(-.0134, -.024, -.09, .0012, .0018, .1);                   // accent line
  s.col(0x15171a).box(.006, .0002, .022, .0035, .0068, .008).box(-.006, .0002, .022, .0035, .0068, .008);                 // rear sight posts
  s.col(0xd8e0e6).box(0, .0002, -.158, .003, .0068, .005);                                                                // front sight (light)
  s.col(0x0d0e10).xf(tilt(0, 0, 0, 0, -.0185, -.1682)).tube([[0, .0068, .0068], [-.0012, .0068, .0068]], 8, false, true);  // muzzle crown
  const slide = new THREE.Group(), sm = new THREE.Mesh(s.geo(), M.metal); slide.add(sm); g.add(slide);
  // magazine: pivot at the top centre, raked with the grip; mostly hidden in the grip, base plate shows
  const mb = new GB().col(0x2c3036).box(0, -.05, 0, .0205, .1, .034).col(0x16181b).box(0, -.1, .002, .026, .008, .042).col(BRASS).box(0, .003, -.004, .007, .005, .02);
  const mag = new THREE.Group(); mag.position.fromArray(PISTOL.anchor); mag.rotation.x = PISTOL.rake; mag.add(new THREE.Mesh(mb.geo(), M.poly)); g.add(mag);
  g.userData = { w: 'pistol', muzzle: new V().fromArray(PISTOL.muzzle), len: PISTOL.len, low: -.14, mag, magH: PISTOL.magH, anchor: new V().fromArray(PISTOL.anchor), magQ: mag.quaternion.clone(), magOwn: true, slide, pump: null, bolt: null };
  return g;
}

// gun group: muzzle points -Z, sight line at y = 0, receiver at z = 0. hands = the first-person copy (the menu showcase
// uses its own copy, so animated parts never fight). Model guns get their moving parts cut out or added here.
const built = {};
export function buildGun(w, hands = true) {
  const key = w + (hands ? 'h' : '');
  return built[key] || (built[key] = w === 'pistol' ? Promise.resolve(buildPistol()) : (async () => {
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
    g.updateMatrixWorld(true);                                     // g sits at the origin: matrixWorld = gun space from here on
    const ud = { w, muzzle: new V(0, muzzleY - sightY, bb.min.z - rz), len, low: bb.min.y - sightY, mag: null, magH: 0, anchor: null, magQ: new Q(), magOwn: true, pump: null, bolt: null, slide: null };
    if (w === 'rifle') {
      const mag = new THREE.Group(); mag.position.set(0, -.157, -.148); mag.rotation.x = .2; mag.add(rifleMag()); g.add(mag);
      Object.assign(ud, { mag, magH: .125, anchor: mag.position.clone(), magQ: mag.quaternion.clone() });
    } else if (w === 'sniper') {
      const c = cutPart(g, b => b.mn[0] >= .1 && b.mx[0] <= .34 && b.mn[1] <= -.15 && b.mx[1] <= .05 && b.mx[2] - b.mn[2] < .08, (pb, o) => o.set((pb.min.x + pb.max.x) / 2, pb.max.y, (pb.min.z + pb.max.z) / 2));
      if (c) Object.assign(ud, { mag: c.pivot, magH: c.box.max.y - c.box.min.y, anchor: c.pivot.position.clone() });
      const bolt = new THREE.Group(); bolt.position.set(.012, -.072, -.018); bolt.add(boltHandle()); g.add(bolt);
      ud.bolt = bolt; ud.boltRest = bolt.position.z;
    } else if (w === 'shotgun') {
      const c = cutPart(g, b => b.mn[0] >= .15 && b.mx[0] <= .65 && b.mx[1] < .1 && b.mn[1] > -.05, (pb, o) => pb.getCenter(o));
      if (c) { ud.pump = c.pivot; ud.pumpRest = c.pivot.position.z; }
      ud.anchor = new V(0, -.082, -.11);                            // loading port (under the receiver)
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
const SHELL = { rifle: [.0045, .024, brass], shotgun: [.0085, .03, hull], sniper: [.0055, .036, brass], pistol: [.0045, .019, brass] };
// ejection port on the right of the receiver (gun space: sight line y = 0, receiver z = 0, muzzle -Z)
const PORT = { rifle: [.022, -.03, -.06], shotgun: [.026, -.035, -.09], sniper: [.022, -.03, -.03], pistol: [.01, -.006, -.04] };
const FLASH = { rifle: [.13, .2, 45], shotgun: [.19, .3, 70], sniper: [.17, .3, 65], pistol: [.085, .11, 40] };   // star size, flame length, ms
const bump = (k, c, w) => { const x = (k - c) / w; return Math.exp(-x * x); };
const cl01 = k => k <= 0 ? 0 : k >= 1 ? 1 : k;
const ease = k => k <= 0 ? 0 : k >= 1 ? 1 : k * k * (3 - 2 * k);                 // smoothstep
const easeIO = k => k <= 0 ? 0 : k >= 1 ? 1 : k < .5 ? 4 * k * k * k : 1 - Math.pow(-2 * k + 2, 3) / 2;
// key easings: 0 in-out, 1 out (fast reach, soft arrival), 2 out-back (overshoot: inserts and slaps), 3 in (snap away)
const EASE = [easeIO, k => { k = cl01(k); return 1 - (1 - k) * (1 - k) * (1 - k); }, k => { k = cl01(k) - 1; return 1 + 2.6 * k * k * k + 1.6 * k * k; }, k => { k = cl01(k); return k * k * k; }];
const ADS_MS = { rifle: 190, shotgun: 210, sniper: 250, pistol: 150 };
const RAISE_MS = { rifle: 360, shotgun: 380, sniper: 400, pistol: 230 };
const DROP_G = new V(0, -9.8, 0);
// where the gun sits (rig space: camera at the origin): hip landscape, hip portrait, aim down sights
const STANCE = {
  rifle: [[.17, -.085, -.6], [.12, -.14, -.68], [0, -.016, -.36]],
  pistol: [[.15, -.118, -.45], [.1, -.13, -.43], [0, -.027, -.41]]
};
// hands per weapon (gun space). Each pose: [palm centre, knuckle line (pinky -> index), back of the hand, finger shape].
// elbows: rig space, hip and aimed. Reload poses that depend on the magazine are worked out from it in posesFor().
const RIGS = {
  rifle: {
    R: [[.031, -.2, .012], [0, .8, -.59], [1, .15, 0], 'grip'], L: [[-.027, -.13, -.34], [0, .15, -1], [-1, -.25, 0], 'wrap'],
    pouch: [[-.17, -.36, .16], [0, .6, -.8], [-.8, -.5, .3], 'mag'], ch: [[-.034, .016, .0], [0, -.1, -1], [-.5, .85, 0], 'pinch'], chBack: .07,
    eR: [[.13, -.47, .35], [.18, -.48, .31]], eL: [[-.27, -.37, .15], [-.2, -.43, .06]]
  },
  shotgun: {
    R: [[.022, -.1, .045], [0, .6, -.8], [1, .2, 0], 'grip'], L: [[-.017, -.088, -.29], [0, 0, -1], [-.55, -.85, 0], 'wrap'],
    pouch: [[-.17, -.34, .14], [0, .6, -.8], [-.8, -.5, .3], 'pinch'], port: [[-.006, -.112, -.1], [0, 0, -1], [0, -1, 0], 'pinch'],
    eR: [[.13, -.47, .35], [.18, -.48, .31]], eL: [[-.27, -.37, .15], [-.2, -.43, .06]]
  },
  sniper: {
    R: [[.028, -.13, .045], [0, .6, -.8], [1, .1, 0], 'grip'], L: [[-.02, -.14, -.36], [0, 0, -1], [-.55, -.85, 0], 'wrap'],
    pouch: [[-.17, -.36, .16], [0, .6, -.8], [-.8, -.5, .3], 'mag'], bolt: [[.058, -.052, .01], [0, .3, -1], [.6, .8, 0], 'pinch'],
    eR: [[.13, -.47, .35], [.18, -.48, .31]], eL: [[-.27, -.37, .15], [-.2, -.43, .06]]
  },
  pistol: {
    R: [[.029, -.088, .03], [0, .95, -.31], [1, 0, 0], 'grip'], L: [[-.027, -.094, .02], [0, .9, -.45], [-1, .1, .1], 'cup'],
    pouch: [[-.13, -.3, .12], [0, .6, -.8], [-.8, -.5, .3], 'mag'], ch: [[-.004, .02, .022], [0, 0, 1], [0, 1, 0], 'claw'], chBack: .028,
    eR: [[.1, -.38, .33], [.16, -.6, .08]], eL: [[-.15, -.38, .3], [-.16, -.6, .08]]
  }
};
const noop = () => { };
const gpuName = R => { try { const gl = R.getContext(), x = gl.getExtension('WEBGL_debug_renderer_info'); return String(x ? gl.getParameter(x.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER)); } catch (e) { return ''; } };
const weakGpuName = s => /[?&]weak\b/.test(typeof location !== 'undefined' ? location.search : '') || /Mali-(T|G(31|51|52|57|68|71|72|76|77)\b)|Mali-G\d+\s*MC[1-4]\b|Adreno\D*([2-5]\d\d|6[0-3]\d)\b|PowerVR|IMG |Xclipse 5/i.test(s || '');
// light mode (small GPUs / Battery saver): Lambert instead of PBR, made once per material
const LAM = new WeakMap();
function lambertOf(m) {
  let l = LAM.get(m); if (l) return l;
  l = new THREE.MeshLambertMaterial({ map: m.map, color: m.color, vertexColors: m.vertexColors, emissive: m.emissive, emissiveMap: m.emissiveMap, emissiveIntensity: m.emissiveIntensity });
  LAM.set(m, l); return l;
}
function setGunLight(g, on) { g.traverse(o => { if (!o.isMesh || o.isInstancedMesh || o.userData.fx) return; const s = o.userData.std || (o.userData.std = o.material); o.material = on && s.isMeshStandardMaterial ? lambertOf(s) : s; }); }

// opts.shared: render into another renderer (solo) instead of owning a canvas (saves battery: one GPU context)
// opts.light: start in light mode (small GPU); setLight() can change it later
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
  const flash = new THREE.Sprite(new THREE.SpriteMaterial(add(T.star))); flash.renderOrder = 10; flash.userData.fx = true;
  // two crossed flame planes along the barrel: the flash has length and volume, not just a flat star
  const flameMat = new THREE.MeshBasicMaterial({ ...add(T.flame), side: THREE.DoubleSide });
  const fgeo = new THREE.PlaneGeometry(1, 1); fgeo.translate(0, .5, 0); fgeo.rotateX(-Math.PI / 2);   // base at the muzzle, length along -Z
  const flame = new THREE.Group(); flame.renderOrder = 10;
  for (let i = 0; i < 2; i++) { const m = new THREE.Mesh(fgeo, flameMat); m.rotation.z = i * Math.PI / 2; m.renderOrder = 10; m.userData.fx = true; flame.add(m); }
  // pooled muzzle smoke, spent casings and dropped magazines (live in the scene, not on the gun, so they fall free)
  const smoke = [], shells = [], drops = [];
  for (let i = 0; i < 10; i++) { const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.smoke, color: 0xc8c8cc, transparent: true, depthWrite: false, toneMapped: false })); s.visible = false; scene.add(s); smoke.push({ s, t: 9, life: 1, v: new V() }); }
  for (let i = 0; i < 12; i++) { const m = new THREE.Mesh(shellGeo, brass); m.visible = false; scene.add(m); shells.push({ m, t: 9, v: new V(), w: new V() }); }
  for (let i = 0; i < 3; i++) { const g = new THREE.Group(); g.visible = false; scene.add(g); drops.push({ g, t: 9, v: new V(), w: new V(), src: null }); }
  // a shotgun shell held in the off hand while loading (placed from the hand every frame)
  const handShell = new THREE.Mesh(shellGeo, hull); handShell.matrixAutoUpdate = false; handShell.visible = false;
  const shellInHand = new M4().compose(new V(.03, -.03, -.105), new Q().setFromEuler(new THREE.Euler(0, PI / 2 - .3, 0)), new V(.03, .0085, .0085));
  // gloves + sleeves
  const armStd = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: .8, metalness: .02, envMapIntensity: .7 });
  let light = !!opts.light, armMat = armStd;
  const arms = createArms(armStd);
  let si = 0, hi = 0, di = 0;
  let gun = null, w = 'rifle', kick = 0, kickV = 0, adsP = 0, adsT = 0, adsMs = 190, adsA = 0, baseFov = 50, fovSet = 0;
  let rel = null, flashT0 = -1e9, raf = 0, last = performance.now(), want = 'rifle', lastDraw = 0, raiseT = -1e9, raiseMs = 360, lowerT = 0, shotN = 0, inspT = 0, inspOut = 0;
  let pitch = 0, pitchV = 0, yaw = 0, yawV = 0, roll = 0, rollV = 0, pumpAt = 0, pumpT0 = -1e9, ejectAt = 0, trigT = -1e9, slideT0 = -1e9, slideLock = false, slideRel = -1e9;
  let boltTr = null, boltT0 = -1e9;
  // phone motion: lag sway follows rotation speed, step bob follows linear acceleration
  const sw = { x: 0, y: 0, vx: 0, vy: 0, tx: 0, ty: 0, r: 0 }; let bobE = 0, bobPh = 0;
  const hip = new V(), hipP = new V(), hipL = new V(), ADS = new V(), RELP = new V(.1, -.1, -.6), tv = new V(), tq = new Q();
  const E = { hR: new V(), hL: new V(), aR: new V(), aL: new V() }, eR = new V(), eL = new V(), rigM = new M4(), one = new V(1, 1, 1);
  // live hand poses, weapon poses (made once per weapon), magazine matrices
  const blank = () => ({ p: new V(), q: new Q(), f: new Float32Array(25) });
  const LR = blank(), LL = blank(), TR = blank(), TL = blank(), PZC = {};
  let PZ = null;
  const magRest = new M4(), magM = new M4();
  function posesFor(g) {
    const ud = g.userData, key = ud.w; if (PZC[key]) return PZC[key];
    const S = RIGS[key], mk = (a, left = true) => mkPose(a[0], a[1], a[2], a[3], left);
    const Z = { R: mk(S.R, false), L: mk(S.L), POUCH: mk(S.pouch), rb: { L: [], R: [] } };
    // magazine poses: hold its body (WELL), pulled clear below the well (LOW), flat palm under it for the slap
    if (ud.mag) {
      const down = new V(0, -1, 0).applyQuaternion(ud.magQ), up = down.clone().negate(), c = ud.anchor.clone().addScaledVector(down, ud.magH * (key === 'pistol' ? 1.12 : .5));
      if (key === 'pistol') { Z.WELL = mkPose(c.toArray(), [0, 0, -1], [-.15, -1, .1], 'cup', true); Z.WELL.p.x -= .006; }
      else { c.x -= .021; Z.WELL = mkPose(c.toArray(), up.toArray(), [-1, -.15, 0], 'mag', true); }
      Z.LOW = poseCopy(blank(), Z.WELL); Z.LOW.p.addScaledVector(down, ud.magH + .04); Z.LOW.p.x -= .01;
      Z.DROP = poseCopy(blank(), Z.LOW); Z.DROP.p.add(new V(-.06, -.09, .05)); Z.DROP.f.set(SHAPE.relax);
      const sc = ud.anchor.clone().addScaledVector(down, ud.magH + .03); sc.x -= .004;
      Z.SLAP0 = mkPose(sc.clone().addScaledVector(down, .045).toArray(), [0, 0, -1], [0, -1, 0], 'flat', true);
      Z.SLAP = mkPose(sc.toArray(), [0, 0, -1], [0, -1, 0], 'flat', true);
      Z.magInHand = new M4().compose(Z.WELL.p, Z.WELL.q, one).invert().multiply(new M4().compose(ud.anchor, ud.magQ, one));
    }
    if (S.ch) { Z.CH = mk(S.ch); Z.CHP = poseCopy(blank(), Z.CH); Z.CHP.p.z += S.chBack; }
    if (S.port) { Z.PORT = mk(S.port); Z.PORTL = poseCopy(blank(), Z.PORT); Z.PORTL.p.add(new V(-.025, -.06, .035)); }
    if (S.bolt) {
      Z.BOLT = mk(S.bolt, false);                                                          // knob in the fingers
      Z.BOLTU = poseCopy(blank(), Z.BOLT); Z.BOLTU.p.add(new V(-.012, .036, 0)); Z.BOLTU.q.multiply(new Q().setFromEuler(new THREE.Euler(0, 0, .9)));
      Z.BOLTB = poseCopy(blank(), Z.BOLTU); Z.BOLTB.p.z += .07;
      // after every shot: hand to the bolt, lift, pull (case flies), push, lock, back to the grip (ms from boltT0)
      Z.cycle = keys(950, [[0, Z.R, 0, [0, 0]], [150, Z.BOLT, 1, [0, 0]], [210, Z.BOLTU, 1, [1, 0]], [300, Z.BOLTB, 3, [1, 1]], [470, Z.BOLTB, 0, [1, 1]], [570, Z.BOLTU, 2, [1, 0]], [660, Z.BOLT, 1, [0, 0]], [950, Z.R, 0, [0, 0]]]);
    }
    Z.eR = S.eR; Z.eL = S.eL;
    return PZC[key] = Z;
  }
  // key frames: list of [time, pose, easing, extra [a, b]] -> normalised to 0..1 of dur
  function keys(dur, list) { return list.map(([t, p, e, x]) => ({ k: t / dur, p, e: e || 0, x: x || null })); }
  const X2 = [0, 0];
  // evaluate a key-framed track at k into out; extra values (bolt lift / pull, slide) into X2
  function evalTrack(kf, k, out) {
    if (k <= kf[0].k) { poseCopy(out, kf[0].p); if (kf[0].x) { X2[0] = kf[0].x[0]; X2[1] = kf[0].x[1]; } return; }
    for (let i = 1; i < kf.length; i++) if (k <= kf[i].k) {
      const a = kf[i - 1], b = kf[i], u = (k - a.k) / Math.max(1e-4, b.k - a.k), f = EASE[b.e];
      // overlapping motion: the wrist turns a touch after the hand starts and the fingers close late
      poseMix(out, a.p, b.p, f(u), f(cl01(u * 1.15 - .08)), ease((u - .25) / .75));
      if (a.x && b.x) { const e = f(u); X2[0] = a.x[0] + (b.x[0] - a.x[0]) * e; X2[1] = a.x[1] + (b.x[1] - a.x[1]) * e; }
      return;
    }
    const z = kf[kf.length - 1]; poseCopy(out, z.p); if (z.x) { X2[0] = z.x[0]; X2[1] = z.x[1]; }
  }
  function attach(g, name) {
    if (gun) {
      rig.remove(gun); for (const m of arms.meshes) gun.remove(m);
      const u = gun.userData; if (u.mag) { u.mag.matrix.copy(magRest); u.mag.visible = true; }
    }
    gun = g; w = name; rig.add(gun);
    const u = gun.userData;
    for (const m of arms.meshes) { m.material = armMat; gun.add(m); }
    setGunLight(gun, light);
    gun.add(flash); flash.position.copy(u.muzzle); flash.visible = false;
    gun.add(flame); flame.position.copy(u.muzzle); flame.visible = false;
    gun.add(handShell); handShell.visible = false;
    PZ = posesFor(gun);
    const st = STANCE[name] || STANCE.rifle; hipL.fromArray(st[0]); hipP.fromArray(st[1]); ADS.fromArray(st[2]);
    E.hR.fromArray(PZ.eR[0]); E.aR.fromArray(PZ.eR[1]); E.hL.fromArray(PZ.eL[0]); E.aL.fromArray(PZ.eL[1]);
    if (u.mag) { u.mag.matrixAutoUpdate = false; magRest.compose(u.anchor, u.magQ, one); u.mag.matrix.copy(magRest); u.mag.visible = true; }
    rel = null; boltTr = null; pumpAt = ejectAt = 0; pumpT0 = -1e9; inspT = 0; slideT0 = -1e9; slideRel = -1e9;
  }
  const sleep = ms => new Promise(r => setTimeout(r, ms));
  async function setWeapon(name, instant) {
    want = name; const p = buildGun(name);
    if (gun && !instant && name !== w) { lowerT = performance.now(); await Promise.all([p, sleep(170)]); }
    const g = await p; if (want !== name) return;
    attach(g, name); lowerT = 0; raiseT = performance.now(); raiseMs = RAISE_MS[name] || 360;     // new weapon comes up from below
  }
  function setLight(on) {
    light = !!on; armMat = light ? lambertOf(armStd) : armStd;
    for (const m of arms.meshes) m.material = armMat;
    if (gun) setGunLight(gun, light);
    // a point light costs every lit pixel even when off; the rim light is a luxury on a small GPU
    if (light) { scene.remove(flashL); scene.remove(rimL); } else { scene.add(flashL); scene.add(rimL); }
  }
  function resize() {
    const W = (canvas && canvas.clientWidth) || innerWidth, H = (canvas && canvas.clientHeight) || innerHeight;
    if (R) R.setSize(W, H, false); cam.aspect = W / H; baseFov = cam.aspect < 1 ? 68 : 50; fovSet = 0; cam.fov = baseFov; cam.updateProjectionMatrix();
  }
  addEventListener('resize', resize);
  function muzzleWorld(out) { out.copy(gun.userData.muzzle); return gun.localToWorld(out); }
  function puff(big) {
    if (q.fx < .8 || light) return;
    const p = smoke[si++ % smoke.length]; muzzleWorld(p.s.position); p.t = 0; p.life = big ? 1.1 : .75; p.big = big;
    p.v.set((Math.random() - .5) * .04, .05 + Math.random() * .05, -.05 - Math.random() * .05); p.s.visible = true; p.s.material.rotation = Math.random() * 6;
  }
  function eject() {
    if (!gun || q.fx < .5) return;
    const [r, l, mat] = SHELL[w], s = shells[hi++ % shells.length], pt = PORT[w];
    s.m.material = light ? lambertOf(mat) : mat; s.m.scale.set(l, r, r); s.t = 0; s.m.visible = true; sfx.casing();
    s.m.position.set(pt[0], pt[1], pt[2]); gun.localToWorld(s.m.position);
    rig.getWorldQuaternion(tq); s.m.quaternion.copy(tq);
    s.v.set(1.1 + Math.random() * .5, 1 + Math.random() * .5, .15 + Math.random() * .2).applyQuaternion(tq);
    s.w.set((Math.random() - .5) * 30, (Math.random() - .5) * 30, 10 + Math.random() * 20);
  }
  // magazine let go: a copy of it falls from where it is (in the gun or in the hand) with gravity and spin
  function dropMag(toss) {
    const m = gun && gun.userData.mag; if (!m) return;
    const d = drops[di++ % drops.length];
    if (d.src !== m) { d.g.clear(); m.children.forEach(c => d.g.add(c.clone())); d.src = m; }
    m.updateWorldMatrix(true, false); m.matrixWorld.decompose(d.g.position, d.g.quaternion, d.g.scale);
    rig.getWorldQuaternion(tq); d.v.set(toss ? -.5 : -.12 + Math.random() * .08, toss ? -.25 : -.55, toss ? .35 : .2).applyQuaternion(tq);
    d.w.set((Math.random() - .5) * 6, (Math.random() - .5) * 4, (toss ? -6 : 3) + Math.random() * 3); d.t = 0; d.g.visible = true;
    m.visible = false;
  }
  function spring(x, v, k, d, dt) { return v + (-x * k - v * d) * dt; }
  // reload choreography (gun space key frames, built once per reload from hud.RPLAN fractions)
  function plan(o, dur) {
    const p = o.plan, Z = PZ, L = [], Rk = [], m = { out: 2, drop: 2, pouch: 2, in: 2, slap: 2, rest: .85, pump: 2, bolt: 2, charge: 2, open: null, close: null, toss: false, free: false };
    const K = (arr, k, pose, e, x) => arr.push({ k: Math.max(0, Math.min(1, k)), p: pose, e: e || 0, x: x || null });
    if (w === 'shotgun') {
      const n = Math.max(1, o.need), intro = p.intro / dur, sh = p.shell / dur, tail = (p.intro + n * p.shell) / dur;
      K(L, 0, Z.L); K(L, intro, Z.POUCH, 1);
      for (let i = 0; i < n; i++) { const s0 = intro + i * sh; K(L, s0 + sh * .45, Z.PORTL, 1); K(L, s0 + sh * p.at, Z.PORT, 2); K(L, s0 + sh * .78, Z.PORT); K(L, s0 + sh, Z.POUCH, 3); }
      K(L, tail + (1 - tail) * .55, Z.L, 1); K(L, 1, Z.L);
      Object.assign(m, { rest: tail, pump: o.empty ? tail + p.outro / dur * p.pump : 2, intro, sh, n });
    } else {
      const s = o.empty ? p.empty : p.tac, pistol = w === 'pistol';
      m.free = pistol || !!o.empty && w !== 'sniper';     // empty rifle / any pistol: the magazine drops free when released
      K(L, 0, Z.L);
      if (m.free) { K(L, s.out + .04, Z.DROP, 1); }
      else { K(L, s.grab, Z.WELL, 1); K(L, s.out + .03, Z.LOW, 0); m.toss = true; m.drop = s.out + (s.pouch - s.out) * .4; K(L, m.drop, Z.DROP, 3); }
      K(L, s.pouch, Z.POUCH, 0); K(L, s.back, Z.LOW, 1); K(L, s.in, Z.WELL, 2);
      m.slap = s.in + (s.rest - s.in) * (s.charge != null ? .15 : .25);
      K(L, s.in + (m.slap - s.in) * .45, Z.SLAP0, 1); K(L, m.slap, Z.SLAP, 2);
      if (s.charge != null && Z.CH) { K(L, s.charge, Z.CH, 1); K(L, s.bolt, Z.CHP, 3, [1, 0]); K(L, s.bolt + .05, Z.CHP, 0, [0, 0]); }
      K(L, s.rest, Z.L, 0); K(L, 1, Z.L);
      Object.assign(m, { out: s.out, pouch: s.pouch, in: s.in, rest: s.rest, bolt: s.bolt != null ? s.bolt : 2, charge: s.charge != null ? s.charge : 2, open: s.open, close: s.close });
      if (w === 'sniper' && Z.BOLT) {    // the right hand works the bolt: open before the magazine comes out, close after
        const o1 = s.open, c1 = s.close;
        K(Rk, 0, Z.R, 0, [0, 0]); K(Rk, o1 * .45, Z.BOLT, 1, [0, 0]); K(Rk, o1 * .75, Z.BOLTU, 1, [1, 0]); K(Rk, o1, Z.BOLTB, 3, [1, 1]);
        K(Rk, o1 + .1, Z.R, 0, [1, 1]); K(Rk, c1 - .11, Z.R, 0, [1, 1]); K(Rk, c1 - .05, Z.BOLTB, 1, [1, 1]); K(Rk, c1 - .015, Z.BOLTU, 2, [1, 0]);
        K(Rk, c1 + .01, Z.BOLT, 1, [0, 0]); K(Rk, c1 + .1, Z.R, 0, [0, 0]); K(Rk, 1, Z.R, 0, [0, 0]);
      }
    }
    return { L, R: Rk.length ? Rk : null, m };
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
    // hands start from their grip poses
    poseCopy(LR, PZ.R); poseCopy(LL, PZ.L);
    let boltLift = 0, boltBack = 0, magState = 0;     // magState: 0 in the gun, 1 in the hand, 2 gone (dropped), 3 new one in the hand
    // trigger finger: squeezes on each shot, eases off after
    const tg = (now - trigT) / 1000, pull = tg < .02 ? tg / .02 : tg < .05 ? 1 : Math.max(0, 1 - (tg - .05) / .09);
    if (pull > 0) for (let i = 0; i < 5; i++) LR.f[i] += PULL[i] * pull;
    // reload: tilt in, magazine out, hand to the pouch and back with a fresh one, insert + slap, charging handle / bolt, tilt out
    if (rel) {
      const k = Math.min(1, (now - rel.t0) / rel.dur), m = rel.p.m;
      let wgt = 1; if (rel.cancel) { wgt = 1 - (now - rel.cancel) / 160; if (wgt <= 0) { finishReload(); wgt = 0; } }
      if (rel) {
        const shot = w === 'shotgun', tin = shot ? m.intro : .12, rest = m.rest;
        const ts = ease(Math.min(k / tin, 1, (1 - k) / Math.max(.05, 1 - rest))) * wgt;
        p.lerp(RELP, ts * (w === 'pistol' ? .25 : .55));
        rx += (shot ? -.1 : -.26) * ts; rz += (shot ? .75 : w === 'pistol' ? .35 : .52) * ts; ry += (shot ? -.25 : 0) * ts;
        if (!shot) {
          const sl = bump(k, m.slap + .005, .022) * wgt; p.y += .014 * sl; rx += .07 * sl;               // slap the mag home
          if (m.bolt < 2) { const b = bump(k, m.bolt + .01, .03) * wgt; p.z += .025 * b; rz -= .1 * b; }  // charging handle / slide released
          if (m.open) { const b = bump(k, m.open, .03) * wgt + bump(k, m.close, .03) * wgt; p.z += .015 * b; rz += .06 * b; }
          if (u.mag && !rel.cancel) {
            if (k >= m.out && !rel.dropped && m.free) { rel.dropped = true; dropMag(false); }
            if (k >= m.drop && !rel.dropped && m.toss) { rel.dropped = true; dropMag(true); }
            magState = k < m.out ? 0 : !m.free && k < m.drop ? 1 : k < m.pouch ? 2 : k < m.in ? 3 : 0;
          }
          if (w === 'pistol' && slideLock && k >= m.bolt) { slideLock = false; slideRel = now; }
        } else if (k >= m.pump && !rel.pumped) { rel.pumped = true; pumpT0 = now; }
        evalTrack(rel.p.L, k, TL); poseMix(LL, LL, TL, wgt, wgt, wgt);
        if (rel.p.R) { evalTrack(rel.p.R, k, TR); poseMix(LR, LR, TR, wgt, wgt, wgt); boltLift = X2[0] * wgt; boltBack = X2[1] * wgt; }
        if (shot) {     // shell rides in the fingers from the pouch, then the thumb pushes it into the loading port
          const j = (k - m.intro) / m.sh, i = Math.floor(j), f = j - i;
          handShell.visible = !rel.cancel && i >= 0 && i < m.n && f > .12 && f < .7;
        }
        if (k >= 1) finishReload();
      }
    }
    // weapon swap: old gun dips out of view, new one comes up (hands go with it)
    if (lowerT) { const k = ease((now - lowerT) / 170); p.y -= k * .24; rx -= k * .7; rz += k * .3; }
    if (now - raiseT < raiseMs) { const k = (now - raiseT) / raiseMs, e = 1 - Math.pow(1 - k, 3); p.y -= (1 - e) * .24; rx -= (1 - e) * .7; rz += (1 - e) * .3; }
    // inspect: turn the gun to show its side, tip it up, then settle back
    if (inspT) {
      let k = (now - inspT) / 2600, wgt = 1;
      if (inspOut) { wgt = 1 - (now - inspOut) / 200; if (wgt <= 0) { inspT = inspOut = 0; wgt = 0; } }
      if (k >= 1) { inspT = 0; k = 1; }
      const a = ease(Math.min(1, k / .18)) * ease(Math.min(1, (1 - k) / .18)) * wgt, mid = ease((k - .45) / .2) * a;
      p.x -= .09 * a; p.y += .035 * a; p.z += .1 * a;
      ry += 1.15 * a - .5 * mid; rz += .55 * a - 1.15 * mid; rx += .12 * a + .25 * mid;
      const tap = bump(k, .62, .05) * a; LL.f[2] -= .5 * tap; LL.f[3] -= .4 * tap;              // the support fingers drum once
    }
    // shotgun pump (after a shot, or closing an empty reload): forend and left hand back, then slam home
    if (pumpAt && now >= pumpAt) { pumpAt = 0; pumpT0 = now; }
    const pu = (now - pumpT0) / 175;
    let pumpOff = 0;
    if (pu < 1) { pumpOff = pu < .35 ? EASE[1](pu / .35) : pu < .6 ? 1 : 1 - EASE[3]((pu - .6) / .37); pumpOff *= .075; p.z += pumpOff * .12; rx += pumpOff * .3; }
    if (u.pump) u.pump.position.z = u.pumpRest + pumpOff;
    if (w === 'shotgun' && !rel) LL.p.z += pumpOff;
    // sniper bolt cycle after a shot (right hand)
    if (boltTr && !rel) {
      const k = (now - boltT0) / 950;
      if (k >= 1) boltTr = null;
      else if (k >= 0) { evalTrack(boltTr, k, TR); poseCopy(LR, TR); boltLift = X2[0]; boltBack = X2[1]; rz -= .06 * boltLift; p.z += .012 * boltBack; }
    }
    if (u.bolt) { u.bolt.rotation.z = boltLift * 1.15; u.bolt.position.z = u.boltRest + boltBack * .068; }
    // pistol slide: blows back on every shot, stays locked open on empty, snaps forward when released
    if (u.slide) {
      const sk = (now - slideT0) / 1000, sr = (now - slideRel) / 1000;
      let s = slideLock ? (sk < .012 ? sk / .012 : 1) : sk < .012 ? sk / .012 : sk < .06 ? 1 - EASE[1]((sk - .012) / .048) : 0;
      if (!slideLock && sr < .05) s = Math.max(s, 1 - sr / .05);
      u.slide.position.z = s * .027;
    }
    if (ejectAt && now >= ejectAt) { ejectAt = 0; eject(); }
    rig.position.copy(p); rig.rotation.set(rx, ry, rz);
    // elbows (rig space -> gun space; the gun sits on the rig's origin)
    eR.copy(E.hR).lerp(E.aR, adsA); eL.copy(E.hL).lerp(E.aL, adsA);
    rig.updateMatrix(); rigM.copy(rig.matrix).invert(); eR.applyMatrix4(rigM); eL.applyMatrix4(rigM);
    arms.set(LR, LL, eR, eL);
    // magazine: in the gun, in the left hand, or gone
    if (u.mag) {
      if (magState === 1 || magState === 3) { magM.multiplyMatrices(arms.hand(1).matrixWorld, PZ.magInHand); u.mag.matrix.copy(magM); u.mag.visible = true; }
      else { u.mag.matrix.copy(magRest); u.mag.visible = magState !== 2; }
      u.mag.matrixWorldNeedsUpdate = true;
    }
    if (handShell.visible) {
      handShell.matrix.multiplyMatrices(arms.hand(1).matrixWorld, shellInHand);
      const j = rel ? ((now - rel.t0) / rel.dur - rel.p.m.intro) / rel.p.m.sh : 0, f = j - Math.floor(j);
      if (f > .5) { tv.set(0, 1, 0).multiplyScalar((f - .5) * .1); handShell.matrix.elements[13] += tv.y; handShell.matrix.elements[12] += .01 * (f - .5); }
    }
    // muzzle flash: bright on the first frame, then shrinks and fades within ~50 ms
    const FL = FLASH[w], fs = FL[0], fl = FL[1], fa = (now - flashT0) / FL[2];
    flash.visible = flame.visible = fa < 1;
    if (fa < 1) {
      const f = 1 - fa * .6;
      flash.scale.setScalar(fs * f * (.85 + Math.random() * .3) * (adsA > .5 ? .75 : 1)); flash.material.rotation = Math.random() * 6; flash.material.opacity = 1 - fa * fa;
      flame.scale.set(fl * .45 * f, fl * .45 * f, fl * f * (.8 + Math.random() * .4)); flame.rotation.z = Math.random() * 3; flameMat.opacity = .9 * (1 - fa * fa);
      if (!light) { flash.getWorldPosition(flashL.position); flashL.intensity = 5 * (1 - fa); }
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
    if (u.mag) { u.mag.matrix.copy(magRest); u.mag.visible = true; }
  }
  function frame() {
    raf = requestAnimationFrame(frame);
    const now = performance.now();
    if (q.fps < 60 && now - lastDraw < 1000 / q.fps - 2) return; lastDraw = now;
    if (update()) R.render(scene, cam);
  }
  const stopInspect = () => { if (inspT && !inspOut) inspOut = performance.now(); };
  if (light) setLight(true);
  return {
    setWeapon, resize, scene, cam, update, setLight,
    start() {
      q = quality(settings.gfx); resize();
      if (!opts.light) {
        if (R) setLight(weakGpuName(gpuName(R)) || settings.gfx === 'saver');
        else {    // shared (solo draws this scene): look at that renderer's GPU on its first draw, once
          setLight(settings.gfx === 'saver');
          scene.onBeforeRender = r => { scene.onBeforeRender = noop; if (weakGpuName(gpuName(r)) && !light) setLight(true); };
        }
      }
      setWeapon(w, true); if (R) { cancelAnimationFrame(raf); last = performance.now(); frame(); }
    },
    stop() { cancelAnimationFrame(raf); raf = 0; if (R) R.clear(); },
    // fire(kick, empty): empty = that was the last round (pistol slide locks back)
    fire(k = 1, empty = false) {
      const now = performance.now(), r = () => Math.random() - .5;
      stopInspect(); trigT = now;
      kick = Math.min(kick, .02); kickV += (.9 + Math.random() * .25) * k;
      pitchV += (1.5 + Math.random() * .5) * k; yawV += r() * 1.2 * k; rollV += r() * 2.2 * k;
      flashT0 = now; shotN++;
      if (w === 'rifle') { eject(); if (shotN % 2 === 0) puff(false); }
      else if (w === 'pistol') { slideT0 = now; if (empty) slideLock = true; eject(); if (shotN % 2 === 0) puff(false); }
      else { puff(true); if (w === 'shotgun') { pumpAt = now + 270; ejectAt = now + 330; } else if (PZ && PZ.cycle) { boltTr = PZ.cycle; boltT0 = now + 400; ejectAt = now + 700; } }
    },
    // reload(ms, { w, empty, need, plan }) — plan is hud.RPLAN[w]; old callers may pass only ms
    reload(ms, o) {
      stopInspect(); inspT = 0; boltTr = null;
      if (!gun || !PZ) return;
      if (!o || !o.plan) { const kf = [{ k: 0, p: PZ.L, e: 0, x: null }, { k: 1, p: PZ.L, e: 0, x: null }]; rel = { t0: performance.now(), dur: ms, p: { L: kf, R: null, m: { out: 2, drop: 2, pouch: 2, in: 2, slap: 2, rest: .85, pump: 2, bolt: 2, intro: .15, sh: 1, n: 0 } } }; return; }
      if (w === 'pistol' && o.empty) slideLock = true;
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
    muzzleNDC() { if (!gun) return { x: .35, y: -.45 }; const v = muzzleWorld(tv); v.project(cam); return { x: v.x, y: v.y }; },
    // test hook: how the hands and parts are set right now
    _debug: () => ({ gun, arms, rel, LR, LL, magState: gun && gun.userData.mag ? gun.userData.mag.visible : null })
  };
}

/* ---------- menu showcase: drag to turn the gun all the way round, pinch / double-tap to zoom ---------- */
let SHEET = null;
const SHOW_LEN = { rifle: 1.55, shotgun: 1.55, sniper: 1.62, pistol: 1.05 };
export function createShowcase(canvas) {
  const q = quality(settings.gfx);
  const R = new THREE.WebGLRenderer({ canvas, alpha: true, antialias: settings.gfx !== 'saver' });
  R.setPixelRatio(Math.min(q.dpr, 1.5)); R.outputColorSpace = THREE.SRGBColorSpace; R.toneMapping = THREE.ACESFilmicToneMapping; R.toneMappingExposure = 1.15;
  const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(28, 2, .1, 20); scene.environment = envFor(R);
  cam.position.set(0, .12, 2.4); cam.lookAt(0, 0, 0);
  const k = new THREE.DirectionalLight(0xffffff, 2.2); k.position.set(2, 3, 2); scene.add(k);
  const rim = new THREE.DirectionalLight(0x2ef2ff, 4); rim.position.set(-3, 1, -2); scene.add(rim);
  const holder = new THREE.Group(); holder.rotation.order = 'XYZ'; scene.add(holder);
  let cur = null, raf = 0, want = null, lastT = 0, popT = -1e9, running = false, touchT = performance.now(), lastDrawT = 0;
  // view state: yaw turns freely (radians, unbounded), pitch is a light tilt, zoom 1..1.8
  const V0 = { yaw: Math.PI / 2, pitch: .1, vy: 0, zoom: 1, zoomT: 1 };
  const ptr = new Map(); let pinch0 = 0, zoom0 = 1, tapT = 0, tapX = 0, tapY = 0, moved = 0;
  async function setWeapon(w) {
    want = w; const g = (await buildGun(w, false)).clone(); if (want !== w) return;
    if (cur) holder.remove(cur); cur = g; const bb = new THREE.Box3().setFromObject(cur), s = (SHOW_LEN[w] || 1.55) / (bb.max.z - bb.min.z);
    cur.scale.setScalar(s); cur.position.copy(bb.getCenter(new V()).multiplyScalar(-s)); holder.add(cur);
    popT = performance.now(); wake();
  }
  const wake = () => { touchT = performance.now(); if (!running) start(); };
  canvas.style.touchAction = 'none';
  canvas.addEventListener('pointerdown', e => {
    try { canvas.setPointerCapture(e.pointerId); } catch (x) { }
    ptr.set(e.pointerId, { x: e.clientX, y: e.clientY, t: e.timeStamp });
    if (ptr.size === 2) { const [a, b] = [...ptr.values()]; pinch0 = Math.hypot(a.x - b.x, a.y - b.y) || 1; zoom0 = V0.zoomT; }
    if (ptr.size === 1) {
      V0.vy = 0; moved = 0;
      if (e.timeStamp - tapT < 300 && Math.hypot(e.clientX - tapX, e.clientY - tapY) < 30) { V0.zoomT = V0.zoomT > 1.2 ? 1 : 1.5; tapT = 0; }   // double tap: zoom in / out
      else { tapT = e.timeStamp; tapX = e.clientX; tapY = e.clientY; }
    }
    wake();
  });
  canvas.addEventListener('pointermove', e => {
    const p = ptr.get(e.pointerId); if (!p) return;
    if (ptr.size >= 2) {
      p.x = e.clientX; p.y = e.clientY; const [a, b] = [...ptr.values()];
      V0.zoomT = Math.max(1, Math.min(1.8, zoom0 * Math.hypot(a.x - b.x, a.y - b.y) / pinch0));
    } else {
      const dx = e.clientX - p.x, dy = e.clientY - p.y, dts = Math.max(.004, (e.timeStamp - p.t) / 1000);
      V0.yaw += dx * .011; V0.pitch = Math.max(-.45, Math.min(.6, V0.pitch + dy * .006));
      V0.vy = V0.vy * .4 + (dx * .011 / dts) * .6;                // release speed for the coast
      p.x = e.clientX; p.y = e.clientY; p.t = e.timeStamp; moved += Math.abs(dx) + Math.abs(dy);
    }
    touchT = performance.now();
  });
  const up = e => { if (!ptr.delete(e.pointerId)) return; if (performance.now() - touchT > 80) V0.vy = 0; if (moved > 12) tapT = 0; touchT = performance.now(); };
  canvas.addEventListener('pointerup', up); canvas.addEventListener('pointercancel', up); canvas.addEventListener('lostpointercapture', up);
  function frame(t) {
    const idle = t - touchT, dragging = ptr.size > 0, coasting = Math.abs(V0.vy) > .02, zooming = Math.abs(V0.zoom - V0.zoomT) > .002, popping = t - popT < 400;
    if (idle > 20000 && !dragging) { running = false; raf = 0; return; }        // idle 20 s: park on the last frame (battery); a touch restarts it
    raf = requestAnimationFrame(frame);
    if ((SHEET || (SHEET = document.getElementById('sheet'))) && SHEET.classList.contains('on')) { lastT = t; return; }   // nothing while a sheet covers it
    const live = dragging || coasting || zooming || popping;
    if (!live && t - lastDrawT < 32) return;                               // auto-spin at ~30 fps; full rate while you touch it
    const dt = Math.min(.05, (t - (lastT || t)) / 1000); lastT = t; lastDrawT = t;
    const W = canvas.clientWidth, H = canvas.clientHeight; if (!W || !H) return;
    if (canvas.width !== Math.round(W * R.getPixelRatio())) { R.setSize(W, H, false); cam.aspect = W / H; cam.updateProjectionMatrix(); }
    if (!dragging) {
      V0.yaw += V0.vy * dt; V0.vy *= Math.pow(.06, dt);                       // coast after a flick, then slow down
      const auto = ease((idle - 2500) / 1500);                               // idle: slow turntable spin fades in
      V0.yaw += .45 * dt * auto; V0.pitch += (.1 - V0.pitch) * Math.min(1, dt * 1.5 * auto);
    }
    V0.zoom += (V0.zoomT - V0.zoom) * Math.min(1, dt * 12);
    const f = 28 / V0.zoom; if (Math.abs(cam.fov - f) > .01) { cam.fov = f; cam.updateProjectionMatrix(); }
    const pop = popping ? EASE[2]((t - popT) / 400) : 1;
    holder.rotation.set(V0.pitch, V0.yaw, 0); holder.scale.setScalar(.85 + .15 * pop);
    holder.position.y = Math.sin(t / 900) * .015;
    R.render(scene, cam);
  }
  function start() { cancelAnimationFrame(raf); touchT = performance.now(); running = true; lastT = 0; raf = requestAnimationFrame(frame); }
  return { setWeapon, start, stop() { cancelAnimationFrame(raf); running = false; }, nudge(d) { V0.vy += d * 4; wake(); } };
}
