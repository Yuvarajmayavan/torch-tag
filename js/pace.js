// Frame pacing + dynamic resolution for the solo renderer.
// - Measures the display's refresh rate and draws on every Nth refresh, so frames come out evenly
//   (60 on 60/120 Hz screens, 90 on 90 Hz, 30 in Battery saver) instead of jumping between rates.
// - Watches for missed frames. When the phone can't keep up it lowers the render resolution step by step,
//   then (last resort) the frame rate; when it has been steady for a while it tries one step back up.
//   A step that failed is retried later and later (back-off), so the quality never flip-flops.
// - dt is the time since the last drawn frame, snapped to the frame interval when close (timestamp noise),
//   and clamped so one long frame (GC, tab switch) can't teleport anything.
// No allocations per frame.

export function createPacer(o) {
  const P = {
    cap: o.cap || 60, minFps: o.minFps || 30, adapt: o.adapt !== false, onChange: o.onChange || null,
    vs: 1000 / 60, hz: 60, div: 1, dt: 1 / 60, fps: 60, dpr: o.dprMax, level: 0,
    misses: 0, frames: 0, work: 0, drawn: 0, changes: 0
  };
  // quality ladder, best first: resolution steps at full frame rate, then lower frame rates at the lowest resolution
  const ladder = [];
  function build() {
    ladder.length = 0;
    const steps = [];
    for (let d = o.dprMax; d > o.dprMin + .01; d *= .85) steps.push(+d.toFixed(3));
    steps.push(o.dprMin);
    for (const d of steps) ladder.push({ dpr: d, drop: 0, hold: 3000 });
    for (let k = 1; k <= 3; k++) ladder.push({ dpr: o.dprMin, drop: k, hold: 3000 });
  }
  build();
  P.div = divisor(); P.fps = P.hz / P.div;
  const deltas = new Float64Array(32); let di = 0, dn = 0, lastRaf = -1, last = -1, holdUntil = 0, wf = 0, wm = 0, okWindows = 0, upAt = -1e9, upFrom = -1;
  const sorted = new Float64Array(32);
  // refresh rate = median rAF interval. Only ever raised: while the GPU is behind, Chrome fires rAF every 2nd or 3rd
  // refresh, which must read as "missed frames", not as a slower screen.
  const RATES = [30, 45, 48, 50, 60, 72, 75, 90, 100, 120, 144, 165];
  function estimate() {
    sorted.set(deltas); sorted.sort(); const m = sorted[16]; if (!(m > 4 && m < 70)) return false;
    let hz = 1000 / m; for (const r of RATES) if (Math.abs(hz - r) < r * .04) { hz = r; break; }
    if (hz > P.hz + 2) { P.hz = hz; P.vs = 1000 / hz; return true; }
    return false;
  }
  function divisor() {
    const L = ladder[P.level], base = Math.max(1, Math.floor(P.hz / P.cap + .4));
    let d = base + L.drop; while (d > base && P.hz / d < P.minFps - 1) d--;
    return d;
  }
  function apply(now) {
    const L = ladder[P.level]; P.div = divisor(); P.fps = P.hz / P.div;
    if (L.dpr !== P.dpr) { P.dpr = L.dpr; P.changes++; P.onChange && P.onChange(P.dpr); }
    holdUntil = now + 600; wf = wm = 0;
  }
  P.reset = now => { last = -1; lastRaf = -1; holdUntil = now + 1500; wf = wm = 0; };
  // call on every requestAnimationFrame with its timestamp; true = draw this one
  P.tick = ts => {
    if (lastRaf >= 0) { const d = ts - lastRaf; if (d > 2 && d < 80) { deltas[di] = d; di = (di + 1) & 31; if (++dn % 32 === 0 && estimate()) { P.div = divisor(); P.fps = P.hz / P.div; } } }
    lastRaf = ts;
    if (last < 0) { last = ts; P.dt = 1 / Math.min(P.cap, P.hz); return true; }
    const want = P.div * P.vs, el = ts - last;
    if (el < want - P.vs * .5) return false;
    // even dt: within 25% of the interval -> exactly the interval
    const ms = Math.abs(el - want) < want * .25 ? want : el;
    P.dt = Math.min(ms, 50) / 1000;   // never more than 1/20 s per step
    last = ts; P.drawn++;
    if (P.adapt && ts > holdUntil) {
      wf++; if (el > want * 1.45) wm++;
      const probing = upFrom >= 0 && ts - upAt < 8000, win = probing ? 20 : 45;
      if (wf >= win) {
        const r = wm / wf; wf = wm = 0;
        if (r > .1 && P.level < ladder.length - 1) {          // falling behind: one step down
          if (probing && P.level === upFrom) { const L = ladder[P.level]; L.fails = (L.fails || 0) + 1; L.hold = L.fails >= 3 ? Infinity : L.hold * 3; }
          P.level++; upFrom = -1; okWindows = 0; apply(ts);
        } else if (r <= .025) {
          okWindows++;
          const up = ladder[P.level - 1];
          if (up && okWindows * win * want >= up.hold) { P.level--; upFrom = P.level; upAt = ts; okWindows = 0; apply(ts); }
        } else okWindows = 0;
      }
    }
    return true;
  };
  P.setLevel = (lv, now) => { P.level = Math.max(0, Math.min(ladder.length - 1, lv)); apply(now || 0); };
  P.ladder = ladder;
  return P;
}
