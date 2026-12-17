// v6 flash decoder (before v7), kept for tests/flash.mjs comparisons.
// Flash-code tagging. Every player blinks the same 31-step code, each at its own time shift.
// The shooter's camera records brightness in the aim box and checks which player's
// expected pattern matches. If two players look alike, it locks nobody (no wrong hits).
export const SEQ = '1000010010110011111000110111010'.split('').map(Number);
export const N = SEQ.length;               // 31
export const SHIFT = [0, 4, 8, 12, 16, 20, 24, 28]; // up to 8 players (4v4)
export const chipOn = (t, chip, shift) => SEQ[((Math.floor(t / chip) + shift) % N + N) % N];

function corrBest(ht, hv, i0, chip, shift, lagMax, lagStep) {
  const n = hv.length - i0; if (n < 10) return { c: -1, l: 0 };
  let mv = 0; for (let i = i0; i < hv.length; i++) mv += hv[i]; mv /= n;
  let sv = 0; for (let i = i0; i < hv.length; i++) sv += (hv[i] - mv) ** 2;
  if (sv <= 0) return { c: -1, l: 0 };
  let best = -1, bl = 0;
  for (let L = 0; L <= lagMax; L += lagStep) {
    let se = 0; for (let i = i0; i < hv.length; i++) se += chipOn(ht[i] - L, chip, shift);
    const me = se / n; let cov = 0, ve = 0;
    for (let i = i0; i < hv.length; i++) { const e = chipOn(ht[i] - L, chip, shift) - me; cov += e * (hv[i] - mv); ve += e * e; }
    if (ve <= 0) continue; const c = cov / Math.sqrt(ve * sv);
    if (c > best) { best = c; bl = L; }
  }
  return { c: best, l: bl };
}

// ht/hv: time and brightness samples. cands: [{id, slot}]
export function detect(ht, hv, tNow, chip, cands, opt = {}) {
  const W = opt.win || chip * 12, minSd = opt.minSd ?? 5, thr = opt.thr ?? 0.62, margin = opt.margin ?? 0.18;
  let i0 = 0; while (i0 < ht.length && ht[i0] < tNow - W) i0++;
  const n = hv.length - i0; if (n < 12) return { id: null, sd: 0, score: 0 };
  let m = 0; for (let i = i0; i < hv.length; i++) m += hv[i]; m /= n;
  let v = 0; for (let i = i0; i < hv.length; i++) v += (hv[i] - m) ** 2; const sd = Math.sqrt(v / n);
  if (sd < minSd || !cands.length) return { id: null, sd, score: 0 };
  const lagMax = opt.lagMax ?? chip * 2.6, lagStep = chip / 6;
  const res = cands.map(c => ({ id: c.id, ...corrBest(ht, hv, i0, chip, SHIFT[c.slot], lagMax, lagStep) })).sort((a, b) => b.c - a.c);
  const top = res[0], sec = res[1] ? res[1].c : 0;
  const ok = top.c >= thr && (top.c - Math.max(0, sec)) >= margin;
  return { id: ok ? top.id : null, sd, score: top.c, lag: top.l };
}
