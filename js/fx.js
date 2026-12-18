// Pooled visual effects for solo AR: fireballs, smoke, sparks, debris, tracers, warp beams, laser sights, floor decals.
// Everything is created once and reused: no allocations per shot or per explosion, few draw calls.
import * as THREE from 'three';

const V = THREE.Vector3;
const rnd = () => Math.random() - .5;

/* ---------- textures made in code ---------- */
function tex(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t; }
function blobs(x, n, rMin, rMax, spread, stops) {
  for (let i = 0; i < n; i++) {
    const r = rMin + Math.random() * (rMax - rMin), a = Math.random() * 6.283, d = Math.random() * spread, px = 64 + Math.cos(a) * d, py = 64 + Math.sin(a) * d;
    const g = x.createRadialGradient(px, py, 0, px, py, r); stops.forEach(([o, c]) => g.addColorStop(o, c)); x.fillStyle = g; x.fillRect(0, 0, 128, 128);
  }
}
export const TX = {};
export function makeTextures() {
  if (TX.glow) return TX;
  TX.glow = tex(64, 64, x => { const g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(255,255,255,1)'); g.addColorStop(.18, 'rgba(255,255,255,.75)'); g.addColorStop(.5, 'rgba(255,255,255,.18)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64); });
  // fire: white so it can be tinted (white-hot -> orange -> deep red), billowy edges
  TX.fire = tex(128, 128, x => blobs(x, 34, 10, 30, 34, [[0, 'rgba(255,255,255,.6)'], [.5, 'rgba(255,255,255,.28)'], [1, 'rgba(255,255,255,0)']]));
  // smoke: soft, lumpy, white (tinted per puff: soot black, dust brown, grey)
  TX.smoke = tex(128, 128, x => { blobs(x, 40, 10, 30, 38, [[0, 'rgba(255,255,255,.32)'], [1, 'rgba(255,255,255,0)']]); blobs(x, 14, 4, 12, 40, [[0, 'rgba(255,255,255,.18)'], [1, 'rgba(255,255,255,0)']]); });
  TX.hex = tex(256, 256, (x, w, h) => {
    x.strokeStyle = 'rgba(120,200,255,1)'; x.lineWidth = 2.5; const s = 18, hx = s * Math.sqrt(3);
    for (let r = -1; r < h / (s * 1.5) + 1; r++) for (let q = -1; q < w / hx + 1; q++) {
      const cx = q * hx + (r % 2 ? hx / 2 : 0), cy = r * s * 1.5; x.beginPath();
      for (let k = 0; k < 6; k++) { const a = Math.PI / 6 + k * Math.PI / 3; const px = cx + s * Math.cos(a), py = cy + s * Math.sin(a); k ? x.lineTo(px, py) : x.moveTo(px, py); }
      x.closePath(); x.stroke();
    }
  });
  TX.hex.wrapS = TX.hex.wrapT = THREE.RepeatWrapping; TX.hex.repeat.set(3, 2);
  TX.ring = tex(128, 128, x => { const g = x.createRadialGradient(64, 64, 34, 64, 64, 64); g.addColorStop(0, 'rgba(255,255,255,0)'); g.addColorStop(.75, 'rgba(255,255,255,.9)'); g.addColorStop(.86, 'rgba(255,255,255,.5)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, 128, 128); });
  // contact shadow: dark core (ambient occlusion) + wide soft falloff
  TX.shadow = tex(64, 64, x => { const g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(0,0,0,.78)'); g.addColorStop(.35, 'rgba(0,0,0,.55)'); g.addColorStop(.7, 'rgba(0,0,0,.18)'); g.addColorStop(1, 'rgba(0,0,0,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64); });
  // scorch mark left on the floor by a ground explosion (fades away)
  TX.scorch = tex(128, 128, x => {
    blobs(x, 18, 16, 40, 18, [[0, 'rgba(10,8,6,.5)'], [1, 'rgba(10,8,6,0)']]);
    x.strokeStyle = 'rgba(10,8,6,.45)'; x.lineWidth = 2; for (let i = 0; i < 16; i++) { const a = Math.random() * 6.283, l = 30 + Math.random() * 28; x.beginPath(); x.moveTo(64 + Math.cos(a) * 14, 64 + Math.sin(a) * 14); x.lineTo(64 + Math.cos(a) * l, 64 + Math.sin(a) * l); x.stroke(); }
  });
  // vertical gradient for warp-in beams (bright at the floor, fading upward)
  TX.beam = tex(4, 64, (x, w, h) => { const g = x.createLinearGradient(0, h, 0, 0); g.addColorStop(0, 'rgba(255,255,255,1)'); g.addColorStop(.35, 'rgba(255,255,255,.45)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, w, h); });
  return TX;
}

/* ---------- billboards with colour ramp, drag, spin and start delay: one instanced draw call per pool ----------
   (was one THREE.Sprite per particle: up to ~160 draw calls and 160 matrix updates per frame in a big fight) */
const BB_VS = `attribute vec3 iPos; attribute vec4 iCol; attribute vec2 iSR;
varying vec2 vUv; varying vec4 vCol;
void main() {
  vUv = uv; vCol = iCol;
  vec4 mv = modelViewMatrix * vec4(iPos, 1.0);
  float c = cos(iSR.y), s = sin(iSR.y); vec2 p = position.xy * iSR.x;
  mv.xy += vec2(c * p.x - s * p.y, s * p.x + c * p.y);
  gl_Position = projectionMatrix * mv;
}`;
const BB_FS = `uniform sampler2D map; varying vec2 vUv; varying vec4 vCol;
void main() {
  vec4 t = texture2D(map, vUv);
  gl_FragColor = vec4(vCol.rgb * t.rgb, vCol.a * t.a);
  #include <colorspace_fragment>
}`;
class SpritePool {
  constructor(scene, map, blending, n, order = 0) {
    this.list = []; this.i = 0; this.live = 0; this.n = n;
    const quad = new THREE.PlaneGeometry(1, 1), g = new THREE.InstancedBufferGeometry();
    g.index = quad.index; g.setAttribute('position', quad.attributes.position); g.setAttribute('uv', quad.attributes.uv);
    this.aP = new Float32Array(n * 3); this.aC = new Float32Array(n * 4); this.aS = new Float32Array(n * 2);
    const att = (arr, k) => new THREE.InstancedBufferAttribute(arr, k).setUsage(THREE.DynamicDrawUsage);
    g.setAttribute('iPos', this.bP = att(this.aP, 3)); g.setAttribute('iCol', this.bC = att(this.aC, 4)); g.setAttribute('iSR', this.bS = att(this.aS, 2));
    g.instanceCount = 0; this.geo = g;
    const mat = new THREE.ShaderMaterial({ uniforms: { map: { value: map } }, vertexShader: BB_VS, fragmentShader: BB_FS, blending, transparent: true, depthWrite: false, toneMapped: false });
    this.mesh = new THREE.Mesh(g, mat); this.mesh.frustumCulled = false; this.mesh.visible = false; this.mesh.renderOrder = order; scene.add(this.mesh);
    for (let k = 0; k < n; k++) this.list.push({ p: new V(), t: 1, life: 1, on: false, v: new V(), c0: new THREE.Color(), c1: new THREE.Color(), s0: 1, s1: 1, a0: 1, rs: 0, rot: 0, drag: 0, up: 0 });
  }
  // o: { life, v, s0, s1, a0, c, c1, rs (spin), drag, up (buoyancy), delay }
  emit(p, o) {
    const it = this.list[this.i++ % this.n];
    it.t = -(o.delay || 0); it.life = o.life; it.s0 = o.s0; it.s1 = o.s1; it.a0 = o.a0 ?? 1; it.rs = o.rs ?? rnd() * 2; it.drag = o.drag || 0; it.up = o.up || 0;
    if (o.v) it.v.copy(o.v); else it.v.set(0, 0, 0);
    it.c0.set(o.c ?? 0xffffff); it.c1.set(o.c1 ?? o.c ?? 0xffffff);
    it.p.copy(p); it.rot = Math.random() * 6.283;
    if (!it.on) { it.on = true; this.live++; }
  }
  update(dt) {
    if (!this.live) { if (this.mesh.visible) { this.mesh.visible = false; this.geo.instanceCount = 0; } return; }
    const P = this.aP, C = this.aC, S = this.aS; let j = 0;
    for (let i = 0; i < this.n; i++) {
      const it = this.list[i]; if (!it.on) continue;
      it.t += dt; if (it.t < 0) continue;
      const k = it.t / it.life; if (k >= 1) { it.on = false; this.live--; continue; }
      if (it.drag) it.v.multiplyScalar(Math.max(0, 1 - it.drag * dt));
      it.v.y += it.up * dt; it.p.addScaledVector(it.v, dt); it.rot += it.rs * dt;
      const e = 1 - Math.pow(1 - k, 3), m = Math.min(1, k * 1.6), a = it.a0 * Math.min(1, it.t * 30) * (1 - k * k);
      P[j * 3] = it.p.x; P[j * 3 + 1] = it.p.y; P[j * 3 + 2] = it.p.z;
      C[j * 4] = it.c0.r + (it.c1.r - it.c0.r) * m; C[j * 4 + 1] = it.c0.g + (it.c1.g - it.c0.g) * m; C[j * 4 + 2] = it.c0.b + (it.c1.b - it.c0.b) * m; C[j * 4 + 3] = a;
      S[j * 2] = it.s0 + (it.s1 - it.s0) * e; S[j * 2 + 1] = it.rot; j++;
    }
    this.geo.instanceCount = j; this.mesh.visible = j > 0;
    if (j) { this.bP.needsUpdate = true; this.bC.needsUpdate = true; this.bS.needsUpdate = true; }
  }
  clear() { for (const it of this.list) it.on = false; this.live = 0; this.geo.instanceCount = 0; this.mesh.visible = false; }
}

/* ---------- sparks / embers: one draw call, colour fades with life ---------- */
class Sparks {
  constructor(scene, map, n) {
    this.n = n; this.i = 0; this.live = false;
    this.pos = new Float32Array(n * 3); this.col = new Float32Array(n * 3); this.vel = new Float32Array(n * 3);
    this.life = new Float32Array(n); this.life0 = new Float32Array(n); this.base = new Float32Array(n * 3); this.grav = new Float32Array(n);
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(this.pos, 3)); g.setAttribute('color', new THREE.BufferAttribute(this.col, 3)); this.geo = g;
    this.pts = new THREE.Points(g, new THREE.PointsMaterial({ size: .08, map, vertexColors: true, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, toneMapped: false, fog: false }));
    this.pts.frustumCulled = false; scene.add(this.pts); for (let i = 0; i < n; i++) this.pos[i * 3 + 1] = -999;
    this.c = new THREE.Color();
  }
  // o: { life (s), color, grav, dir (unit vector: spray mostly this way), cone (0..1 spread around dir) }
  emit(p, n, speed = 6, up = 2, o = {}) {
    const c = this.c.set(o.color ?? 0xffc870), life = o.life ?? .45, grav = o.grav ?? 12, d = o.dir, cone = o.cone ?? .6;
    for (let k = 0; k < n; k++) {
      const i = this.i++ % this.n, j = i * 3;
      this.pos[j] = p.x; this.pos[j + 1] = p.y; this.pos[j + 2] = p.z;
      if (d) { const f = speed * (.35 + Math.random() * .65); this.vel[j] = d.x * f + rnd() * speed * cone; this.vel[j + 1] = d.y * f + rnd() * speed * cone + Math.random() * up; this.vel[j + 2] = d.z * f + rnd() * speed * cone; }
      else { this.vel[j] = rnd() * speed; this.vel[j + 1] = Math.random() * up + rnd() * speed * .5; this.vel[j + 2] = rnd() * speed; }
      const l = life * (.55 + Math.random() * .9); this.life[i] = this.life0[i] = l; this.grav[i] = grav;
      const w = .75 + Math.random() * .25; this.base[j] = c.r * w; this.base[j + 1] = c.g * w; this.base[j + 2] = c.b * w;
    }
    this.live = true;
  }
  update(dt) {
    if (!this.live) return; let any = false;
    for (let i = 0; i < this.n; i++) {
      if (this.life[i] <= 0) continue; this.life[i] -= dt; const j = i * 3;
      if (this.life[i] <= 0) { this.pos[j + 1] = -999; continue; }
      any = true; this.vel[j + 1] -= this.grav[i] * dt;
      this.pos[j] += this.vel[j] * dt; this.pos[j + 1] += this.vel[j + 1] * dt; this.pos[j + 2] += this.vel[j + 2] * dt;
      if (this.pos[j + 1] < this.floor) { this.pos[j + 1] = this.floor; this.vel[j + 1] *= -.35; this.vel[j] *= .6; this.vel[j + 2] *= .6; }
      const f = this.life[i] / this.life0[i], h = f * f;            // cools from white-hot to dull red then out
      this.col[j] = this.base[j] * Math.min(1, f * 1.6); this.col[j + 1] = this.base[j + 1] * h; this.col[j + 2] = this.base[j + 2] * h * h;
    }
    this.geo.attributes.position.needsUpdate = true; this.geo.attributes.color.needsUpdate = true; this.live = any;
  }
  clear() { this.life.fill(0); for (let i = 0; i < this.n; i++) this.pos[i * 3 + 1] = -999; this.geo.attributes.position.needsUpdate = true; this.live = false; }
}

/* ---------- metal debris: one instanced mesh, pieces bounce, shrink and are gone ---------- */
const _m = new THREE.Matrix4(), _q = new THREE.Quaternion(), _e = new THREE.Euler(), _s = new V(), _p = new V(), _c = new THREE.Color();
class Debris {
  constructor(scene, n, lite = false) {
    const geo = new THREE.BoxGeometry(1, 1, 1);
    const mat = lite ? new THREE.MeshLambertMaterial({ color: 0xffffff }) : new THREE.MeshStandardMaterial({ color: 0xffffff, metalness: .75, roughness: .45 });
    this.mesh = new THREE.InstancedMesh(geo, mat, n); this.mesh.frustumCulled = false; this.mesh.visible = false; this.mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    this.n = n; this.i = 0; this.live = 0; this.p = [];
    for (let k = 0; k < n; k++) {
      this.p.push({ on: false, t: 0, life: 1, pos: new V(), v: new V(), rot: new V(), w: new V(), sz: new V() });
      _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(k, _m); this.mesh.setColorAt(k, _c.set(0x3a3f48));
    }
    scene.add(this.mesh);
  }
  // o.dir (unit vector): chips fly mostly that way (e.g. off a plate along the reflected bullet)
  emit(p, n, size = 1, o = null) {
    const s = Math.sqrt(size), dir = o && o.dir;
    for (let k = 0; k < n; k++) {
      const i = this.i++ % this.n, d = this.p[i];
      if (!d.on) { d.on = true; this.live++; }
      d.t = 0; d.life = 1.1 + Math.random() * .8; d.pos.copy(p);
      if (dir) d.v.set(dir.x * 5 + rnd() * 3, dir.y * 5 + 1.5 + Math.random() * 2.5, dir.z * 5 + rnd() * 3).multiplyScalar((.6 + Math.random() * .6) * Math.max(.5, s));
      else d.v.set(rnd() * 10, 3 + Math.random() * 6, rnd() * 10).multiplyScalar(s);
      d.rot.set(Math.random() * 6, Math.random() * 6, Math.random() * 6); d.w.set(rnd() * 22, rnd() * 22, rnd() * 22);
      const plate = Math.random() < .5;   // mix of flat plates and chunky bits
      d.sz.set(.05 + Math.random() * .12, plate ? .015 + Math.random() * .02 : .04 + Math.random() * .07, .05 + Math.random() * .12).multiplyScalar(s);
      this.mesh.setColorAt(i, _c.set([0x2c3038, 0x454b55, 0x5b5f66, 0x3a2a22, 0x23262b][i % 5]));
    }
    this.mesh.instanceColor.needsUpdate = true; this.mesh.visible = true;
  }
  update(dt, floor) {
    if (!this.live) return;
    for (let i = 0; i < this.n; i++) {
      const d = this.p[i]; if (!d.on) continue;
      d.t += dt;
      if (d.t >= d.life) { d.on = false; this.live--; _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(i, _m); continue; }
      d.v.y -= 13 * dt; d.pos.addScaledVector(d.v, dt); d.rot.addScaledVector(d.w, dt);
      const half = d.sz.y * .5;
      if (d.pos.y < floor + half) { d.pos.y = floor + half; d.v.y *= -.32; d.v.x *= .55; d.v.z *= .55; d.w.multiplyScalar(.5); }
      const k = d.t / d.life, sh = k > .7 ? 1 - (k - .7) / .3 : 1;      // shrink away in the last 30% of life
      _s.copy(d.sz).multiplyScalar(sh); _q.setFromEuler(_e.set(d.rot.x, d.rot.y, d.rot.z)); _m.compose(d.pos, _q, _s); this.mesh.setMatrixAt(i, _m);
    }
    this.mesh.instanceMatrix.needsUpdate = true;
    if (!this.live) this.mesh.visible = false;
  }
  clear() { for (let i = 0; i < this.n; i++) { this.p[i].on = false; _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(i, _m); } this.mesh.instanceMatrix.needsUpdate = true; this.live = 0; this.mesh.visible = false; }
}

/* ---------- streaks: bullet tracers, sniper vapour trails, enemy laser sights (one draw call) ---------- */
// geometry: unit tube along +Z (0..1), brighter head via vertex colours
const ZUP = new V(0, 0, 1);
class Streaks {
  constructor(scene, n) {
    const geo = new THREE.CylinderGeometry(1, .35, 1, 6, 1, true); geo.rotateX(Math.PI / 2); geo.translate(0, 0, .5);
    const mat = new THREE.MeshBasicMaterial({ color: 0xffffff, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, toneMapped: false, fog: false });
    this.mesh = new THREE.InstancedMesh(geo, mat, n); this.mesh.frustumCulled = false; this.mesh.visible = false; this.mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    this.n = n; this.i = 0; this.live = 0; this.p = [];
    for (let k = 0; k < n; k++) { this.p.push({ on: false, a: new V(), b: new V(), dir: new V(), len: 0, t: 0, kind: 0, w: .01, c: new THREE.Color(), life: .1, speed: 0 }); _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(k, _m); this.mesh.setColorAt(k, _c.set(0)); }
    scene.add(this.mesh);
  }
  _take() { const i = this.i++ % this.n, s = this.p[i]; if (!s.on) { s.on = true; this.live++; } this.mesh.visible = true; s.t = 0; return s; }
  // travelling bullet streak from a (muzzle) to b (impact)
  tracer(a, b, o = {}) {
    const s = this._take(); s.kind = 0; s.a.copy(a); s.b.copy(b); s.dir.subVectors(b, a); s.len = s.dir.length() || .001; s.dir.divideScalar(s.len);
    s.speed = o.speed || 260; s.w = o.w || .012; s.tail = o.tail || 3.5; s.c.set(o.c ?? 0xffd890); s.life = (s.len + s.tail) / s.speed + .03;
  }
  // full-length line that lingers and fades (sniper vapour trail)
  trail(a, b, o = {}) {
    const s = this._take(); s.kind = 1; s.a.copy(a); s.b.copy(b); s.dir.subVectors(b, a); s.len = s.dir.length() || .001; s.dir.divideScalar(s.len);
    s.w = o.w || .02; s.c.set(o.c ?? 0x9fb8d0); s.life = o.life || .45;
  }
  // laser sight held while an enemy charges: call again each frame to keep it alive (returns handle)
  laser(a, b, o = {}) {
    const s = this._take(); s.kind = 2; s.a.copy(a); s.b.copy(b); s.dir.subVectors(b, a); s.len = s.dir.length() || .001; s.dir.divideScalar(s.len);
    s.w = o.w || .012; s.c.set(o.c ?? 0xff2040); s.life = o.life || .4; return s;
  }
  update(dt) {
    if (!this.live) return;
    for (let i = 0; i < this.n; i++) {
      const s = this.p[i]; if (!s.on) continue;
      s.t += dt;
      if (s.t >= s.life) { s.on = false; this.live--; _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(i, _m); continue; }
      let from, len, bright;
      if (s.kind === 0) {
        const hp = s.t * s.speed + .6, head = Math.min(s.len, hp), tail = Math.min(head, Math.max(0, hp - s.tail));  // starts a little ahead of the muzzle
        if (head - tail < .02 && hp > s.len) { s.on = false; this.live--; _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(i, _m); continue; }
        from = tail; len = Math.max(.02, head - tail); bright = 1;
      } else if (s.kind === 1) { from = 0; len = s.len; const k = s.t / s.life; bright = .55 * (1 - k) * (1 - k); }
      else { from = 0; len = s.len; const k = s.t / s.life; bright = (.35 + .65 * k) * (.8 + Math.random() * .2); }
      _p.copy(s.a).addScaledVector(s.dir, from);
      _q.setFromUnitVectors(ZUP, s.dir);
      const w = s.kind === 1 ? s.w * (1 + s.t * 3) : s.kind === 2 ? s.w * (.6 + s.t / s.life) : s.w;
      _s.set(w, w, len); _m.compose(_p, _q, _s); this.mesh.setMatrixAt(i, _m);
      this.mesh.setColorAt(i, _c.copy(s.c).multiplyScalar(bright));
    }
    this.mesh.instanceMatrix.needsUpdate = true; this.mesh.instanceColor.needsUpdate = true;
    if (!this.live) this.mesh.visible = false;
  }
  clear() { for (let i = 0; i < this.n; i++) { this.p[i].on = false; _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(i, _m); } this.mesh.instanceMatrix.needsUpdate = true; this.live = 0; this.mesh.visible = false; }
}

/* ---------- warp-in beams (vertical light columns) ---------- */
class Beams {
  constructor(scene, n) {
    const geo = new THREE.CylinderGeometry(1, 1, 1, 18, 1, true); geo.translate(0, .5, 0);
    const mat = new THREE.MeshBasicMaterial({ map: TX.beam, color: 0xffffff, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, side: THREE.DoubleSide, toneMapped: false, fog: false });
    this.mesh = new THREE.InstancedMesh(geo, mat, n); this.mesh.frustumCulled = false; this.mesh.visible = false; this.mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    this.n = n; this.i = 0; this.live = 0; this.p = [];
    for (let k = 0; k < n; k++) { this.p.push({ on: false, pos: new V(), r: 1, h: 3, t: 0, life: .7, c: new THREE.Color() }); _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(k, _m); this.mesh.setColorAt(k, _c.set(0)); }
    scene.add(this.mesh);
  }
  emit(p, r, h, c = 0x5fd8ff, life = .75) { const i = this.i++ % this.n, b = this.p[i]; if (!b.on) { b.on = true; this.live++; } b.pos.copy(p); b.r = r; b.h = h; b.t = 0; b.life = life; b.c.set(c); this.mesh.visible = true; }
  update(dt) {
    if (!this.live) return;
    for (let i = 0; i < this.n; i++) {
      const b = this.p[i]; if (!b.on) continue; b.t += dt; const k = b.t / b.life;
      if (k >= 1) { b.on = false; this.live--; _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(i, _m); continue; }
      const rr = b.r * (k < .25 ? .3 + 2.8 * k : 1 - (k - .25) * 1.1), hh = b.h * Math.min(1, k * 6);  // shoots up, then narrows to nothing
      _q.identity(); _s.set(Math.max(.01, rr), hh, Math.max(.01, rr)); _m.compose(b.pos, _q, _s); this.mesh.setMatrixAt(i, _m);
      this.mesh.setColorAt(i, _c.copy(b.c).multiplyScalar(k < .2 ? 1.4 : 1.4 * (1 - (k - .2) / .8)));
    }
    this.mesh.instanceMatrix.needsUpdate = true; this.mesh.instanceColor.needsUpdate = true;
    if (!this.live) this.mesh.visible = false;
  }
  clear() { for (let i = 0; i < this.n; i++) { this.p[i].on = false; _m.makeScale(0, 0, 0); this.mesh.setMatrixAt(i, _m); } this.mesh.instanceMatrix.needsUpdate = true; this.live = 0; this.mesh.visible = false; }
}

/* ---------- floor decals: shock rings (additive) and scorch marks (fade out) ---------- */
class Decals {
  constructor(scene, map, blending, n) {
    this.list = []; this.i = 0; this.live = 0;
    const geo = new THREE.PlaneGeometry(1, 1); geo.rotateX(-Math.PI / 2);
    for (let k = 0; k < n; k++) {
      const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ map, blending, transparent: true, depthWrite: false, toneMapped: false, fog: false, polygonOffset: true, polygonOffsetFactor: -2 }));
      m.visible = false; m.renderOrder = -1; scene.add(m); this.list.push({ m, on: false, t: 0, life: 1, r: 1, grow: 0, a0: 1 });
    }
  }
  emit(p, r, o = {}) {
    const d = this.list[this.i++ % this.list.length]; if (!d.on) { d.on = true; this.live++; }
    d.t = 0; d.life = o.life || 1; d.r = r; d.grow = o.grow || 0; d.a0 = o.a0 ?? 1;
    d.m.position.copy(p); d.m.rotation.y = Math.random() * 6.283; d.m.material.color.set(o.c ?? 0xffffff); d.m.visible = true;
  }
  update(dt) {
    if (!this.live) return;
    for (const d of this.list) {
      if (!d.on) continue; d.t += dt; const k = d.t / d.life;
      if (k >= 1) { d.on = false; d.m.visible = false; this.live--; continue; }
      const s = d.grow ? d.r * (1 - Math.pow(1 - k, 3)) : d.r; d.m.scale.set(s, 1, s);
      d.m.material.opacity = d.a0 * (d.grow ? 1 - k : Math.min(1, (1 - k) * 3));
    }
  }
  clear() { for (const d of this.list) { d.on = false; d.m.visible = false; } this.live = 0; }
}

/* ---------- the effect system ---------- */
// o.lite (light mode, small GPUs): smaller pools, about half the fire and smoke sprites and smaller smoke (big soft sprites
// are the costliest pixels: every layer is blended over the ones behind it), Lambert debris, no smoke on bullet impacts
export function createFX(scene, floorY, o = {}) {
  makeTextures();
  const lite = !!o.lite;
  const F = {
    floor: floorY, lite,
    smoke: new SpritePool(scene, TX.smoke, THREE.NormalBlending, lite ? 40 : 64, 1),
    fire: new SpritePool(scene, TX.fire, THREE.AdditiveBlending, lite ? 44 : 72, 2),
    glow: new SpritePool(scene, TX.glow, THREE.AdditiveBlending, lite ? 44 : 64, 3),
    spark: new Sparks(scene, TX.glow, lite ? 256 : 480),
    debris: new Debris(scene, lite ? 40 : 72, lite),
    streak: new Streaks(scene, lite ? 32 : 40),
    beam: new Beams(scene, 8),
    ring: new Decals(scene, TX.ring, THREE.AdditiveBlending, 6),
    scorch: new Decals(scene, TX.scorch, THREE.NormalBlending, 6),
    fx: 1
  };
  F.spark.floor = floorY;
  const P = new V(), VV = new V();
  // F.marks: the bullet-mark system from decals.js (createDecals sets it), updated and cleared with the effects
  F.marks = null;
  F.update = dt => { F.fire.update(dt); F.smoke.update(dt); F.glow.update(dt); F.spark.update(dt); F.debris.update(dt, F.floor); F.streak.update(dt); F.beam.update(dt); F.ring.update(dt); F.scorch.update(dt); if (F.marks) F.marks.update(dt); };
  // loading-time warm-up: put one of every effect on screen so the first real explosion draws with everything ready
  F.warm = on => {
    if (!on) return;
    P.set(0, 0, -6);
    F.fire.emit(P, { life: 1, s0: .2, s1: .2 }); F.smoke.emit(P, { life: 1, s0: .2, s1: .2 }); F.glow.emit(P, { life: 1, s0: .2, s1: .2 });
    F.spark.emit(P, 4, 1, 1); F.debris.emit(P, 2, .3); VV.set(0, 0, -8); F.streak.tracer(P, VV); F.streak.trail(P, VV);
    P.y = F.floor; F.beam.emit(P, .3, 1); F.ring.emit(P, .5); F.scorch.emit(P, .5);
    if (F.marks) F.marks.warm(true);
    F.update(.001);
  };
  F.clear = () => { F.fire.clear(); F.smoke.clear(); F.glow.clear(); F.spark.clear(); F.debris.clear(); F.streak.clear(); F.beam.clear(); F.ring.clear(); F.scorch.clear(); if (F.marks) F.marks.clear(); };
  // big explosion: flash, white-hot fireball cooling to red, sooty smoke column, embers, debris, floor ring + scorch
  F.explode = (p, size = 1) => {
    const q = F.fx, kf = lite ? .6 : 1, ks = lite ? .5 : 1, ss = lite ? .75 : 1;
    F.glow.emit(p, { life: .16, s0: 2.2 * size, s1: 5 * size, c: 0xfff2d0 });
    F.glow.emit(p, { life: .5, s0: 1.5 * size, s1: 3.2 * size, c: 0xff7a20, a0: .7 });
    const nf = Math.round(6 * size * q * kf) + (lite ? 2 : 3);
    for (let i = 0; i < nf; i++) {
      P.set(p.x + rnd() * .7 * size, p.y + (Math.random() - .3) * .5 * size, p.z + rnd() * .7 * size);
      VV.set(rnd() * 2.4, .8 + Math.random() * 1.6, rnd() * 2.4).multiplyScalar(size);
      F.fire.emit(P, { life: .5 + Math.random() * .45, s0: .45 * size, s1: (1.7 + Math.random() * .9) * size, v: VV, c: 0xfff0c8, c1: 0xb02808, drag: 2.5, up: 1.5, rs: rnd() * 3, delay: Math.random() * .08 });
    }
    const ns = Math.round(5 * size * q * ks) + (lite ? 1 : 2);
    for (let i = 0; i < ns; i++) {
      P.set(p.x + rnd() * size, p.y + Math.random() * .4 * size, p.z + rnd() * size);
      VV.set(rnd() * 1.4, 1 + Math.random() * 1.2, rnd() * 1.4).multiplyScalar(size * .8);
      F.smoke.emit(P, { life: 1.5 + Math.random() * .9, s0: .7 * size * ss, s1: (2.6 + Math.random() * 1.4) * size * ss, v: VV, c: 0x1c1b1d, c1: 0x6d6c70, a0: .8, drag: 1.2, up: .4, rs: rnd() * .8, delay: .05 + Math.random() * .15 });
    }
    F.spark.emit(p, Math.round(46 * size * q), 11 * Math.sqrt(size), 7, { life: .9, color: 0xffd090 });
    F.debris.emit(p, Math.round(7 * size * q) + 2, size);
    if (p.y < F.floor + 2.6 * size) {
      P.set(p.x, F.floor + .02, p.z);
      F.ring.emit(P, 5.5 * size, { life: .5, grow: 1, c: 0xffb060, a0: .9 });
      if (F.marks) F.marks.ground(P, 'nade', size);                         // lasting scorch with glowing embers (pooled with the bullet marks)
      else if (q >= .8) { P.y = F.floor + .015; F.scorch.emit(P, 2.2 * size, { life: 4, a0: .85 }); }
    }
  };
  // a bullet hitting armour. dir = the bullet's direction: sparks ricochet back off the plate toward the shooter,
  // a white-hot glint flashes on the panel, a chip of paint / smoke now and then. kind: 'metal' | 'head' | 'shield'
  const BACK = new V();
  F.impact = (p, kind = 'metal', dir = null) => {
    if (dir) BACK.copy(dir).multiplyScalar(-1);
    if (kind === 'shield') { F.spark.emit(p, 6, 3, 2, { color: 0x66ccff, life: .35, grav: 4, dir: dir ? BACK : null, cone: .9 }); F.glow.emit(p, { life: .2, s0: .3, s1: .9, c: 0x66ccff }); return; }
    const head = kind === 'head';
    F.spark.emit(p, head ? 16 : 10, head ? 8 : 6, 2.5, { life: head ? .5 : .4, color: head ? 0xffe0a0 : 0xffc070, dir: dir ? BACK : null, cone: .55 });
    F.glow.emit(p, { life: .09, s0: head ? .7 : .45, s1: head ? 1.3 : .8, c: head ? 0xfff0b0 : 0xfff4e0 });          // glint on the plate
    F.glow.emit(p, { life: .22, s0: .2, s1: head ? .7 : .45, c: head ? 0xffb030 : 0xff8a30, a0: .6 });             // the plate glowing hot for a moment
    if (!lite && Math.random() < .35 * F.fx) F.smoke.emit(p, { life: .55, s0: .12, s1: .55, v: VV.set(rnd() * .4, .5, rnd() * .4), c: 0x55565a, c1: 0x8a8a8e, a0: .45, drag: 2 });
    if (Math.random() < (head ? .4 : .18) * F.fx) F.debris.emit(p, 1, .15);
  };
  // electrical short on a damaged robot: a few blue-white sparks and a flicker (cheap; called every so often)
  F.zap = (p, size = 1) => {
    F.spark.emit(p, Math.max(2, Math.round(5 * F.fx * size)), 3.5 * size, 2, { life: .3, color: Math.random() < .5 ? 0xbfe8ff : 0xffd890, grav: 8 });
    F.glow.emit(p, { life: .08, s0: .15 * size, s1: .5 * size, c: 0x9fd8ff, a0: .9 });
  };
  // dust kicked up from the floor (missed shots, footsteps)
  F.dust = (p, size = 1) => {
    P.set(p.x, F.floor + .05, p.z);
    for (let i = lite ? 1 : 0; i < 2; i++) F.smoke.emit(P, { life: .7 + Math.random() * .4, s0: .15 * size, s1: (.7 + Math.random() * .3) * size, v: VV.set(rnd() * .8 * size, (.5 + Math.random() * .5) * size, rnd() * .8 * size), c: 0x8a7f70, c1: 0xb0a898, a0: .55, drag: 2.5 });
  };
  return F;
}
