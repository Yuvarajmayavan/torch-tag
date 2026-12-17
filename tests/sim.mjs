// Synthetic test bench for body tracking (run: node tests/sim.mjs).
// Simulates people moving in front of a 1280x720 camera, a pose model with noise, missed frames,
// occlusion (hidden landmarks, sometimes wrongly marked visible), 45 ms processing delay, flash codes
// seen only while the phone is up, and a shooter whose crosshair follows a target.
// Compares the v5 logic (tests/baseline_v5.mjs) with the new js/trackcore.js.
import { Tracker, CFG, histRGBA, makeSig, simSig, partM, hitShape } from '../js/trackcore.js';
globalThis.__hs = hitShape;
import { OldTracker, oldHist, oldSim, oldMerge } from './baseline_v5.mjs';
import { mergeSig } from '../js/trackcore.js';

const VW = 1280, VH = 720, POSE_MS = 1000 / 12, LAT = 45;
let seed = 1;
const rnd = () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const gauss = () => { let u = 0, v = 0; while (!u) u = rnd(); while (!v) v = rnd(); return Math.sqrt(-2 * Math.log(u)) * Math.cos(2 * Math.PI * v); };
const U = (a, b) => a + (b - a) * rnd();

/* ---------- people ---------- */
// state at time t: {x, H, face, ph, up, hidden}
function landmarks(s) {
  const { x, H, face, ph, up } = s, top = 300 + .55 * H - H, k = 1 - .55 * face, P = new Array(33);
  const at = (i, dx, fy) => P[i] = { x: x + dx * H, y: top + fy * H };
  const sym = (l, r, dx, fy) => { at(l, dx, fy); at(r, -dx, fy); };
  at(0, 0, .08); sym(1, 4, .012 * k, .065); sym(2, 5, .02 * k, .065); sym(3, 6, .028 * k, .065); sym(7, 8, .045 * (1 - .3 * face), .07); sym(9, 10, .012 * k, .1);
  const sw = .1 * (1 - .6 * face), hh = .055 * (1 - .5 * face); sym(11, 12, sw, .18); sym(23, 24, hh, .48);
  const sn = Math.sin(ph);
  if (up) { sym(13, 14, .12 * k, .33); sym(15, 16, .04, .27); sym(17, 18, .035, .29); sym(19, 20, .03, .255); sym(21, 22, .02, .265); }
  else { at(13, .15 * k, .34); at(14, -.15 * k, .34); at(15, .17 * k + .03 * sn, .49); at(16, -.17 * k - .03 * sn, .49); at(17, .175 * k + .03 * sn, .53); at(18, -.175 * k - .03 * sn, .53); at(19, .17 * k + .03 * sn, .535); at(20, -.17 * k - .03 * sn, .535); at(21, .16 * k + .03 * sn, .52); at(22, -.16 * k - .03 * sn, .52); }
  at(25, .055 * k + .04 * sn, .72); at(26, -.055 * k - .04 * sn, .72); at(27, .055 * k + .08 * sn, .955); at(28, -.055 * k - .08 * sn, .955);
  at(29, .055 * k + .08 * sn, .97); at(30, -.055 * k - .08 * sn, .97); at(31, .06 * k + .08 * sn, .985); at(32, -.06 * k - .08 * sn, .985);
  return P;
}
const capP = (a, b, r, z) => ({ k: 's', z, ax: a.x, ay: a.y, bx: b.x, by: b.y, r });
function truthShape(s, wk) {
  const P = landmarks(s), H = s.H, top = 300 + .55 * H - H, parts = [];
  parts.push({ k: 'e', z: 'head', x: s.x, y: top + .0675 * H, rx: .046 * H * wk, ry: .068 * H });
  parts.push(capP({ x: s.x, y: top + .12 * H }, { x: s.x, y: top + .18 * H }, .03 * H, 'body'));
  const sw = (P[11].x - s.x) + .035 * H * wk * (1 - .4 * s.face), hw = (P[23].x - s.x) + .045 * H * wk;
  parts.push({ k: 'p', z: 'body', pts: [[s.x + sw, top + .165 * H], [s.x - sw, top + .165 * H], [s.x - hw, top + .53 * H], [s.x + hw, top + .53 * H]] });
  for (const [a, b, c] of [[11, 13, 15], [12, 14, 16]]) { parts.push(capP(P[a], P[b], .03 * H * wk, 'body')); parts.push(capP(P[b], P[c], .025 * H * wk, 'body')); parts.push({ k: 'e', z: 'body', x: P[c].x, y: P[c].y + .015 * H, rx: .03 * H, ry: .035 * H }); }
  for (const [a, b, c, d] of [[23, 25, 27, 31], [24, 26, 28, 32]]) { parts.push(capP(P[a], P[b], .05 * H * wk, 'legs')); parts.push(capP(P[b], P[c], .033 * H * wk, 'legs')); parts.push(capP(P[c], P[d], .022 * H, 'legs')); }
  return { P, parts, H };
}
const inside = (sh, x, y) => { let z = null; for (const p of sh.parts) if (partM(p, x, y) >= 0) { if (p.z === 'head' || (p.z === 'body' && z !== 'head') || !z) z = p.z; } return z; };
// truth: who (front-most) is at x,y
function truthAt(world, x, y) {
  let best = null;
  for (const w of world) { if (w.hidden) continue; const z = inside(w.sh, x, y); if (z && (!best || w.sh.H > best.H)) best = { id: w.p.id, zone: z, H: w.sh.H }; }
  return best;
}
const phonePt = w => { const P = w.sh.P; return { x: (P[15].x + P[16].x) / 2, y: (P[15].y + P[16].y) / 2 - .02 * w.sh.H }; };

