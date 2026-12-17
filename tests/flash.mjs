// Flash-code decoder bench: v6 detect (tests/baseline_detect_v6.mjs) vs v7 detect (js/detect.js).
// A phone's torch blinks its code with a real torch delay and jitter; the shooter's camera samples the brightest
// pixels of one cell at 30 (or 60) frames per second, with auto-exposure drift, the target moving (content jumps),
// noise and clipping. The flash comes into view at t = 0 after 2 s of plain background.
// Run: node tests/flash.mjs [trials] [-60]
import { detect as d7, SHIFT, chipOn } from '../js/detect.js';
import { detect as d6 } from './baseline_detect_v6.mjs';

let seed = 1;
const rnd = () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const gauss = () => { let u = 0, v = 0; while (!u) u = rnd(); while (!v) v = rnd(); return Math.sqrt(-2 * Math.log(u)) * Math.cos(2 * Math.PI * v); };
const U = (a, b) => a + (b - a) * rnd();

// brightest-pixel level after auto exposure (B), extra light from the torch in the cell (F), noise, drift, content jumps
const LIGHTS = {
  dark: { B: [6, 22], F: [110, 220], sd: 3.5, drift: .04, jump: .01, js: 8, expo: 33 },
  indoor: { B: [70, 140], F: [50, 120], sd: 3, drift: .06, jump: .03, js: 18, expo: 16 },
  day: { B: [130, 200], F: [25, 70], sd: 3, drift: .08, jump: .04, js: 22, expo: 8 },
  sun: { B: [185, 235], F: [12, 40], sd: 3.5, drift: .1, jump: .06, js: 26, expo: 3 }
};
const ARGS = process.argv.slice(2), TRIALS = +(ARGS.find(a => /^\d+$/.test(a)) || 300), FPS = ARGS.includes('-60') ? 60 : 30;
const WKC = {}; process.on('exit', () => { if (process.env.WK) console.log('wrong by window', WKC); });
const OPT = JSON.parse(process.env.FT || '{}'), CHIP = 150, PRE = 2000, RUN = 4000, CALL = 90;

function series(L, slot, flash, fps, dur, lagFix) {
  const b0 = U(...L.B), F = U(...L.F), lag = lagFix ?? U(40, 160), off = U(-20, 20), ph = U(0, 6.28), pd = U(1500, 4000);
  const toggles = new Map();   // per chip: actual switch delay (torch jitter)
  const on = t => { const k = Math.floor((t - lag) / CHIP); let j = toggles.get(k); if (j == null) { j = gauss() * 15; toggles.set(k, j); } return chipOn(t - lag - j + off, CHIP, SHIFT[slot]); };
  const ht = [], hv = []; let lvl = 0, t = -PRE;
  while (t < dur) {
    t += 1000 / fps + U(-4, 4);
    if (rnd() < L.jump) lvl += gauss() * L.js;
    lvl *= .995;
    const base = b0 * (1 + L.drift * Math.sin(t / pd + ph)) + lvl;
    let fr = 0; if (flash && t >= 0) { const st = 6; for (let k = 0; k < st; k++) fr += on(t - L.expo * k / st); fr /= st; }
    ht.push(t + gauss() * 4); hv.push(Math.max(0, Math.min(255, base + F * fr + gauss() * L.sd)));
  }
  return { ht, hv, lag };
}
function trial(det, L, nP, flash, memo, fps = FPS, lagFix, slotFix) {
  const slot = slotFix ?? Math.floor(rnd() * nP), cands = Array.from({ length: nP }, (_, i) => ({ id: 'P' + i, slot: i }));
  const dur = flash ? RUN : 10000, s = series(L, slot, flash, fps, dur, lagFix);
  let first = null, wrong = 0, calls = 0;
  for (let tc = 0; tc <= dur; tc += CALL) {
    let i1 = s.ht.length; while (i1 > 0 && s.ht[i1 - 1] > tc) i1--;
    const i0 = Math.max(0, s.ht.findIndex(x => x > tc - 4000));
    const r = det(s.ht.slice(i0, i1), s.hv.slice(i0, i1), tc, CHIP, cands, memo ? { memo, ...OPT } : { ...OPT }); calls++;
    if (!r.id) continue;
    if (r.id === 'P' + slot && flash && tc >= 0) { if (first == null) first = tc; }
    else { wrong++; if (process.env.WK) WKC[r.chips] = (WKC[r.chips] || 0) + 1; }
  }
  return { first, wrong, calls };
}
const q = (a, f) => { if (!a.length) return NaN; a = a.slice().sort((x, y) => x - y); return a[Math.min(a.length - 1, Math.floor(f * a.length))]; };
const pad = (s, n) => String(s).padStart(n);
console.log(`flash decoder bench, ${TRIALS} trials per row, camera ${FPS} fps, step ${CHIP} ms, reads every ${CALL} ms`);
console.log('light   players  decoder | lock median  p90 | locked<4s | wrong reads | no-flash false reads/min');
for (const [ln, L] of Object.entries(LIGHTS)) for (const nP of [2, 8]) for (const [dn, det, mem] of [['v6', d6, false], ['v7', d7, false], ['v7 seen', d7, true]]) {
  seed = 1000 + nP * 31 + ln.length;
  const lk = [], st = { wrong: 0, n: 0, nullW: 0, nullMin: 0 };
  for (let k = 0; k < TRIALS; k++) {
    let memo = null; const lag = U(40, 160), slot = Math.floor(rnd() * nP);
    if (mem) {   // this player was read once before (same phone, same delay): the decoder knows their delay
      memo = new Map(); trial(det, L, nP, true, memo, FPS, lag, slot);
      if (!memo.size) memo = null;
    }
    const r = trial(det, L, nP, true, memo, FPS, lag, slot); st.n++; if (r.first != null) lk.push(r.first); if (r.wrong) st.wrong++;
    if (k % 3 === 0) { const z = trial(det, L, nP, false, null); st.nullW += z.wrong; st.nullMin += 10 / 60; }
  }
  console.log(`${ln.padEnd(7)} ${pad(nP, 4)}     ${dn.padEnd(7)} | ${pad(Math.round(q(lk, .5)), 6)} ${pad(Math.round(q(lk, .9)), 6)} | ${pad((100 * lk.length / st.n).toFixed(0), 6)}%   | ${pad((100 * st.wrong / st.n).toFixed(1), 6)}%    | ${pad((st.nullW / st.nullMin).toFixed(2), 8)}`);
}
