// Phone orientation for the solo AR view: low-latency, jitter-free, and kept in step with the camera picture.
// - Source: RelativeOrientationSensor (quaternion, real sensor timestamps, no Euler gimbal flips) when it works and
//   agrees with deviceorientation; otherwise deviceorientation (alpha/beta/gamma composed straight to a quaternion).
// - Every reading goes into a short timestamped history. Each frame asks for the pose at one moment in time:
//   between readings it interpolates (slerp), past the newest it predicts a few ms ahead from the turn rate,
//   so the view moves evenly even though sensor events and frames don't line up.
// - The moment asked for can be held back by the camera's own delay (from requestVideoFrameCallback), so the robots
//   move with the room in the video instead of running ahead of it when you turn.
// - A light adaptive filter (strong when still, almost none when turning) removes sensor noise without lag.
// No allocations per frame.

const D = Math.PI / 180, N = 48;
// quaternion helpers on plain arrays / offsets (x, y, z, w)
function mul(ax, ay, az, aw, bx, by, bz, bw, o) {
  o[0] = ax * bw + aw * bx + ay * bz - az * by; o[1] = ay * bw + aw * by + az * bx - ax * bz;
  o[2] = az * bw + aw * bz + ax * by - ay * bx; o[3] = aw * bw - ax * bx - ay * by - az * bz; return o;
}
function norm(q) { const l = Math.hypot(q[0], q[1], q[2], q[3]) || 1; q[0] /= l; q[1] /= l; q[2] /= l; q[3] /= l; return q; }
// spherical interpolation a -> b by t, written to o (shortest path)
export function slerp(a, b, t, o) {
  let bx = b[0], by = b[1], bz = b[2], bw = b[3], c = a[0] * bx + a[1] * by + a[2] * bz + a[3] * bw;
  if (c < 0) { c = -c; bx = -bx; by = -by; bz = -bz; bw = -bw; }
  let k0, k1;
  if (c > .9995) { k0 = 1 - t; k1 = t; }
  else { const th = Math.acos(c), s = Math.sin(th); k0 = Math.sin((1 - t) * th) / s; k1 = Math.sin(t * th) / s; }
  o[0] = a[0] * k0 + bx * k1; o[1] = a[1] * k0 + by * k1; o[2] = a[2] * k0 + bz * k1; o[3] = a[3] * k0 + bw * k1;
  return norm(o);
}
const angle = (a, b) => 2 * Math.acos(Math.min(1, Math.abs(a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3])));
// W3C deviceorientation: device -> earth (Z up) rotation R = Rz(alpha) Rx(beta) Ry(gamma)
export function eulerToQuat(alpha, beta, gamma, o) {
  const a = alpha * D / 2, b = beta * D / 2, g = gamma * D / 2;
  const ca = Math.cos(a), sa = Math.sin(a), cb = Math.cos(b), sb = Math.sin(b), cg = Math.cos(g), sg = Math.sin(g);
  mul(0, 0, sa, ca, sb, 0, 0, cb, o);            // Rz * Rx
  return mul(o[0], o[1], o[2], o[3], 0, sg, 0, cg, o);
}
// device->earth (Z up) to a three.js camera quaternion (Y up, looking down -Z) for a screen rotated by `screenDeg`
const C = Math.SQRT1_2;
export function toCamera(q, screenDeg, o) {
  mul(-C, 0, 0, C, q[0], q[1], q[2], q[3], o);    // earth Z-up -> three Y-up
  const h = -screenDeg * D / 2;
  return mul(o[0], o[1], o[2], o[3], 0, 0, Math.sin(h), Math.cos(h), o);
}
// gravity ("up") seen from the device: R^-1 * (0,0,1); used to check that two sources agree
function upInDevice(q, o) { const [x, y, z, w] = q; o[0] = 2 * (x * z - w * y); o[1] = 2 * (y * z + w * x); o[2] = 1 - 2 * (x * x + y * y); return o; }

