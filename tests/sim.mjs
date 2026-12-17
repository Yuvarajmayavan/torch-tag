// Synthetic test bench for multiplayer target identification (run: node tests/sim.mjs [seeds] [-v] [-d] [-s=name]).
// People move in front of a 1280x720 camera (strafing, crossing, turning around, hiding), a pose model adds noise,
// misses frames and mislabels hidden joints, results arrive 45 ms late. Each scenario has its light (indoor, day,
// bright sun, dark). Flash codes are decodable only while a phone is up, after the decoder's lock time for that
// light (measured by tests/flash.mjs). A shooter's crosshair follows a target and fires.
//   v6: js/trackcore.js before this change (tests/baseline_v6.mjs) with torso+legs colours learned by 3 phones.
//   v7: js/trackcore.js with the lobby scan looks (js/appear.js), depth order from feet, look naming.
// Reports per scenario: shots correct / WRONG player / missed, time to first lock, lock drops while visible.
import { VW, VH, setSeed, rnd, gauss, U, outfit, LIGHT, relOf, worldOf, poseDetect, featOf, sigV6, truthAt, phonePt } from './world.mjs';
import { Tracker as T7, hitShape as HS } from '../js/trackcore.js';
import { Tracker as T6, mergeSig as merge6 } from './baseline_v6.mjs';
import { buildLook, addLive, lookGap } from '../js/appear.js';

const LAT = 45;
// flash decoder: ms from the phone coming up until its code can be read, and the chance per pose step that it is read
// (tests/flash.mjs medians, 150 ms chips, 8 players; seen = this phone already read that player once and knows the delay).
// Note: the v6 decoder also makes wrong reads in tests/flash.mjs (5-37% of looks at a flash); they are NOT modelled here.
export const FLASH = {
  v6: { indoor: { id: 1260, p: .6 }, day: { id: 1440, p: .55 }, sun: { id: 1710, p: .25 }, dark: { id: 1260, p: .75 } },
  v7: { indoor: { id: 1620, seen: 900, p: .6 }, day: { id: 1800, seen: 1170, p: .55 }, sun: { id: 1800, seen: 2000, p: .2 }, dark: { id: 1440, seen: 1080, p: .75 } }
};

