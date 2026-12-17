// Clothing-colour recognition test (run: node tests/look.mjs).
// Room of 3-8 players. Each player's colours are learned by other phones (different light / white balance),
// then one phone sees a player with no flash and must name them, or refuse. Old v5 signature vs new.
import { histRGBA, makeSig, simSig, mergeSig } from '../js/trackcore.js';
import { oldHist, oldSim, oldMerge } from './baseline_v5.mjs';

let seed = 7;
const rnd = () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const gauss = () => { let u = 0, v = 0; while (!u) u = rnd(); while (!v) v = rnd(); return Math.sqrt(-2 * Math.log(u)) * Math.cos(2 * Math.PI * v); };
const U = (a, b) => a + (b - a) * rnd();
// shirts and trousers, including look-alikes (black vs navy, red vs maroon, two greys, two blues)
const PAL = [[200, 30, 40], [120, 25, 35], [30, 60, 170], [25, 35, 80], [40, 140, 60], [230, 230, 225], [25, 25, 30], [210, 170, 40], [120, 60, 150], [90, 90, 95], [150, 150, 155], [240, 120, 30], [40, 160, 170], [60, 110, 200], [200, 120, 150], [70, 50, 35]];
const PANTS = [[25, 25, 30], [40, 55, 90], [90, 90, 95], [150, 130, 100], [30, 40, 60]];
const light = () => ({ b: U(.55, 1.45), cast: [1 + U(-.15, .15), 1, 1 + U(-.15, .15)] });
function pix(col, L, occ, occCol) {
  const d = new Uint8ClampedArray(24 * 24 * 4);
  for (let i = 0; i < 576; i++) {
    let c = rnd() < occ ? occCol : col; if (rnd() < .08) c = [U(20, 230), U(20, 230), U(20, 230)];
    const sh = U(.75, 1.15); for (let k = 0; k < 3; k++) d[i * 4 + k] = c[k] * sh * L.b * L.cast[k] + gauss() * 6; d[i * 4 + 3] = 255;
  }
  return d;
}
function view(p, L, occ = 0, occP = null) {
  const wb = L.cast.map(c => (1 / c) * (1 + gauss() * .04)), lref = 110 * L.b * (1 + gauss() * .08);
  const t = pix(p.shirt, L, occ, occP ? occP.shirt : [0, 0, 0]), g = pix(p.pants, L, occ, occP ? occP.pants : [0, 0, 0]);
  return { neu: makeSig(histRGBA(t, wb, lref), rnd() < .8 ? histRGBA(g, wb, lref) : null), old: oldHist(t) };
}
const R = { old: { ok: 0, wrong: 0, none: 0 }, neu: { ok: 0, wrong: 0, none: 0 } };
for (let room = 0; room < 400; room++) {
  const n = 3 + Math.floor(rnd() * 6), ps = [];
  for (let i = 0; i < n; i++) ps.push({ id: i, shirt: PAL[Math.floor(rnd() * PAL.length)], pants: PANTS[Math.floor(rnd() * PANTS.length)] });
  // learned by other phones: 3 looks each, each phone with its own light
  for (const p of ps) for (let k = 0; k < 3; k++) { const v = view(p, light()); p.sn = mergeSig(p.sn, v.neu); p.so = oldMerge(p.so, v.old); }
  for (let q = 0; q < 20; q++) {
    const target = ps[Math.floor(rnd() * n)], L = light(), occ = rnd() < .3 ? U(.05, .3) : 0, occP = ps[Math.floor(rnd() * n)];
    const others = ps.map(p => ({ id: p.id, sn: p.sn, so: p.so }));
    // old: one look decides (>= .86 and .05 ahead of the next)
    { const v = view(target, L, occ, occP).old; let b = null, bv = 0, sc = 0; for (const o of others) { const s = oldSim(v, o.so); if (s > bv) { sc = bv; bv = s; b = o.id; } else if (s > sc) sc = s; }
      const r = bv >= .86 && bv - sc >= .05 ? b : null; R.old[r == null ? 'none' : r === target.id ? 'ok' : 'wrong']++; }
    // new: 3 looks in a row must agree (>= .89, .08 ahead)
    { let vote = null, n3 = 0; for (let k = 0; k < 3; k++) { const v = view(target, { b: L.b * U(.95, 1.05), cast: L.cast }, occ, occP).neu; let b = null, bv = 0, sc = 0; for (const o of others) { const s = simSig(v, o.sn); if (s > bv) { sc = bv; bv = s; b = o.id; } else if (s > sc) sc = s; }
        if (b != null && bv >= .89 && bv - sc >= .08) { if (vote === b) n3++; else { vote = b; n3 = 1; } } else { vote = null; n3 = 0; } }
      const r = n3 >= 3 ? vote : null; R.neu[r == null ? 'none' : r === target.id ? 'ok' : 'wrong']++; }
  }
}
for (const k of ['old', 'neu']) { const a = R[k], t = a.ok + a.wrong + a.none; console.log(`${k === 'old' ? 'v5 (torso hue, no light fix)' : 'new (torso+legs, light fix)'}: named right ${(100 * a.ok / t).toFixed(1)}%  WRONG ${(100 * a.wrong / t).toFixed(2)}%  refused ${(100 * a.none / t).toFixed(1)}%`); }
