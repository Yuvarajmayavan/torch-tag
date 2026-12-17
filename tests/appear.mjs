// Lobby-scan appearance recognition bench (run: node tests/appear.mjs [rooms]).
// Rooms of 3-8 players (some dressed alike), each scanned in the lobby (front + back) by another phone, then seen
// during play in different light, poses, distances, facing either way, sometimes partly hidden, plus strangers.
// Compares v6 (torso + legs colours learned by 3 phones, 3 agreeing looks) with v7 (7 parts + texture + proportions,
// nearest prototype, open-set posterior), 1 frame and 3 frames.
import { setSeed, rnd, U, gauss, outfit, LIGHT, worldOf, poseDetect, featOf, sigV6, VW } from './world.mjs';
import { buildLook, classify, F_VIEW, partD2 } from '../js/appear.js';
import { simSig, mergeSig } from './baseline_v6.mjs';
import { ACC, ACC3, MULTI } from '../js/trackcore.js';

const ROOMS = +(process.argv[2] || 120), TW = 8, VERB = process.argv.includes('-v'), DBG = process.argv.includes('-d');
setSeed(11);
const person = (id, look, st) => ({ id, look, path: () => st });
function scan(p, L) {           // lobby scan: ~2 s front, ~2 s back, alone in view, 3 m away
  const S = [];
  for (const back of [false, true]) for (let i = 0; i < 14; i++) {
    const st = { x: 640 + U(-60, 60), H: U(380, 440), face: U(0, .25), ph: i / 2, up: !back && rnd() < .5, back };
    const pp = person(p.id, p.look, st), w = worldOf([pp], 0), d = poseDetect(w, { miss: 0 })[0]; if (!d) continue;
    S.push(featOf(d.l, w, L, TW));
  }
  return buildLook(S.filter(Boolean));
}
const R = {}, C = {}, rooms2 = new Set(), add = (k, key, cat) => { for (const [M, kk] of [[R, k], [C, k.split(' · ')[0] + ' · ' + cat]]) { M[kk] ??= { ok: 0, wrong: 0, none: 0, n: 0 }; M[kk][key]++; M[kk].n++; } };
for (let room = 0; room < ROOMS; room++) {
  const n = 3 + Math.floor(rnd() * 6), ps = [];
  for (let i = 0; i < n; i++) ps.push({ id: 'P' + i, look: outfit() });
  if (rnd() < .4) { rooms2.add(room); const a = ps[0].look, b = ps[1].look; Object.assign(b, { shirtF: a.shirtF, shirtB: a.shirtB, pants: a.pants, print: null }); a.print = null; }   // two dressed alike
  const lobby = LIGHT.indoor();
  const gal = ps.map(p => ({ id: p.id, look: scan(p, { ...lobby, cast: lobby.cast.map(c => c * (1 + gauss() * .04)) }) }));
  // v6: clothes learned during play by 3 phones (front view)
  for (const p of ps) for (let k = 0; k < 3; k++) { const L = LIGHT.indoor(), st = { x: 640, H: 400, face: .1, ph: 0, up: false }, w = worldOf([person(p.id, p.look, st)], 0); p.v6 = mergeSig(p.v6, sigV6(w[0], w, L)); }
  for (let q = 0; q < 24; q++) {
    const stranger = rnd() < .12, tgt = stranger ? { id: 'X', look: outfit() } : ps[Math.floor(rnd() * n)];
    // a stranger does not wear exactly the same shirt and trousers as a player (that case cannot be told apart by looks)
    while (stranger && ps.some(p => [p.look.shirtF, p.look.shirtB].some(c => c === tgt.look.shirtF || c === tgt.look.shirtB) && p.look.pants === tgt.look.pants)) tgt.look = outfit();
    const lname = ['indoor', 'day', 'sun', 'dusk', 'dark'][Math.floor(rnd() * 5)], L = LIGHT[lname]();
    const back = rnd() < .35, base = { x: U(350, 930), H: U(200, 520), face: U(0, .9), ph: U(0, 6), up: rnd() < .4, back };
    const occl = rnd() < .25 ? ps[Math.floor(rnd() * n)] : null, alike = rooms2.has(room) && (tgt === ps[0] || tgt === ps[1]);
    const cat = stranger ? 'stranger (must refuse)' : occl && occl !== tgt ? 'partly hidden' : alike ? 'dressed alike' : 'clear view';
    let vote = null, votes = 0, v6vote = null, v6n = 0, acc = null;
    const ll = new Map(); let nf = 0;
    for (let f = 0; f < 3; f++) {
      const st = { ...base, x: base.x + f * 8, ph: base.ph + f * .4 }, people = [person(tgt.id, tgt.look, st)];
      if (occl && occl !== tgt) people.push(person(occl.id, occl.look, { x: st.x + st.H * U(.12, .25) * (rnd() < .5 ? -1 : 1), H: st.H * 1.25, face: .3, ph: 1, up: false }));
      const w = worldOf(people, 0), det = poseDetect(w, { miss: 0, noise: lname === 'dark' ? 2 : 1 }).find(d => d.w.p.id === tgt.id);
      if (!det) continue;
      // in the real tracker, parts covered by a closer body are dropped; here the occluder is rendered over them
      const F = featOf(det.l, w, L, TW, det.w);
      const r = F ? classify(F, gal) : { id: null, post: 0 };
      if (DBG && f === 0 && cat === 'clear view' && ['indoor', 'day', 'sun'].includes(lname) && !(r.id && r.post >= ACC)) console.log('REF', tgt.id, r.id, r.post?.toFixed(3), 'p2', r.p2?.toFixed(3), r.second, 'pu', r.pu?.toFixed(3), 'w', r.w?.toFixed(2), 'back', back, 'H', base.H | 0, 'occl', !!occl, 'n', n, 'F', !!F, 'face', base.face.toFixed(2), 'up', base.up, 'view', F && F[F_VIEW], F && gal.find(g => g.id === tgt.id).look.p.map(p => p[F_VIEW] + ':' + [0, 1, 2, 3, 4, 5, 6].map(k => partD2(F, p, k).toFixed(0)).join('/')).join(' '));
      if (f === 0) add('v7 1 frame · ' + lname, r.id && r.post >= ACC ? (r.id === tgt.id ? 'ok' : 'wrong') : 'none', cat);
      // accumulate log-likelihoods over frames (decayed, as the tracker does)
      if (F && r.ll.size) { nf++; for (const [id, l] of r.ll) ll.set(id, (ll.get(id) || 0) + l); }
      if (VERB && r.id && r.post >= ACC && r.id !== tgt.id) console.log('WRONG', cat, lname, tgt.id, '->', r.id, r.post.toFixed(3), 'p2', r.p2.toFixed(3), 'pu', r.pu.toFixed(3), 'back', back, 'H', base.H | 0, 'occl', !!occl);
      // v6: one look per frame, 3 agreeing needed
      const s6 = sigV6(w.find(x => x.p.id === tgt.id), w, L); let b = null, bv = 0, sc = 0;
      for (const p of ps) { const v = simSig(s6, p.v6); if (v > bv) { sc = bv; bv = v; b = p.id; } else if (v > sc) sc = v; }
      if (b && bv >= .89 && bv - sc >= .08) { if (v6vote === b) v6n++; else { v6vote = b; v6n = 1; } } else { v6vote = null; v6n = 0; }
    }
    if (ll.size) {
      for (const [id, l] of ll) ll.set(id, l * MULTI / nf);
      let mx = -Infinity; for (const l of ll.values()) mx = Math.max(mx, l);
      let z = 0, best = null, bl = -Infinity; for (const [id, l] of ll) { z += Math.exp(l - mx); if (id && l > bl) { bl = l; best = id; } }
      const post = Math.exp(bl - mx) / z; acc = post >= ACC3 ? best : null;
    }
    add('v7 3 frames · ' + lname, acc ? (acc === tgt.id ? 'ok' : 'wrong') : 'none', cat);
    if (VERB && acc && acc !== tgt.id) console.log('WRONG3', lname, tgt.id, '->', acc, 'back', back, 'H', base.H | 0, 'occl', !!occl);
    add('v6 3 frames · ' + lname, v6n >= 3 ? (v6vote === tgt.id ? 'ok' : 'wrong') : 'none', cat);
  }
}
const pc = (a, b) => (100 * a / b).toFixed(1).padStart(5) + '%';
console.log(`rooms: ${ROOMS}, queries per room 24 (12% strangers, not dressed exactly like a player), 25% partly hidden, 40% of rooms have two players dressed alike\n`);
console.log('system · light'.padEnd(26) + ' | named right | WRONG  | refused');
const tot = {};
for (const k of Object.keys(R).sort()) { const a = R[k]; console.log(`${k.padEnd(26)} |   ${pc(a.ok, a.n)}    | ${pc(a.wrong, a.n)} | ${pc(a.none, a.n)}`); const s = k.split(' · ')[0]; tot[s] ??= { ok: 0, wrong: 0, none: 0, n: 0 }; for (const x in a) tot[s][x] += a[x]; }
console.log('');
for (const k of Object.keys(C).sort()) { const a = C[k]; console.log(`${k.padEnd(36)} |   ${pc(a.ok, a.n)}    | ${pc(a.wrong, a.n)} | ${pc(a.none, a.n)}`); }
for (const s in tot) { const a = tot[s]; console.log(`${(s + ' · ALL').padEnd(26)} |   ${pc(a.ok, a.n)}    | ${pc(a.wrong, a.n)} | ${pc(a.none, a.n)}`); }