/* ---------- scenarios ---------- */
const P = (id, look, path) => ({ id, look, path });
const tri = (t, period) => { const f = (t / period) % 1; return f < .5 ? f * 4 - 1 : 3 - f * 4; };   // -1..1..-1
const turn = (t, period, off = 0) => ((t + off) % period) > period * .62;                            // faces away part of the time
const SC = {
  'solo strafe (fast, phone hidden after 3 s)': { light: 'indoor', mk: () => [P('A', outfit(), t => ({ x: 640 + 420 * tri(t, 2600), H: 380, face: .2, ph: t / 160, up: t < 3000 }))] },
  'two apart, wandering, turning around': { light: 'day', mk: () => [
    P('A', outfit(), t => ({ x: 400 + 120 * Math.sin(t / 900), H: 380, face: .1, ph: t / 200, up: (t % 6000) < 3000, back: turn(t, 5200) })),
    P('B', outfit(), t => ({ x: 880 + 120 * Math.sin(t / 1100 + 1), H: 360, face: .1, ph: t / 220, up: (t % 7000) > 3500, back: turn(t, 6100, 2000) }))] },
  'cross, different depth (phones hidden)': { light: 'indoor', mk: () => [
    P('A', outfit(), t => ({ x: 640 + 480 * tri(t, 5200), H: 470, face: .3, ph: t / 170, up: t < 3000 })),
    P('B', outfit(), t => ({ x: 640 - 480 * tri(t, 6100), H: 330, face: .3, ph: t / 190, up: t < 3000 }))] },
  'cross, same depth (phones hidden)': { light: 'indoor', mk: () => [
    P('A', outfit(), t => ({ x: 640 + 450 * tri(t, 5200), H: 385, face: .4, ph: t / 170, up: t < 3000 })),
    P('B', outfit(), t => ({ x: 640 - 450 * tri(t, 5800), H: 370, face: .4, ph: t / 190, up: t < 3000 }))] },
  'cross, same depth, SAME outfit': { light: 'indoor', mk: () => { const o = outfit(); return [
    P('A', o, t => ({ x: 640 + 450 * tri(t, 5200), H: 385, face: .4, ph: t / 170, up: t < 3000 })),
    P('B', { ...o }, t => ({ x: 640 - 450 * tri(t, 5800), H: 370, face: .4, ph: t / 190, up: t < 3000 }))]; } },
  'hide behind wall, other player steps out': { light: 'indoor', mk: () => [
    P('A', outfit(), t => ({ x: 520 + 60 * Math.sin(t / 700), H: 400, face: .1, ph: t / 200, up: t < 3000, hidden: (t % 5000) > 2600 && (t % 5000) < 2600 + 2200 })),
    P('B', outfit(), t => ({ x: 540 + 60 * Math.sin(t / 650), H: 405, face: .1, ph: t / 210, up: false, hidden: !((t % 5000) > 3000 && (t % 5000) < 4700) }))] },
  'group of 4, phones up 30%, turning': { light: 'day', mk: () => [0, 1, 2, 3].map(i => P('P' + i, outfit(), t => ({ x: 640 + 520 * Math.sin(t / (1700 + i * 370) + i * 1.7), H: 260 + i * 70 + 30 * Math.sin(t / 2300 + i), face: .5 + .5 * Math.sin(t / 1500 + i), ph: t / (170 + 20 * i), up: ((t + i * 1700) % 7000) < 2100, back: turn(t, 4000 + 600 * i, 900 * i) }))) },
  'runners crossing, in and out of view (sun)': { light: 'sun', mk: () => [0, 1, 2].map(i => P('R' + i, outfit(), t => { const x = -250 + ((t * (.55 + .12 * i) + i * 600) % 1800); return { x, H: 300 + 60 * i, face: .6, ph: t / 90, up: (t + i * 900) % 5000 < 1500, back: (t + i * 500) % 6000 > 4200, hidden: x < -120 || x > 1400 }; })) },
  'dark room, flash only (3 players)': { light: 'dark', mk: () => [0, 1, 2].map(i => P('D' + i, outfit(), t => ({ x: 640 + 420 * Math.sin(t / (1900 + 300 * i) + 2 * i), H: 300 + 50 * i, face: .3, ph: t / 200, up: (t + 1300 * i) % 5000 < 3000 }))) },
  'bright sun, 3 players turning': { light: 'sun', mk: () => [0, 1, 2].map(i => P('S' + i, outfit(), t => ({ x: 640 + 430 * Math.sin(t / (2100 + 400 * i) + 2.1 * i), H: 280 + 70 * i, face: .3 + .3 * Math.sin(t / 900 + i), ph: t / 180, up: (t + 1700 * i) % 6000 < 1800, back: turn(t, 4500 + 500 * i, 1500 * i) }))) }
};

/* ---------- lobby scan (v7) ---------- */
function lobbyScan(p, L) {
  const S = [];
  for (const back of [false, true]) for (let i = 0; i < 14; i++) {
    const st = { x: 640 + U(-60, 60), H: U(380, 440), face: U(0, .25), ph: i / 2, up: !back && rnd() < .6, back };
    const w = worldOf([{ ...p, path: () => st }], 0), d = poseDetect(w, { miss: 0 })[0]; if (d) S.push(featOf(d.l, w, L, 8));
  }
  return buildLook(S.filter(Boolean));
}

