// AR frame clock checks (run: node tests/xrclock.mjs). Simulates an ARCore session: camera frames at 30 Hz (or 60), a GPU
// whose frame cost depends on the share of the AR view drawn, callbacks that run late by a random amount.
const { createXrClock } = await import(process.argv[2] || '../js/pace.js');
let fails = 0; const ok = (c, m) => { if (!c) fails++; console.log(c ? 'ok  ' : 'FAIL', m); };

// cost(scale) = ms of GPU+CPU work per frame; a frame that isn't done by the next camera frame makes the session skip that one
function run({ hz = 30, cost, secs = 60, late = 6, min = .6 }) {
  const vs = 1000 / hz; let t = 0, busy = 0, steps = [], drawn = 0, sim = 0, real = 0, trace = [];
  const X = createXrClock({ min, max: 1 });
  while (t < secs * 1000) {
    t += vs; if (t < busy) continue;                  // still working on the last frame: this camera frame is missed
    const now = t + Math.random() * late;             // our callback runs a little after the frame time, by a varying amount
    const dt = X.tick(t, now); drawn++;
    if (t > 1000) { steps.push(dt); sim += dt; }
    busy = t + cost(X.scale);
    if (!trace.length || trace[trace.length - 1][1] !== X.scale) trace.push([+(t / 1000).toFixed(1), X.scale]);
  }
  real = secs - 1 - (secs * 1000 - t) / 1000;
  const even = steps.every(d => Math.abs(d * 1000 / vs - Math.round(d * 1000 / vs)) < 1e-6);
  return { X, fps: drawn / secs, even, sim, steps, trace };
}
// 1) light load: 30 of 30, every step exactly one camera frame though callbacks run 0-6 ms late, no scale change
let r = run({ cost: () => 18 });
ok(Math.abs(r.fps - 30) < .2 && r.even && r.steps.every(d => Math.abs(d - 1 / 30) < 1e-9) && r.X.scale === 1 && r.X.dropped === 0,
  `30 Hz camera, light load: ${r.fps.toFixed(1)} fps, every step exactly 1/30 s (callbacks up to 6 ms late), view 100%, ${r.X.dropped} missed`);
// 2) GPU too slow at full view (40 ms) but fine at a smaller one: the clock lowers the view until no frames are missed, then stays
r = run({ cost: s => 14 + 26 * s * s, secs: 90 });
const tail = r.trace[r.trace.length - 1];
ok(r.X.scale < 1 && 14 + 26 * r.X.scale * r.X.scale < 33.3 && r.X.changes <= 6, `slow GPU: view settles at ${Math.round(r.X.scale * 100)}% (frame ${(14 + 26 * r.X.scale ** 2).toFixed(1)} ms < 33 ms) after ${r.X.changes} changes; trace ${JSON.stringify(r.trace)}`);
const after = run({ cost: s => 14 + 26 * s * s, secs: 90 });
ok(after.even, `slow GPU: every game step is a whole number of camera frames (no uneven jumps), ${after.X.dropped} frames missed in total`);
// 3) never better than 15: steps are 2 camera frames, even (no 15/30 alternation in the game step), scale at the floor
r = run({ cost: () => 45 });
ok(Math.abs(r.fps - 15) < .5 && r.even && r.steps.every(d => Math.abs(d - 2 / 30) < 1e-9) && r.X.scale === .6, `hopeless GPU: steady ${r.fps.toFixed(1)} fps, every step 2/30 s, view at the ${Math.round(r.X.scale * 100)}% floor`);
// 4) game time == real time (no slow motion / speed-up), also with missed frames
ok(Math.abs(r.sim - (r.steps.length * 2 / 30)) < 1e-6 && Math.abs(after.sim - 89) < .25, `game clock keeps real time with missed frames (${after.sim.toFixed(2)} s simulated in 89 s)`);
// 5) a 60 Hz AR camera is detected (only ever raised from 30)
r = run({ hz: 60, cost: () => 9 });
ok(r.X.hz === 60 && r.steps.slice(60).every(d => Math.abs(d - 1 / 60) < 1e-9), `60 Hz AR camera detected: steps of 1/60 s`);
// 6) a long stall is clamped (~1/15 s), so nothing teleports
const X = createXrClock(); X.tick(0, 0); X.tick(33.3, 34); const big = X.tick(533.3, 534);
ok(big <= .0671 && X.dropped >= 14, `half-second stall: one step of ${big.toFixed(3)} s, ${X.dropped} camera frames counted as missed`);
console.log(fails ? `${fails} FAILED` : 'all passed');
process.exit(fails ? 1 : 0);
