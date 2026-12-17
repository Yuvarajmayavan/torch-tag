// hud.js wiring of the half-screen controls, in a tiny fake DOM (no browser): touches on the fire half hold the
// trigger, a tap on the aim half toggles aim, buttons and the pause panel never do, Buttons mode turns zones off,
// left-handed swaps the halves, and drags on either half reach hud.onPad (solo uses it to turn the view).
// node tests/zones_hud.mjs
let fails = 0; const ok = (c, m) => { if (!c) fails++; console.log(c ? 'ok  ' : 'FAIL', m); };
const winL = {};
globalThis.addEventListener = (t, f) => { (winL[t] = winL[t] || []).push(f); };
globalThis.removeEventListener = () => { };
globalThis.innerWidth = 800; globalThis.innerHeight = 400;
globalThis.localStorage = { getItem: () => null, setItem: () => { } };
globalThis.CustomEvent = class { constructor(t, o) { this.type = t; this.detail = o && o.detail; } };
globalThis.dispatchEvent = () => true;
globalThis.window = globalThis;
globalThis.requestAnimationFrame = () => 1; globalThis.cancelAnimationFrame = () => { };
class CL { constructor() { this.s = new Set(); } add(...c) { c.forEach(x => this.s.add(x)); } remove(...c) { c.forEach(x => this.s.delete(x)); } contains(c) { return this.s.has(c); } toggle(c, on) { on = on === undefined ? !this.s.has(c) : !!on; on ? this.s.add(c) : this.s.delete(c); return on; } }
const byId = {};
function mk(id, tag = 'div', parent = null) {
  const e = { id, tag, parent, classList: new CL(), style: { setProperty() { } }, dataset: {}, L: {}, children: [], childElementCount: 0, textContent: '', innerHTML: '', firstChild: null,
    addEventListener(t, f) { (this.L[t] = this.L[t] || []).push(f); }, setPointerCapture(id) { this.cap = id; }, querySelector: () => mk('', 'span'), appendChild() { }, animate: () => ({ cancel() { } }),
    closest(sel) { for (let n = this; n; n = n.parent) for (const p of sel.split(',')) { const q = p.trim(); if ((q[0] === '#' && n.id === q.slice(1)) || (q[0] === '.' && n.classList.contains(q.slice(1))) || n.tag === q) return n; } return null; } };
  if (id) byId[id] = e; return e;
}
const body = mk('', 'body'); body.dataset.screen = 'play'; body.dataset.mode = 'solo';
globalThis.document = { body, getElementById: id => byId[id] || mk(id), querySelector: s => byId[s.slice(1)] || null, querySelectorAll: () => [], addEventListener() { }, hidden: false, documentElement: mk('', 'html') };
const play = mk('play', 'section'), drag = mk('dragzone', 'div', play), pause = mk('pause', 'div', play);
const rel = mk('fReload', 'button', play); rel.classList.add('hud-btn', 'ctl');
for (const id of ['fFire', 'fFire2', 'fAim', 'wchip', 'fNade', 'fMed']) { const b = mk(id, 'button', play); b.classList.add('hud-btn', 'ctl'); }

const { settings } = await import('../js/ui.js');
const hud = await import('../js/hud.js');
hud.bindControls();
const A = hud.arsenal;
// dispatch like a browser: target listeners, then bubbling up to #play, then window
function ev(type, target, id, x, t = 0) {
  const e = { type, target, pointerId: id, clientX: x, clientY: 200, timeStamp: t, preventDefault() { }, stopPropagation() { } };
  for (let n = target; n; n = n.parent) for (const f of n.L[type] || []) f(e);
  for (const f of winL[type] || []) f(e);
}
let pads = 0; hud.onPad((dx, dy) => { pads += Math.abs(dx); });

ok(settings.ctl === 'half', 'half-screen is the default');
ev('pointerdown', drag, 1, 600); ok(A.holding, 'right half: trigger held'); ok(play.cap === 1, 'pointer captured by the play screen');
ev('pointermove', play, 1, 640); ok(pads === 40, 'drag while firing reaches onPad');
ev('pointerdown', drag, 2, 100, 10); ev('pointerup', play, 2, 100, 120);
ok(A.scoped && A.holding, 'left tap toggles aim while the right thumb keeps firing');
ev('pointerup', play, 1, 640, 200); ok(!A.holding, 'release: trigger up');
ev('pointerdown', drag, 3, 100, 300); ev('pointermove', play, 3, 160, 320); ev('pointerup', play, 3, 160, 360);
ok(A.scoped && pads === 100, 'left drag turns the view and is not a tap');
ev('pointerdown', drag, 4, 100, 400); ev('pointerup', play, 4, 100, 450); ok(!A.scoped, 'second tap: aim off');
ev('pointerdown', rel, 5, 700, 500); ok(!A.holding, 'reload button (right half): does not fire');
ev('pointerup', play, 5, 700, 520);
pause.classList.add('on'); ev('pointerdown', drag, 6, 700, 600); ok(!A.holding, 'paused: zones off'); ev('pointerup', play, 6, 700, 610); pause.classList.remove('on');
settings.lefty = true; ev('pointerdown', drag, 7, 100, 700); ok(A.holding, 'left-handed: left half fires'); ev('pointerup', play, 7, 100, 710);
ev('pointerdown', drag, 8, 700, 800); ev('pointerup', play, 8, 700, 820); ok(A.scoped, 'left-handed: right tap aims'); settings.lefty = false;
ev('pointerdown', drag, 11, 100, 830); ev('pointerup', play, 11, 100, 840);   // aim off again
settings.ctl = 'buttons'; ev('pointerdown', drag, 9, 700, 900); ok(!A.holding, 'Buttons mode: half-screen off'); ev('pointerup', play, 9, 700, 910);
settings.ctl = 'half'; ev('pointerdown', drag, 10, 700, 1000); ev('pointercancel', play, 10, 700, 1010); ok(!A.holding, 'cancelled touch releases the trigger');
console.log(fails ? fails + ' FAILED' : 'all hud zone checks passed'); process.exit(fails ? 1 : 0);
