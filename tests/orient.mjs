import * as THREE from 'three';
const { eulerToQuat, toCamera, createOrient } = await import(process.argv[2] || '../js/orient.js');
globalThis.addEventListener = () => {}; globalThis.removeEventListener = () => {};
let fails = 0; const ok = (c, m) => { if (!c) fails++; console.log(c ? 'ok  ' : 'FAIL', m); };
// 1) same camera as three's DeviceOrientationControls for random poses and screen angles
const D = Math.PI / 180, q0 = new THREE.Quaternion(), q1 = new THREE.Quaternion(-Math.sqrt(.5), 0, 0, Math.sqrt(.5)), z = new THREE.Vector3(0, 0, 1);
let worst = 0;
for (let i = 0; i < 2000; i++) {
  const a = Math.random() * 360, b = Math.random() * 360 - 180, g = Math.random() * 180 - 90, so = [0, 90, -90, 180, 270][i % 5];
  const ref = new THREE.Quaternion().setFromEuler(new THREE.Euler(b * D, a * D, -g * D, 'YXZ')).multiply(q1).multiply(q0.setFromAxisAngle(z, -so * D));
  const o = toCamera(eulerToQuat(a, b, g, [0, 0, 0, 1]), so, [0, 0, 0, 1]);
  worst = Math.max(worst, 1 - Math.abs(ref.x * o[0] + ref.y * o[1] + ref.z * o[2] + ref.w * o[3]));
}
ok(worst < 1e-9, 'deviceorientation -> camera matches three.js DeviceOrientationControls (worst 1-|dot| ' + worst.toExponential(1) + ')');
// 2) landscape upright near gamma = +-90 (Euler flip): camera stays continuous
{ let prev = null, jump = 0;
  for (let k = 0; k <= 200; k++) { const tilt = 80 + k * .1;   // phone tipping through vertical in landscape
    // the same physical motion expressed in W3C Euler: past gamma 90 alpha/beta flip by 180
    let a = 30, b = 0, g = tilt; if (g >= 90) { g = tilt - 180; a += 180; b = 180; }
    const o = toCamera(eulerToQuat(a, b, g, [0, 0, 0, 1]), 90, [0, 0, 0, 1]); const v = new THREE.Vector3(0, 0, -1).applyQuaternion(new THREE.Quaternion(...o));
    if (prev) jump = Math.max(jump, v.angleTo(prev)); prev = v; }
  ok(jump < .01, 'no jump when gamma flips through 90 in landscape (max step ' + (jump / D).toFixed(3) + ' deg for 0.1 deg of motion)'); }
// 3) timing: readings at 60 Hz with random phase, frames at 60 Hz; a steady 90 deg/s turn should come out evenly
for (const LF of [null, 10, 17]) { const O = createOrient(); O.lagFixed = LF; const w = 90; let t = 0;
  const qa = [0, 0, 0, 1]; const steps = []; let prevYaw = null; const out = new THREE.Quaternion(); const fwd = new THREE.Vector3();
  let ev = 3.7;
  for (let f = 0; f < 240; f++) { t = f * 1000 / 60;
    while (ev <= t) { const jitterT = ev + (Math.random() - .5) * 3; eulerToQuat(w * ev / 1000, 80, 0, qa); O.__push(jitterT, ...qa); ev += 1000 / 60 * (Math.random() < .15 ? 2 : 1); }  // some readings arrive late / dropped
    O.get(t, 1 / 60, 0, out); fwd.set(0, 0, -1).applyQuaternion(out); const yaw = Math.atan2(-fwd.x, -fwd.z) / D;
    if (prevYaw != null && f > 30) steps.push(((yaw - prevYaw + 540) % 360) - 180); prevYaw = yaw;
    if (f === 200) { const truth = w * t / 1000 % 360; console.log('     lag vs truth at frame 200:', (((truth - yaw + 540) % 360) - 180).toFixed(2), 'deg'); }
  }
  const m = steps.reduce((a, b) => a + b) / steps.length, sd = Math.sqrt(steps.reduce((a, b) => a + (b - m) ** 2, 0) / steps.length);
  // naive "newest reading" for comparison
  const naive = []; { let ev2 = 3.7, last = 0, py = null; for (let f = 0; f < 240; f++) { const t2 = f * 1000 / 60; while (ev2 <= t2) { last = w * ev2 / 1000; ev2 += 1000 / 60 * (Math.random() < .15 ? 2 : 1); } if (py != null && f > 30) naive.push(last - py); py = last; } }
  const nm = naive.reduce((a, b) => a + b) / naive.length, nsd = Math.sqrt(naive.reduce((a, b) => a + (b - nm) ** 2, 0) / naive.length);
  ok(Math.abs(m - 1.5) < .05 && sd < .45, `lag ${LF}: even motion per frame: mean ${m.toFixed(3)} deg (1.5 ideal), jitter sd ${sd.toFixed(3)} deg  vs newest-reading ${nsd.toFixed(3)} deg`); }
// 4) holding still with sensor noise: filtered view shakes less than the raw readings
{ const O = createOrient(); const qa = [0, 0, 0, 1], out = new THREE.Quaternion(), f = new THREE.Vector3(); let rawSd = 0, filtSd = 0, n = 0;
  const g = () => (Math.random() - .5) * .3;  // +-0.15 deg noise
  const rq = [0, 0, 0, 1], rv = new THREE.Vector3();
  for (let k = 0; k < 600; k++) { const t = k * 1000 / 60; const ya = 20 + g(); eulerToQuat(ya, 80 + g(), g(), qa); O.__push(t - 2, ...qa); O.get(t, 1 / 60, 0, out); f.set(0, 0, -1).applyQuaternion(out); const y = Math.atan2(-f.x, -f.z) / D;
    toCamera(qa, 0, rq); rv.set(0, 0, -1).applyQuaternion(new THREE.Quaternion(...rq)); const yr = Math.atan2(-rv.x, -rv.z) / D;
    if (k > 60) { rawSd += (yr - 20) ** 2; filtSd += (y - 20) ** 2; n++; } }
  rawSd = Math.sqrt(rawSd / n); filtSd = Math.sqrt(filtSd / n);
  ok(filtSd < rawSd * .7, `still phone: raw noise ${rawSd.toFixed(3)} deg -> view ${filtSd.toFixed(3)} deg`); }
// 5) camera-delay matching: with 80 ms video latency the view shows the pose from 80 ms ago (minus the frame it takes to show)
{ const O = createOrient(); const qa = [0, 0, 0, 1], out = new THREE.Quaternion(), f = new THREE.Vector3();
  for (let i = 0; i < 200; i++) O.videoLatency(80);
  let y = 0; for (let k = 0; k < 120; k++) { const t = k * 1000 / 60; eulerToQuat(60 * t / 1000, 80, 0, qa); O.__push(t, ...qa); O.get(t, 1 / 60, 0, out); }
  f.set(0, 0, -1).applyQuaternion(out); y = Math.atan2(-f.x, -f.z) / D; const t = 119 * 1000 / 60, behind = (60 * t / 1000 - y) / 60 * 1000;
  ok(Math.abs(behind - (O.lag - 12)) < 6, `view held back ${behind.toFixed(1)} ms for ${O.lag.toFixed(0)} ms camera delay`); }
console.log(fails ? fails + ' FAILED' : 'all orientation tests passed');