/* ---------- run one scenario ---------- */
function run(name, sc, sd, sys) {
  setSeed(sd * 7919 + name.length);
  const people = sc.mk(), lname = sc.light, dark = lname === 'dark', FL = FLASH[sys][lname];
  const L = LIGHT[lname](), L0 = { ...L };
  const T = sys === 'v7' ? new T7() : new T6();
  const POSE_MS = 1000 / (dark && sys === 'v7' ? +(process.env.DPOSE || 8) : 12);
  const st = { shots: 0, ok: 0, wrong: 0, miss: 0, phantom: 0, air: 0, zoneOk: 0, why: {}, lock: [], probes: 0, drops: 0, idOk: 0, idWrong: 0, idNone: 0 };
  if (sys === 'v7') {
    // everyone was scanned in the lobby (in the dark the lights were on for the scan)
    T.setGallery(people.map(p => ({ id: p.id, look: lobbyScan(p, LIGHT[dark ? 'indoor' : lname]()) })));
    if (ARGS.includes('-tw') && T.twin.size) console.log('TWINS', name.slice(0, 20), sd, [...T.twin], T.gallery.map((a, i) => T.gallery.slice(i + 1).map(b => lookGap(a.look, b.look).toFixed(2))).flat().join(' '));
  } else {
    // v6: colours learned by 3 other phones during earlier play (front view, this light)
    for (const p of people) for (let k = 0; k < 3; k++) { const s = { x: 640, H: 400, face: .1, ph: 0, up: false }, w = worldOf([{ ...p, path: () => s }], 0); p.sn = merge6(p.sn, sigV6(w[0], w, LIGHT[lname]())); }
  }
  const room = people.map(p => ({ id: p.id, sig: p.sn }));
  const pending = [], upSince = {}, epi = {}, seenF = new Set();
  let lastDets = [], aim = null, nextLook = 0, nextPose = 0, nextFire = 500, nextAim = 0, nextProbe = 0, nextLearn = 2000;
  const DUR = 26000;
  for (let t = 0; t < DUR; t += 5) {
    const world = worldOf(people, t);
    L.b = L0.b * (1 + .12 * Math.sin(t / 4100 + sd)); L.cast = L0.cast.map((c, k) => c * (1 + .05 * Math.sin(t / (2900 + 400 * k) + sd)));
    for (const w of world) { if (w.s.up && !w.hidden) upSince[w.p.id] ??= t; else delete upSince[w.p.id]; }
    if (t >= nextPose) {          // camera frame goes into the pose model
      nextPose += POSE_MS;
      pending.push({ at: t + LAT, tF: t, dets: poseDetect(world, dark ? { miss: .2, noise: 1.8 } : {}), snap: world, lt: { ...L, cast: L.cast.slice() } });
    }
    while (pending.length && pending[0].at <= t) {
      const r = pending.shift(), memo = new Map();
      if (sys === 'v7') {
        const sg = i => { if (!memo.has(i)) memo.set(i, featOf(r.dets[i].l, r.snap, r.lt, 8)); return memo.get(i); };
        lastDets = r.dets;
        T.update(r.dets.map(d => d.l), r.tF, VW, VH, sg, { rel: relOf(r.lt) });
        if (t >= nextLearn) {        // looks learned in play (flash-named bodies standing clear) join the room's looks
          nextLearn = t + 2000;
          for (const { id, F } of T.learned(t)) { const g = T.gallery.find(x => x.id === id); if (g) g.look = addLive(g.look, F.slice()); }
        }
      } else {
        const sg = i => { if (!memo.has(i)) memo.set(i, sigV6(r.dets[i].w, r.snap, r.lt)); return memo.get(i); };
        T.update(r.dets.map(d => d.l), r.tF, VW, VH, sg);
        if (t >= nextLook) { nextLook = t + 500; for (const x of T.tracks) if (x.tObs === r.tF && x.conf !== 'flash') T.look(x, sg(x.det), room, t); }
      }
      // flash codes decoded in the body regions
      for (const w of world) {
        if (w.hidden || upSince[w.p.id] == null || t - upSince[w.p.id] < (seenF.has(w.p.id) ? FL.seen ?? FL.id : FL.id) || rnd() > FL.p) continue;
        seenF.add(w.p.id);
        const ph = phonePt(w); if (truthAt(world, ph.x, ph.y)?.id !== w.p.id) continue;
        T.bindFlash(w.p.id, ph.x + U(-.06, .06) * w.sh.H, ph.y + U(-.06, .06) * w.sh.H, t, .8);
      }
    }
    // lock probes: every 50 ms, the middle of each visible chest (when nobody stands in front of it)
    if (t >= nextProbe) {
      nextProbe = t + 50;
      for (const w of world) {
        const e = epi[w.p.id] || (epi[w.p.id] = { vis: false, since: 0, locked: false, lastSeen: -1e9 });
        const cx = w.s.x, cy = (w.sh.P[11].y + w.sh.P[23].y) / 2, own = !w.hidden && cx > 40 && cx < VW - 40 && truthAt(world, cx, cy)?.id === w.p.id;
        if (!own) { if (e.vis && t - e.lastSeen > 300) e.vis = false; continue; }
        if (!e.vis) { e.vis = true; e.since = t; e.locked = false; }
        e.lastSeen = t;
        const f = T.pick(cx, cy, t), id = f && !f.amb && f.t.pid;
        if (id === w.p.id) { st.idOk++; if (!e.locked) { e.locked = true; st.lock.push(t - e.since); } }
        else if (id) { st.idWrong++; if (DBG) console.log('IDWRONG', sys, name.slice(0, 22), 'seed', sd, 't', t, 'truth', w.p.id, 'got', id, `tid ${f.t.tid} how ${f.t.how} conf ${f.t.conf} m ${f.m?.toFixed(2)} mix ${[...f.t.mix.keys()]} okT ${t - f.t.okT} tObs ${t - f.t.tObs} detTruth ${lastDets[f.t.det]?.w.p.id}`); } else st.idNone++;
        if (e.locked) { st.probes++; if (id !== w.p.id) st.drops++; }
      }
    }
    // shooter: crosshair follows a spot on the target's body (+ hand shake)
    if (t >= nextAim || !aim) {
      nextAim = t + U(900, 2200); const vis = world.filter(w => !w.hidden);
      if (vis.length) { const w = vis[Math.floor(rnd() * vis.length)], zr = rnd(); aim = { id: w.p.id, fy: zr < .2 ? U(.03, .11) : zr < .65 ? U(.2, .5) : U(.56, .95), fx: U(-.06, .06) }; }
    }
    const tw = world.find(w => w.p.id === aim?.id);
    if (!tw || tw.hidden) { aim = null; continue; }
    const H = tw.sh.H, top = tw.sh.P[0].y - .08 * H;
    const ax = tw.s.x + aim.fx * H * (aim.fy > .55 ? .6 : 1) + gauss() * .01 * H, ay = top + aim.fy * H + gauss() * .01 * H;
    // aim-box flash: one visible phone inside the 86 px box, readable after the lock time
    const box = 86 / 2, phones = world.filter(w => !w.hidden && upSince[w.p.id] != null && t - upSince[w.p.id] > (seenF.has(w.p.id) ? FL.seen ?? FL.id : FL.id)).filter(w => { const p = phonePt(w); return Math.abs(p.x - ax) < box && Math.abs(p.y - ay) < box && truthAt(world, p.x, p.y)?.id === w.p.id; });
    const boxId = phones.length === 1 ? phones[0].p.id : null;
    if (t >= nextFire) {
      nextFire = t + U(60, 180);
      let to = null, z = 'body';
      const f = T.pick(ax, ay, t);
      if (f && !f.amb && f.t.pid) { to = f.t.pid; z = f.zone; }
      else if ((!f || !f.amb) && boxId && T.flashOK(boxId, ax, ay, t, box)) to = boxId;
      const why = !f ? (T.tracks.some(x => T.fresh(x, t)) ? 'outside' : 'nobody') : f.amb ? 'ambiguous' : 'no name';
      const tr = truthAt(world, ax, ay);
      if (!tr) { st.air++; if (to) st.phantom++; continue; }
      st.shots++;
      if (!to) { st.miss++; st.why[why] = (st.why[why] || 0) + 1; } else if (to === tr.id) { st.ok++; if (z === tr.zone) st.zoneOk++; } else {
        st.wrong++;
        if (DBG && ARGS.includes('-dd')) { console.log('  cands', T.tracks.map(x => { const [dx, dy] = T.offset(x, t); return `${x.tid}/${x.pid} age ${t - x.tObs} u ${x.u.toFixed(0)} feet ${x.feet?.toFixed(0)} m ${(x.sh ? HS(x.sh, ax - dx, ay - dy).m : NaN).toFixed(2)} box ${x.pb.x0.toFixed(0)}-${x.pb.x1.toFixed(0)}`; }).join(' | ')); console.log('  truth', world.map(w => `${w.p.id} H ${w.sh.H.toFixed(0)} x ${w.s.x.toFixed(0)} hid ${w.hidden}`).join(' | '), 'aim', ax.toFixed(0), ay.toFixed(0)); }
        if (DBG) console.log('WRONG', sys, name.slice(0, 22), 'seed', sd, 't', t, 'truth', tr.id, tr.zone, 'shot', to, f && f.t ? `tid ${f.t.tid} how ${f.t.how} conf ${f.t.conf} m ${f.m?.toFixed(2)} zone ${f.zone} mix ${[...f.t.mix.keys()]}` : 'boxflash');
      }
    }
  }
  return st;
}
const fmtP = (a, b) => b ? (100 * a / b).toFixed(1).padStart(5) + '%' : '   - ';
const q = (a, f) => { if (!a.length) return NaN; const s = a.slice().sort((x, y) => x - y); return s[Math.floor((s.length - 1) * f)]; };
const ARGS = process.argv.slice(2), SEEDS = +(ARGS.find(a => /^\d+$/.test(a)) || 12), VERB = ARGS.includes('-v'), DBG = ARGS.includes('-d'), ONLY = ARGS.find(a => a.startsWith('-s='))?.slice(3);
const SYS = ARGS.includes('-7') ? ['v7'] : ['v6', 'v7'];
const tot = { v6: {}, v7: {} }, lk = { v6: [], v7: [] };
const line = (name, sys, a, locks) => `${name.padEnd(44)} | ${sys} | ${String(a.shots).padStart(5)} | ${fmtP(a.ok, a.shots)} | ${fmtP(a.wrong, a.shots)} | ${fmtP(a.miss, a.shots)} | ${String(q(locks, .5)).padStart(5)} / ${String(q(locks, .9)).padStart(5)} | ${fmtP(a.drops, a.probes)} | ${fmtP(a.idOk, a.idOk + a.idWrong + a.idNone)} ${fmtP(a.idWrong, a.idOk + a.idWrong + a.idNone)} | ${fmtP(a.phantom, a.air)}`;
console.log(`seeds: ${SEEDS}, pose 12 fps (dark: v7 8), ${LAT} ms delay, flash lock times from tests/flash.mjs\n`);
console.log('scenario'.padEnd(44) + ' | sys | shots | correct | WRONG | miss   | 1st lock ms   | lock   | identity at   | phantom');
console.log(''.padEnd(44) + ' |     |       |         |       |        | median / p90  | drops  | chest ok/WRONG |');
for (const [name, sc] of Object.entries(SC)) {
  if (ONLY && !name.includes(ONLY)) continue;
  for (const sys of SYS) {
    const a = { shots: 0, ok: 0, wrong: 0, miss: 0, phantom: 0, air: 0, zoneOk: 0, probes: 0, drops: 0, idOk: 0, idWrong: 0, idNone: 0 }, why = {}, locks = [];
    for (let s = 1; s <= SEEDS; s++) { const r = run(name, sc, s, sys); for (const k in a) a[k] += r[k]; for (const k in r.why) why[k] = (why[k] || 0) + r.why[k]; locks.push(...r.lock); }
    for (const k in a) tot[sys][k] = (tot[sys][k] || 0) + a[k]; lk[sys].push(...locks);
    console.log(line(name, sys, a, locks) + (VERB ? '  miss: ' + JSON.stringify(why) : ''));
  }
}
for (const sys of SYS) console.log(line('ALL', sys, tot[sys], lk[sys]));
