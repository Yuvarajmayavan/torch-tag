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

// AR (WebXR room tracking). The session drives the frames (renderer.setAnimationLoop), at the camera's rate: 30 Hz with
// ARCore on most phones. Nothing may be skipped there (a frame that isn't drawn leaves the robots behind the moving camera
// picture), so this clock does not pace; it keeps the game step even and adapts the drawn area instead:
// - dt = whole camera frames since the last drawn one (from the XR frame times, not from when our callback happened to run),
//   so robots move the same distance every frame and a late callback never makes them jump;
// - counts the camera frames we missed (shown by ?perf / the FPS counter);
// - scale: the share of the AR view's pixels to draw (WebXR viewport scaling). Missed frames for a second -> one step smaller;
//   steady for a while -> one step back up, with growing waits after a step that failed (no flip-flop).
// No allocations per frame.
export function createXrClock(o = {}) {
  const X = {
    hz: 30, vs: 1000 / 30, dt: 1 / 30, frames: 0, dropped: 0, worst: 0, scale: o.max || 1, max: o.max || 1, min: o.min || .6,
    adapt: o.adapt !== false, onScale: o.onScale || null, changes: 0, ms: 1000 / 30
  };
  const deltas = new Float64Array(32), sorted = new Float64Array(32);
  let di = 0, dn = 0, last = -1, wf = 0, wd = 0, okT = 0, holdUntil = 0, upAt = -1e9, upFrom = -1, hold = 6000, fails = 0;
  const RATES = [30, 36, 45, 48, 50, 60, 72, 90, 120];
  // camera rate = a low percentile of the frame gaps (a missed frame makes a longer gap, never a shorter one); only raised
  function estimate() {
    sorted.set(deltas); sorted.sort(); const m = sorted[8]; if (!(m > 5 && m < 40)) return;
    let hz = 1000 / m; for (const r of RATES) if (Math.abs(hz - r) < r * .06) { hz = r; break; }
    if (hz > X.hz + 2) { X.hz = hz; X.vs = 1000 / hz; }
  }
  function setScale(s, now) {
    s = Math.max(X.min, Math.min(X.max, +s.toFixed(3)));
    if (s !== X.scale) { X.scale = s; X.changes++; X.onScale && X.onScale(s); }
    holdUntil = now + 800; wf = wd = 0;
  }
  X.reset = now => { last = -1; wf = wd = 0; holdUntil = (now || 0) + 1500; };
  // ts: the XR frame time (setAnimationLoop's first argument); now: performance.now(). Returns dt in seconds.
  X.tick = (ts, now) => {
    if (last < 0 || !(ts > last)) { last = ts; X.dt = X.vs / 1000; return X.dt; }
    const el = ts - last; last = ts;
    if (el > 2 && el < 200) { deltas[di] = el; di = (di + 1) & 31; if (++dn >= 32 && (dn & 15) === 0) estimate(); }
    const n = Math.max(1, Math.round(el / X.vs)), miss = Math.min(n - 1, 30);
    X.frames++; X.dropped += miss; if (miss > X.worst) X.worst = miss; X.ms += (el - X.ms) * .1;
    X.dt = Math.min(n, Math.max(1, Math.floor(67 / X.vs))) * X.vs / 1000;   // at most ~1/15 s per step (tab switch, long stall)
    if (X.adapt && now > holdUntil) {
      wf += n; wd += miss;
      if (wf >= X.hz) {                              // one second of camera frames
        const r = wd / wf; wf = wd = 0;
        if (r > .12 && X.scale > X.min) {
          if (upFrom >= 0 && now - upAt < 6000) { fails++; hold = fails >= 2 ? Infinity : hold * 4; }   // the step up failed: wait longer (6 s, 24 s, never)
          upFrom = -1; okT = 0; setScale(X.scale * .87, now);
        } else if (r <= .02) {
          okT += 1000;
          if (X.scale < X.max && okT >= hold) { okT = 0; upFrom = 1; upAt = now; setScale(X.scale / .87, now); }
        } else okT = 0;
      }
    }
    return X.dt;
  };
  return X;
}
