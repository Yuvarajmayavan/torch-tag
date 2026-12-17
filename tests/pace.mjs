// Frame pacing / dynamic resolution checks with a simulated display and GPU (run: node tests/pace.mjs).
const { createPacer } = await import(process.argv[2] || '../js/pace.js');
let fails = 0; const ok = (c, m) => { if (!c) fails++; console.log(c ? 'ok  ' : 'FAIL', m); };
// display at `hz`; the GPU needs gpu(dpr) ms per drawn frame (a frame that isn't done waits for the next refresh)
function run({ hz, cap, dprMax, dprMin, gpu, secs = 120, noise = 0 }) {
  const vs = 1000 / hz; let t = 0, busyUntil = 0, dpr = dprMax, drawn = 0, dts = [], gaps = [], lastDraw = -1;
  const P = createPacer({ cap, dprMax, dprMin, onChange: d => { dpr = d; } });
  const trace = [];
  while (t < secs * 1000) {
    t += vs; if (t < busyUntil) continue;                     // the browser skips rAF while the last frame is still on the GPU
    if (P.tick(t + (Math.random() - .5) * noise)) {
      drawn++; busyUntil = t + gpu(dpr) - 1; dts.push(P.dt);
      if (lastDraw >= 0 && t > 20000) gaps.push(t - lastDraw); lastDraw = t;
      if (trace.length === 0 || trace[trace.length - 1][1] !== dpr || trace[trace.length - 1][2] !== Math.round(P.fps)) trace.push([Math.round(t / 100) / 10, dpr, Math.round(P.fps)]);
    }
  }
  const late = gaps.filter(g => g > P.div * vs * 1.45).length / gaps.length;
  return { P, fps: drawn / secs, late, changes: P.changes, trace, dtMax: Math.max(...dts) };
}
let r = run({ hz: 60, cap: 60, dprMax: 1.5, dprMin: .75, gpu: d => 6 * d * d });
ok(Math.abs(r.fps - 60) < 1 && r.P.dpr === 1.5 && r.changes === 0, `60 Hz, light load: ${r.fps.toFixed(1)} fps at dpr ${r.P.dpr}, ${r.changes} changes`);
r = run({ hz: 120, cap: 60, dprMax: 1.5, dprMin: .75, gpu: d => 3 * d * d });
ok(Math.abs(r.fps - 60) < 1 && r.P.div === 2, `120 Hz screen capped to an even 60: ${r.fps.toFixed(1)} fps (every ${r.P.div} refreshes)`);
r = run({ hz: 90, cap: 60, dprMax: 1.5, dprMin: .75, gpu: d => 5 * d * d });
ok(Math.abs(r.fps - 90) < 1.5, `90 Hz screen runs at 90 when it can: ${r.fps.toFixed(1)} fps`);
r = run({ hz: 60, cap: 30, dprMax: 1, dprMin: .75, gpu: d => 8 * d * d });
ok(Math.abs(r.fps - 30) < 1 && r.P.div === 2, `Battery saver: steady ${r.fps.toFixed(1)} fps`);
r = run({ hz: 120, cap: 30, dprMax: 1, dprMin: .75, gpu: d => 8 * d * d });
ok(Math.abs(r.fps - 30) < 1, `Battery saver on 120 Hz: ${r.fps.toFixed(1)} fps`);
// GPU too slow for full resolution: settles on a lower resolution, keeps 60, and stops changing
r = run({ hz: 60, cap: 60, dprMax: 1.5, dprMin: .75, gpu: d => 9.5 * d * d, secs: 180 });
ok(Math.abs(r.fps - 60) < 2 && r.P.dpr < 1.5 && r.late < .03, `heavy GPU: settles at dpr ${r.P.dpr} with ${r.fps.toFixed(1)} fps, late frames ${(r.late * 100).toFixed(1)}%, ${r.changes} changes`);
console.log('     trace (s, dpr, fps):', JSON.stringify(r.trace.slice(0, 12)));
ok(r.changes <= 8, 'no flip-flopping (' + r.changes + ' resolution changes in 3 min)');
// far too slow even at the lowest resolution: drops to a steady 30 instead of jumping between 40 and 60
r = run({ hz: 60, cap: 60, dprMax: 1.5, dprMin: .75, gpu: d => 40 * d * d, secs: 120 });
ok(Math.abs(r.fps - 30) < 2 && r.late < .05, `very slow phone: steady ${r.fps.toFixed(1)} fps, late ${(r.late * 100).toFixed(1)}%`);
// timestamps with jitter still give even dt
r = run({ hz: 60, cap: 60, dprMax: 1.5, dprMin: .75, gpu: d => 4, noise: 2 });
ok(Math.abs(r.dtMax - 1 / 60) < .0005, 'rAF timestamp noise -> even dt (max dt ' + (r.dtMax * 1000).toFixed(2) + ' ms)');
// a 400 ms stall: dt clamped
{ const P = createPacer({ cap: 60, dprMax: 1, dprMin: 1 }); let t = 0; for (let i = 0; i < 100; i++) P.tick(t += 1000 / 60); P.tick(t += 400); ok(P.dt <= .05, 'long stall -> dt clamped to ' + P.dt + ' s'); }
console.log(fails ? fails + ' FAILED' : 'all pacing tests passed');