export function createOrient() {
  const H = new Float64Array(N * 5); let head = -1, count = 0;
  const O = {
    ok: false, source: 'none', lag: 0, lagFixed: null, hz: 0,
    q: [0, 0, 0, 1], speed: 0
  };
  const tq = [0, 0, 0, 1], tA = [0, 0, 0, 1], tB = [0, 0, 0, 1], tE = [0, 0, 0, 1], prevT = [0, 0, 0, 1], cam = [0, 0, 0, 1];
  let sensor = null, sensorOK = null, lastSensor = null, sensorT = -1, doT = -1, doCount = 0, diffs = [], hasFilter = false, rate = 0, lastPush = -1;
  const yaw = [0, 0, 0, 1], pQ = [0, 0, 0, 1], sQ = [0, 0, 0, 1], eQ = [0, 0, 0, 1], u1 = [0, 0, 0], u2 = [0, 0, 0];

  function push(t, x, y, z, w) {
    if (count && t <= H[head * 5 + 4]) t = H[head * 5 + 4] + .01;      // keep time strictly increasing
    let j = head * 5;
    if (count) { const d = H[j] * x + H[j + 1] * y + H[j + 2] * z + H[j + 3] * w; if (d < 0) { x = -x; y = -y; z = -z; w = -w; } }   // keep the sign continuous
    if (lastPush > 0) { const dt = t - lastPush; if (dt > 0 && dt < 200) rate += (1000 / dt - rate) * .05; O.hz = rate; }
    lastPush = t;
    head = (head + 1) % N; count = Math.min(N, count + 1); j = head * 5;
    H[j] = x; H[j + 1] = y; H[j + 2] = z; H[j + 3] = w; H[j + 4] = t; O.ok = true;
  }
  const at = (k, o) => { const j = k * 5; o[0] = H[j]; o[1] = H[j + 1]; o[2] = H[j + 2]; o[3] = H[j + 3]; return H[j + 4]; };

  // pose (device -> earth) at time t (ms, performance.now timebase)
  function sample(t, o) {
    const tn = at(head, tA);
    if (t >= tn || count < 2) {
      o[0] = tA[0]; o[1] = tA[1]; o[2] = tA[2]; o[3] = tA[3];
      if (count < 2) return o;
      const tp = at((head - 1 + N) % N, tB), gap = tn - tp, ahead = Math.min(t - tn, 24);
      if (gap < 2 || gap > 120 || ahead <= 0) return o;
      // turn rate from the last two readings, carried forward (in the earth frame): q = dq^k * q_new
      mul(tA[0], tA[1], tA[2], tA[3], -tB[0], -tB[1], -tB[2], tB[3], tE);   // dq = q_new * q_prev^-1
      if (tE[3] < 0) { tE[0] = -tE[0]; tE[1] = -tE[1]; tE[2] = -tE[2]; tE[3] = -tE[3]; }
      const th = 2 * Math.acos(Math.min(1, tE[3])); if (th < 1e-6) return o;
      const k = Math.min(ahead / gap, 1.5), s = Math.sin(th / 2), h = th * k / 2, sh = Math.sin(h) / s;
      mul(tE[0] * sh, tE[1] * sh, tE[2] * sh, Math.cos(h), tA[0], tA[1], tA[2], tA[3], o);
      return norm(o);
    }
    // walk back to the two readings around t and interpolate
    let k = head, t1 = tn;
    for (let i = 1; i < count; i++) {
      const kp = (k - 1 + N) % N, t0 = H[kp * 5 + 4];
      if (t0 <= t) { at(kp, tB); at(k, tA); return slerp(tB, tA, (t - t0) / Math.max(.001, t1 - t0), o); }
      k = kp; t1 = t0;
    }
    at(k, o); return o;                                  // older than the history: oldest reading
  }

  // ---- sources ----
  function onDO(e) {
    if (e.alpha == null && e.beta == null) return;
    eulerToQuat(e.alpha || 0, e.beta || 0, e.gamma || 0, eQ);
    const t = e.timeStamp > 0 ? e.timeStamp : performance.now(); doT = t; doCount++;
    if (sensorOK === null && lastSensor && Math.abs(t - sensorT) < 60) {          // cross-check the sensor's axes
      upInDevice(lastSensor, u1); upInDevice(eQ, u2);
      diffs.push(Math.acos(Math.max(-1, Math.min(1, u1[0] * u2[0] + u1[1] * u2[1] + u1[2] * u2[2]))));
      if (diffs.length >= 24) {
        diffs.sort((a, b) => a - b); sensorOK = diffs[12] < 12 * D; O.source = sensorOK ? 'sensor' : 'deviceorientation';
        if (!sensorOK) stopSensor();
        else {   // same tilt; the two only differ by a turn about the vertical: carry it over so the view doesn't jump
          mul(eQ[0], eQ[1], eQ[2], eQ[3], -lastSensor[0], -lastSensor[1], -lastSensor[2], lastSensor[3], yaw);
          yaw[0] = yaw[1] = 0; norm(yaw);
        }
      }
    }
    if (sensorOK !== true) { if (O.source === 'none') O.source = 'deviceorientation'; push(t, eQ[0], eQ[1], eQ[2], eQ[3]); }
  }
  function onSensor() {
    const q = sensor.quaternion; if (!q) return;
    sQ[0] = q[0]; sQ[1] = q[1]; sQ[2] = q[2]; sQ[3] = q[3]; lastSensor = sQ;
    const t = sensor.timestamp > 0 ? sensor.timestamp : performance.now(); sensorT = t;
    if (sensorOK === null && doCount === 0 && t - startT > 1500) { sensorOK = true; O.source = 'sensor'; }   // no deviceorientation at all: trust the sensor
    if (sensorOK === true) { mul(yaw[0], yaw[1], yaw[2], yaw[3], sQ[0], sQ[1], sQ[2], sQ[3], pQ); push(t, pQ[0], pQ[1], pQ[2], pQ[3]); }
  }
  function stopSensor() { if (sensor) { try { sensor.stop(); } catch (e) { } sensor.removeEventListener('reading', onSensor); } sensor = null; }
  let startT = 0, started = false;
  O.start = () => {
    if (started) return; started = true; startT = performance.now();
    addEventListener('deviceorientation', onDO);
    if (sensorOK !== false && typeof RelativeOrientationSensor === 'function') {
      try {
        sensor = new RelativeOrientationSensor({ frequency: 60, referenceFrame: 'device' });
        sensor.addEventListener('reading', onSensor);
        sensor.addEventListener('error', () => { if (sensorOK) O.source = 'deviceorientation'; sensorOK = false; stopSensor(); });
        sensor.start();
      } catch (e) { sensor = null; }
    }
  };
  O.stop = () => { if (!started) return; started = false; removeEventListener('deviceorientation', onDO); stopSensor(); };
  // camera delay: the picture on screen was captured `lat` ms before it shows. Holding the 3D view back by the same
  // amount keeps robots fixed to the room in the video while you turn.
  O.videoLatency = ms => { if (ms > 0 && ms < 250) O.lag += (ms - O.lag) * .08; };

  // per frame: camera quaternion (three.js order x,y,z,w) for frame time `now` (ms), frame step dt (s), screen angle (deg)
  O.get = (now, dt, screenDeg, out) => {
    if (!count) return false;
    const lag = O.lagFixed != null ? O.lagFixed : Math.max(10, O.lag - 12);   // >= 10 ms: interpolate between readings instead of guessing ahead (half the jitter)
    sample(now - lag, tq);
    // adaptive smoothing: time constant ~35 ms while steady, ~0 while turning fast (no lag on flicks)
    if (!hasFilter) { O.q[0] = tq[0]; O.q[1] = tq[1]; O.q[2] = tq[2]; O.q[3] = tq[3]; prevT[0] = tq[0]; prevT[1] = tq[1]; prevT[2] = tq[2]; prevT[3] = tq[3]; hasFilter = true; }
    else {
      const sp = angle(prevT, tq) / Math.max(dt, .004); prevT[0] = tq[0]; prevT[1] = tq[1]; prevT[2] = tq[2]; prevT[3] = tq[3];
      O.speed += (sp - O.speed) * Math.min(1, dt * 25);
      const fc = 4.5 + 9 * O.speed, a = 1 - Math.exp(-dt * 2 * Math.PI * fc);
      if (angle(O.q, tq) > .35) { O.q[0] = tq[0]; O.q[1] = tq[1]; O.q[2] = tq[2]; O.q[3] = tq[3]; }   // big jump (recentre, sensor switch): snap
      else slerp(O.q, tq, a, O.q);
    }
    toCamera(O.q, screenDeg, cam);
    out.set(cam[0], cam[1], cam[2], cam[3]);
    return true;
  };
  O.reset = () => { hasFilter = false; O.speed = 0; };
  O.clear = () => { count = 0; head = -1; hasFilter = false; };
  O.__push = push; O.__sample = sample;
  return O;
}