/* ---------- pose model output ---------- */
function detect(world) {
  const out = [];
  for (const w of world) {
    if (w.hidden || rnd() < .03) continue;
    const front = world.filter(o => o !== w && !o.hidden && o.sh.H > w.sh.H);
    const occ = w.sh.P.map(p => p.x < 0 || p.x > VW || p.y < 0 || p.y > VH || front.some(o => inside(o.sh, p.x, p.y)));
    const key = [0, 7, 8, 11, 12, 13, 14, 15, 16, 23, 24, 25, 26], fr = key.filter(i => occ[i]).length / key.length;
    if (fr > .85 || (fr > .6 && rnd() < .7)) continue;
    const H = w.sh.H, l = w.sh.P.map((p, i) => {
      if (!occ[i]) return { x: (p.x + gauss() * .012 * H) / VW, y: (p.y + gauss() * .012 * H) / VH, visibility: U(.8, 1), presence: U(.85, 1) };
      if (rnd() < .75) return { x: (p.x + gauss() * .04 * H) / VW, y: (p.y + gauss() * .04 * H) / VH, visibility: U(.05, .45), presence: U(.3, .9) };
      return { x: (p.x + gauss() * .025 * H) / VW, y: (p.y + gauss() * .025 * H) / VH, visibility: U(.55, .85), presence: U(.6, .95) };   // wrongly "visible"
    });
    out.push({ l, w });
  }
  for (let i = out.length - 1; i > 0; i--) { const j = Math.floor(rnd() * (i + 1)); [out[i], out[j]] = [out[j], out[i]]; }
  return out;
}
// clothing pixels as this camera sees them (lighting drifts, occluders mix in)
function patch(w, world, part, light) {
  const sh = w.sh, P = sh.P, front = world.filter(o => o !== w && !o.hidden && o.sh.H > sh.H), d = new Uint8ClampedArray(24 * 24 * 4);
  let occN = 0;
  for (let i = 0; i < 576; i++) {
    let x, y;
    if (part === 'torso') { x = U(P[12].x, P[11].x); y = U(P[11].y + .03 * sh.H, P[23].y - .02 * sh.H); }
    else { const s = rnd() < .5 ? [23, 25] : [24, 26], k = U(.1, .9); x = P[s[0]].x + (P[s[1]].x - P[s[0]].x) * k + gauss() * .02 * sh.H; y = P[s[0]].y + (P[s[1]].y - P[s[0]].y) * k; }
    const o = front.find(f => inside(f.sh, x, y));
    let c = o ? (part === 'torso' || inside(o.sh, x, y) === 'body' ? o.p.shirt : o.p.pants) : part === 'torso' ? w.p.shirt : w.p.pants;
    if (o) occN++;
    if (rnd() < .08) c = [U(20, 230), U(20, 230), U(20, 230)];
    const shade = U(.78, 1.12);
    for (let k = 0; k < 3; k++) d[i * 4 + k] = c[k] * shade * light.b * light.cast[k] + gauss() * 5;
    d[i * 4 + 3] = 255;
  }
  if (part === 'legs' && occN > 400) return null;
  return d;
}
function sigFor(w, world, light) {
  const wb = light.cast.map(c => (1 / c) * (1 + gauss() * .03)), lref = 110 * light.b;
  const t = patch(w, world, 'torso', light), lg = patch(w, world, 'legs', light);
  return makeSig(histRGBA(t, wb, lref), lg && histRGBA(lg, wb, lref));
}

