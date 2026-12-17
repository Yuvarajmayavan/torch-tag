// Checks the browser glue in js/track.js + js/cam.js with a fake DOM (run: node tests/glue.mjs):
// screen <-> camera mapping with object-fit: cover, crosshair -> body/zone, drawing outline, flash-lock guard.
const canvasCtx = { drawImage() { }, getImageData: (x, y, w, h) => ({ data: new Uint8ClampedArray(w * h * 4).fill(120) }) };
const el = () => ({ getContext: () => canvasCtx, addEventListener() { }, style: { setProperty() { } } });
const video = Object.assign(el(), { videoWidth: 1280, videoHeight: 720, readyState: 4 });
globalThis.document = { getElementById: () => video, createElement: el, addEventListener() { }, documentElement: { style: { setProperty() { } } }, visibilityState: 'visible' };
globalThis.addEventListener = () => { }; globalThis.innerWidth = 2400; globalThis.innerHeight = 1080;
globalThis.HTMLVideoElement = function () { };
const track = await import('../js/track.js');
let fails = 0; const ok = (c, m) => { if (!c) { fails++; console.log('FAIL', m); } else console.log('ok  ', m); };

// mapping: 1280x720 video on a 2400x1080 screen -> scale 1.875, 72 camera px (135 screen px) cropped top and bottom
const [vx, vy] = track.toVideo(1200, 540); ok(Math.abs(vx - .5) < 1e-9 && Math.abs(vy - .5) < 1e-9, 'screen centre = camera centre');
const [sx, sy] = track.toScreen(.25, .1); const [bx, by] = track.toVideo(sx, sy); ok(Math.abs(bx - .25) < 1e-9 && Math.abs(by - .1) < 1e-9, 'toScreen/toVideo round trip');
ok(Math.abs(track.toScreen(0, 0)[1] - (-135)) < 1e-6, 'cover crop: top 72 camera px are off screen');

// a standing person at the camera centre, 400 px tall
function person(cx, H, vis = 1) {
  const top = 360 - H / 2, P = Array.from({ length: 33 }, () => ({ x: cx, y: top + .5 * H, visibility: .1 }));
  const at = (i, dx, fy) => P[i] = { x: (cx + dx * H) / 1280, y: (top + fy * H) / 720, visibility: vis, presence: 1 };
  at(0, 0, .08); at(2, .02, .065); at(5, -.02, .065); at(7, .045, .07); at(8, -.045, .07); at(11, .1, .18); at(12, -.1, .18); at(13, .12, .33); at(14, -.12, .33); at(15, .04, .27); at(16, -.04, .27);
  at(23, .055, .48); at(24, -.055, .48); at(25, .055, .72); at(26, -.055, .72); at(27, .055, .955); at(28, -.055, .955); at(31, .06, .985); at(32, -.06, .985);
  return P.map(p => p.x > 2 ? { x: p.x / 1280, y: p.y / 720, visibility: .1 } : p);
}
const T = track.core, now = performance.now();
T.update([person(640, 400)], now, 1280, 720, () => null);
const t = T.tracks[0]; t.pid = 'A'; t.conf = 'flash';
const scr = (x, y) => track.toScreen(x / 1280, y / 720);
const top = 360 - 200;
let u = track.under(...scr(640, top + .30 * 400)); ok(u && u.t === t && u.zone === 'body', 'chest -> body');
u = track.under(...scr(640, top + .065 * 400)); ok(u && u.zone === 'head', 'face -> head');
u = track.under(...scr(640 + .055 * 400, top + .8 * 400)); ok(u && u.zone === 'legs', 'shin -> legs');
u = track.under(...scr(640, top + .8 * 400)); ok(!u, 'gap between the legs -> miss');
u = track.under(...scr(640 + 200, top + .3 * 400)); ok(!u, 'beside the body -> miss');
const z = track.zones(t); ok(z.head[2] > 0 && z.body.length >= 3 && z.legs && z.legs.length === 4, 'zones() keeps the old drawing shape');
ok(track.flashOK('A'), 'flash lock on A allowed while crosshair is on A');
ok(!track.flashOK('A', ...scr(1100, 360)), 'flash lock on A refused when A is visible elsewhere');
ok(track.flashOK('B', ...scr(1100, 360)), 'flash lock on an unseen player still allowed (legacy aim-box flash)');
// second person overlapping at the same depth: shots in the overlap are refused
T.update([person(640, 400), person(700, 395)], now + 83, 1280, 720, () => null);
u = track.under(...scr(670, top + .3 * 400)); ok(!u && track.status.amb, 'two people side by side overlapping -> refused');
console.log(fails ? `${fails} FAILED` : 'all glue checks passed'); process.exit(fails ? 1 : 0);
