// Flash-code tagging. Every player blinks the same 31-step code, each at its own time shift.
// The shooter's camera records brightness in the aim box (and in each body's hand/chest cells) and checks
// which player's expected pattern matches. If two players look alike, it locks nobody (no wrong hits).
//
// v7 decoder (same call as before, faster and steadier):
// - slow brightness drift (auto exposure, walking past a lamp) is removed with a straight-line fit in the window
// - frame-to-frame steps are matched too (each clipped), so one jump of the background can't fake a code
// - several window lengths end "now" (12, 8, 5 steps): a flash that just came into view is judged on its own
//   samples; 5-step windows only for players whose delay is already known (too few steps to also search it)
// - short windows need a stronger match; the winner must beat the runner-up by a likelihood ratio
// - once a player was read, their delay (torch + camera) is remembered and searched narrowly next time
export const SEQ = '1000010010110011111000110111010'.split('').map(Number);
export const N = SEQ.length;               // 31
export const SHIFT = [0, 4, 8, 12, 16, 20, 24, 28]; // up to 8 players (4v4)
export const chipOn = (t, chip, shift) => SEQ[((Math.floor(t / chip) + shift) % N + N) % N];

const WINS = [12, 8, 5];                   // window lengths in steps, longest first
// match needed for a window of k steps (short windows: more lags/players could fit noise by chance)
const thrOf = (k, base) => Math.min(.93, base + Math.max(0, 12 - k) * .035);
const yd = new Float64Array(512), dd = new Float64Array(512);   // detrended brightness, clipped step changes (reused)

// best delay for one player: level match (after level+slope removal) and step match (frame-to-frame changes,
// each clipped so one jump of the background counts like one flash edge). Score = the weaker of the two.
function fitBest(ht, i0, n, tm, st2, sy, sdd, chip, shift, L0, L1, step) {
  let best = -2, bl = L0, bc = 0, bdc = 0;
  for (let L = L0; L <= L1 + 1e-6; L += step) {
    let se = 0, set = 0, cov = 0, cd = 0, vd = 0, ep = chipOn(ht[i0] - L, chip, shift);
    for (let k = 0; k < n; k++) {
      const i = i0 + k, e = chipOn(ht[i] - L, chip, shift); se += e; set += e * (ht[i] - tm); cov += e * yd[k];
      if (k) { const de = e - ep; cd += de * dd[k]; vd += de * de; } ep = e;
    }
    const ve = se - se * se / n - (st2 > 0 ? set * set / st2 : 0);   // pattern variance left after level + slope
    if (ve < n * .06 || vd < 2) continue;    // pattern nearly flat in this window: says nothing
    const c = cov / Math.sqrt(ve * sy), c2 = cd / Math.sqrt(vd * sdd), s = Math.min(c, c2);
    if (s > best) { best = s; bl = L; bc = c; bdc = c2; }
  }
  return { c: best, l: bl, cl: bc, cd: bdc };
}

// ht/hv: time and brightness samples. cands: [{id, slot, lag?}] (slot = time shift index, lag = known delay ms).
// opt: win (ms, longest window), minSd, thr, margin, llr, lagMax, memo (Map id -> learned delay, updated on a read)
export function detect(ht, hv, tNow, chip, cands, opt = {}) {
  const minSd = opt.minSd ?? 5, thr = opt.thr ?? .5, margin = opt.margin ?? .1, memo = opt.memo || null;
  const lagMax = opt.lagMax ?? chip * 2, maxW = opt.win ? opt.win / chip : 12;
  let out = { id: null, sd: 0, score: 0, lag: 0, chips: 0, llr: 0 };
  if (!cands.length || ht.length < 8) return out;
  const wins = opt.wins || WINS;
  for (const K of wins) {
    if (K > maxW + .01 && K !== wins[wins.length - 1]) continue;
    let i0 = ht.length; while (i0 > 0 && ht[i0 - 1] >= tNow - K * chip) i0--;
    const n = Math.min(ht.length - i0, yd.length); i0 = ht.length - n;
    if (n < 8 || ht[ht.length - 1] - ht[i0] < (K - 1.2) * chip) continue;   // not enough history for this window
    // remove level and slope (exposure drift)
    let tm = 0, m = 0; for (let k = 0; k < n; k++) { tm += ht[i0 + k]; m += hv[i0 + k]; } tm /= n; m /= n;
    let st2 = 0, sty = 0, v = 0; for (let k = 0; k < n; k++) { const tt = ht[i0 + k] - tm, y = hv[i0 + k] - m; st2 += tt * tt; sty += tt * y; v += y * y; }
    const b = st2 > 0 ? sty / st2 : 0; let sy = 0;
    for (let k = 0; k < n; k++) { const y = hv[i0 + k] - m - b * (ht[i0 + k] - tm); yd[k] = y; sy += y * y; }
    // step changes, clipped at a robust edge size (big steps are flash edges or background jumps alike)
    let cap = 0; for (let k = 1; k < n; k++) { dd[k] = hv[i0 + k] - hv[i0 + k - 1]; cap = Math.max(cap, Math.abs(dd[k])); }
    cap = Math.max(cap * .45, minSd * 1.5); let sdd = 0;
    for (let k = 1; k < n; k++) { const d = Math.max(-cap, Math.min(cap, dd[k])); dd[k] = d; sdd += d * d; }
    if (!out.sd) out.sd = Math.sqrt(v / n);
    if (Math.sqrt(sy / n) < minSd) continue;
    let top = null, sec = 0;
    for (const c of cands) {
      const sh = SHIFT[c.slot]; if (sh == null) continue;
      const known = memo && memo.has(c.id) ? memo.get(c.id) : (Number.isFinite(c.lag) ? c.lag : null);
      if (K < (opt.kFree ?? 8) && known == null) continue;     // short windows: too few steps to also search the delay
      const L0 = known != null ? Math.max(0, known - chip * .35) : 0, L1 = known != null ? known + chip * .35 : lagMax;
      const r = fitBest(ht, i0, n, tm, st2, sy, sdd || 1, chip, sh, L0, L1, chip / (known != null ? 10 : 6)), c1 = r.c;
      if (!top || c1 > top.c) { if (top) sec = Math.max(sec, top.c); top = { id: c.id, c: c1, l: r.l }; } else sec = Math.max(sec, c1);
    }
    if (!top) continue;
    // evidence: frames inside one step share timing errors, so count at most ~2 independent samples per step
    const neff = Math.min(n, 2 * K), llr = neff / 2 * Math.log((1 - sec * sec) / Math.max(1e-4, 1 - top.c * top.c));
    if (top.c > out.score) Object.assign(out, { score: top.c, lag: top.l, chips: K, llr });
    if (top.c >= thrOf(K, thr) && top.c - sec >= margin + (K < 8 ? .06 : 0) && llr >= (opt.llr ?? 5.5)) {
      out = { id: top.id, sd: out.sd, score: top.c, lag: top.l, chips: K, llr };
      if (memo) { const o = memo.get(top.id); memo.set(top.id, o == null ? top.l : o * .7 + top.l * .3); }
      return out;
    }
  }
  return out;
}