/* ---------- scenarios ---------- */
const CLOTH = [[200, 30, 40], [30, 60, 170], [40, 140, 60], [230, 230, 225], [25, 25, 30], [210, 170, 40], [120, 60, 150], [90, 90, 95], [240, 120, 30], [40, 160, 170]];
const person = (id, shirt, pants, path) => ({ id, shirt: CLOTH[shirt], pants: CLOTH[pants], wk: U(.95, 1.25), path });
const tri = (t, period) => { const f = (t / period) % 1; return f < .5 ? f * 4 - 1 : 3 - f * 4; };   // -1..1..-1
const SC = {
  'solo strafe (fast, phone hidden after 3 s)': () => [person('A', 0, 4, t => ({ x: 640 + 420 * tri(t, 2600), H: 380, face: .2, ph: t / 160, up: t < 3000 }))],
  'two apart, wandering': () => [
    person('A', 0, 4, t => ({ x: 400 + 120 * Math.sin(t / 900), H: 380, face: .1, ph: t / 200, up: (t % 6000) < 3000 })),
    person('B', 1, 7, t => ({ x: 880 + 120 * Math.sin(t / 1100 + 1), H: 360, face: .1, ph: t / 220, up: (t % 7000) > 3500 }))],
  'cross, different depth (phones hidden)': () => [
    person('A', 0, 4, t => ({ x: 640 + 480 * tri(t, 5200), H: 470, face: .3, ph: t / 170, up: t < 3000 })),
    person('B', 1, 7, t => ({ x: 640 - 480 * tri(t, 6100), H: 330, face: .3, ph: t / 190, up: t < 3000 }))],
  'cross, same depth (phones hidden)': () => [
    person('A', 0, 4, t => ({ x: 640 + 450 * tri(t, 5200), H: 385, face: .4, ph: t / 170, up: t < 3000 })),
    person('B', 1, 7, t => ({ x: 640 - 450 * tri(t, 5800), H: 370, face: .4, ph: t / 190, up: t < 3000 }))],
  'cross, same depth, SAME clothes': () => [
    person('A', 1, 4, t => ({ x: 640 + 450 * tri(t, 5200), H: 385, face: .4, ph: t / 170, up: t < 3000 })),
    person('B', 1, 4, t => ({ x: 640 - 450 * tri(t, 5800), H: 370, face: .4, ph: t / 190, up: t < 3000 }))],
  'hide behind wall, other player steps out': () => [
    person('A', 0, 4, t => ({ x: 520 + 60 * Math.sin(t / 700), H: 400, face: .1, ph: t / 200, up: t < 3000, hidden: (t % 5000) > 2600 && (t % 5000) < 2600 + 2200 })),
    person('B', 2, 7, t => ({ x: 540 + 60 * Math.sin(t / 650), H: 405, face: .1, ph: t / 210, up: false, hidden: !((t % 5000) > 3000 && (t % 5000) < 4700) }))],
  'group of 4, phones up 30%': () => [0, 1, 2, 3].map(i => person('P' + i, [0, 1, 2, 5][i], [4, 7, 3, 4][i], t => ({ x: 640 + 520 * Math.sin(t / (1700 + i * 370) + i * 1.7), H: 260 + i * 70 + 30 * Math.sin(t / 2300 + i), face: .5 + .5 * Math.sin(t / 1500 + i), ph: t / (170 + 20 * i), up: ((t + i * 1700) % 7000) < 2100 })))
};

/* ---------- run ---------- */
function run(name, mk, sd, sys) {
  seed = sd * 7919 + name.length; const people = mk();
  const T = sys === 'new' ? new Tracker() : new OldTracker();
  const st = { shots: 0, ok: 0, wrong: 0, miss: 0, phantom: 0, air: 0, zoneOk: 0, why: {} };
  const pending = [];  // pose results waiting for processing delay
  let upSince = {}, aim = null, hud = { lock: null, zone: 'body', until: 0, src: '' }, light = { b: 1, cast: [1, 1, 1] };
  const DUR = 26000;
  // what the other phones learned about each player's clothes (their own light), shared through the room
  if (LOOK) for (const p of people) for (let k = 0; k < 3; k++) {
    const w0 = { p, s: p.path(500), hidden: false }; w0.sh = truthShape(w0.s, p.wk);
    const L = { b: U(.6, 1.4), cast: [1 + U(-.12, .12), 1, 1 + U(-.12, .12)] };
    p.sn = mergeSig(p.sn, sigFor(w0, [w0], L)); p.so = oldMerge(p.so, oldHist(patch(w0, [w0], 'torso', L)));
  }
  const room = people.map(p => ({ id: p.id, sig: p.sn, so: p.so }));
  let nextLook = 0;
  const worldAt = t => people.map(p => { const s = p.path(t); return { p, s, hidden: !!s.hidden, sh: truthShape(s, p.wk) }; });
  let nextPose = 0, nextHud = 0, nextFire = 500, nextAim = 0;
  for (let t = 0; t < DUR; t += 5) {
    const world = worldAt(t);
    light.b = 1 + .22 * Math.sin(t / 4100 + sd); light.cast = [1 + .1 * Math.sin(t / 3300 + sd), 1, 1 + .1 * Math.cos(t / 2900 + sd)];
    for (const w of world) { if (w.s.up && !w.hidden) upSince[w.p.id] ??= t; else delete upSince[w.p.id]; }
    if (t >= nextPose) {          // camera frame goes into the pose model
      nextPose += POSE_MS;
      const dets = detect(world), snap = world, lt = { b: light.b, cast: light.cast.slice() };
      pending.push({ at: t + LAT, tF: t, dets, snap, lt });
    }
    while (pending.length && pending[0].at <= t) {
      const r = pending.shift();
      const sigs = new Map(), sg = i => { if (!sigs.has(i)) sigs.set(i, sigFor(r.dets[i].w, r.snap, r.lt)); return sigs.get(i); };
      if (sys === 'new') T.update(r.dets.map(d => d.l), r.tF, VW, VH, sg);
      else T.update(r.dets.map(d => d.l), t, VW, VH);
      if (LOOK && t >= nextLook) {          // clothing look-up for bodies without a flash name, every 0.5 s
        nextLook = t + 500;
        if (sys === 'new') { for (const x of T.tracks) if (x.tObs === r.tF && x.conf !== 'flash') T.look(x, sg(x.det), room, t); }
        else for (const x of T.tracks) {
          if (x.seen !== t || x.conf === 'flash') continue;
          const di = r.dets.findIndex(d => d.l === x.l); if (di < 0) continue;
          const v = oldHist(patch(r.dets[di].w, r.snap, 'torso', r.lt)); let best = null, bv = 0, sec = 0;
          for (const o of room) { const q = oldSim(v, o.so); if (q > bv) { sec = bv; bv = q; best = o.id; } else if (q > sec) sec = q; }
          const taken = T.tracks.some(y => y !== x && y.pid === best && y.conf === 'flash');
          if (best && bv >= .86 && bv - sec >= .05 && !taken) { x.pid = best; x.conf = 'look'; } else if (x.conf === 'look' && bv < .8) { x.pid = null; x.conf = ''; }
        }
      }
      // flash codes decoded in the body regions (needs the phone up ~0.6 s, then found ~60% of steps)
      for (const w of world) {
        if (w.hidden || upSince[w.p.id] == null || t - upSince[w.p.id] < 600 || rnd() > .6) continue;
        const ph = phonePt(w); if (truthAt(world, ph.x, ph.y)?.id !== w.p.id) continue;
        const x = ph.x + U(-.06, .06) * w.sh.H, y = ph.y + U(-.06, .06) * w.sh.H;
        if (sys === 'new') T.bindFlash(w.p.id, x, y, t, .8); else T.flash(w.p.id, x / VW, y / VH);
      }
    }
    // shooter: crosshair follows a spot on the target's body (+ hand shake)
    if (t >= nextAim || !aim) {
      nextAim = t + U(900, 2200); const vis = world.filter(w => !w.hidden);
      if (vis.length) { const w = vis[Math.floor(rnd() * vis.length)], zr = rnd(); aim = { id: w.p.id, fy: zr < .2 ? U(.03, .11) : zr < .65 ? U(.2, .5) : U(.56, .95), fx: U(-.06, .06) }; }
    }
    const tw = world.find(w => w.p.id === aim?.id);
    if (!tw || tw.hidden) { aim = null; continue; }
    const H = tw.sh.H, top = 300 + .55 * H - H;
    const ax = tw.s.x + aim.fx * H * (aim.fy > .55 ? .6 : 1) + gauss() * .01 * H, ay = top + aim.fy * H + gauss() * .01 * H;
    // aim-box flash: one visible phone inside the 86 px box
    const box = 86 / 2, phones = world.filter(w => !w.hidden && upSince[w.p.id] != null && t - upSince[w.p.id] > 900).filter(w => { const p = phonePt(w); return Math.abs(p.x - ax) < box && Math.abs(p.y - ay) < box && truthAt(world, p.x, p.y)?.id === w.p.id; });
    const boxId = phones.length === 1 ? phones[0].p.id : null;
    if (sys === 'old' && t >= nextHud) {    // v5 hudLoop (every 90 ms)
      nextHud += 90; const u = T.under(ax / VW, ay / VH, t);
      if (u && u.t.pid) { hud.lock = u.t.pid; hud.zone = u.zone; hud.src = 'body'; hud.until = t + 200; }
      else if (boxId) { hud.lock = boxId; hud.zone = 'body'; hud.src = 'flash'; hud.until = t + 300; }
      else if (t > hud.until) hud.lock = null;
    }
    if (t >= nextFire) {
      nextFire = t + U(60, 180);
      let to = null, z = 'body', why = '';
      if (sys === 'old') { to = hud.lock; z = hud.zone; }
      else {
        const f = T.pick(ax, ay, t);
        if (f && !f.amb && f.t.pid) { to = f.t.pid; z = f.zone; }
        else if ((!f || !f.amb) && boxId && T.flashOK(boxId, ax, ay, t, box)) to = boxId;
        why = !f ? (T.tracks.some(x => T.fresh(x, t)) ? 'outside' : 'nobody') : f.amb ? 'ambiguous' : 'no name';
      }
      const tr = truthAt(world, ax, ay);
      if (!tr) { st.air++; if (to) st.phantom++; continue; }
      st.shots++;
      if (!to) { st.miss++; if (why) st.why[why] = (st.why[why] || 0) + 1; } else if (to === tr.id) { st.ok++; if (z === tr.zone) st.zoneOk++; } else { st.wrong++; if (DBG && sys === 'new') { const f = T.pick(ax, ay, t); if (process.argv.includes('-dd')) { console.log('  cands', T.tracks.map(x => { const [dx, dy] = T.offset(x, t); return `${x.tid}/${x.pid} age ${t - x.tObs} u ${x.u.toFixed(0)} m ${(x.sh ? (globalThis.__hs(x.sh, ax - dx, ay - dy).m) : NaN).toFixed(2)}`; }).join(' | ')); console.log('  truth', world.filter(w => !w.hidden).map(w => `${w.p.id} H ${w.sh.H} x ${w.s.x.toFixed(0)} in ${inside(w.sh, ax, ay)}`).join(' | ')); }
 console.log('WRONG', name.slice(0, 20), 'seed', sd, 't', t, 'truth', tr.id, tr.zone, 'shot', to, f && f.t ? `tid ${f.t.tid} how ${f.t.how} m ${f.m.toFixed(2)} zone ${f.zone} mix ${[...f.t.mix.keys()]}` : 'boxflash'); } }
    }
  }
  return st;
}
const fmtP = (a, b) => b ? (100 * a / b).toFixed(1).padStart(5) + '%' : '   - ';
const SEEDS = +(process.argv[2] || 12), VERB = process.argv.includes('-v'), DBG = process.argv.includes('-d'), LOOK = !process.argv.includes('-nolook');
const tot = { old: {}, new: {} };
console.log(`seeds: ${SEEDS}, pose ${Math.round(1000 / POSE_MS)} fps, ${LAT} ms delay, clothing look-up ${LOOK ? 'on' : 'off'}\n`);
console.log('scenario'.padEnd(46) + ' | sys | shots | correct | WRONG | miss  | zone ok | phantom');
for (const [name, mk] of Object.entries(SC)) {
  for (const sys of ['old', 'new']) {
    const a = { shots: 0, ok: 0, wrong: 0, miss: 0, phantom: 0, air: 0, zoneOk: 0 };
    const why = {}; for (let s = 1; s <= SEEDS; s++) { const r = run(name, mk, s, sys); for (const k in a) a[k] += r[k]; for (const k in r.why) why[k] = (why[k] || 0) + r.why[k]; }
    for (const k in a) tot[sys][k] = (tot[sys][k] || 0) + a[k];
    console.log(`${name.padEnd(46)} | ${sys} | ${String(a.shots).padStart(5)} | ${fmtP(a.ok, a.shots)} | ${fmtP(a.wrong, a.shots)} | ${fmtP(a.miss, a.shots)} | ${fmtP(a.zoneOk, a.ok)} | ${fmtP(a.phantom, a.air)}` + (VERB && sys === 'new' ? '  miss: ' + JSON.stringify(why) : ''));
  }
}
for (const sys of ['old', 'new']) { const a = tot[sys]; console.log(`${'ALL'.padEnd(46)} | ${sys} | ${String(a.shots).padStart(5)} | ${fmtP(a.ok, a.shots)} | ${fmtP(a.wrong, a.shots)} | ${fmtP(a.miss, a.shots)} | ${fmtP(a.zoneOk, a.ok)} | ${fmtP(a.phantom, a.air)}`); }
