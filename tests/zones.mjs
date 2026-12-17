// Half-screen controls (js/zones.js): which half fires / aims, left-handed swap, buttons ignored, multi-touch, taps.
// node tests/zones.mjs
import { zoneAt, classify, createZones, UI_SEL, TAP_MS, TAP_PX } from '../js/zones.js';
let fails = 0; const ok = (c, m) => { if (!c) fails++; console.log(c ? 'ok  ' : 'FAIL', m); };
const W = 800;
// a stand-in for a DOM element: closest(sel) finds itself or an ancestor whose tag / id / class matches one selector
function el(tag, { id = '', cls = [], attrs = [], parent = null } = {}) {
  const e = { tag, id, cls, attrs, parent };
  e.closest = sel => {
    const parts = sel.split(',').map(s => s.trim());
    for (let n = e; n; n = n.parent) for (const p of parts) {
      if (p.startsWith('#') && n.id === p.slice(1)) return n;
      if (p.startsWith('.') && n.cls.includes(p.slice(1))) return n;
      if (p.startsWith('[') && n.attrs.includes(p.slice(1, -1))) return n;
      if (/^[a-z]+$/.test(p) && n.tag === p) return n;
    }
    return null;
  };
  return e;
}
const play = el('section', { id: 'play', cls: ['screen'] }), drag = el('div', { id: 'dragzone', parent: play }), hpBar = el('div', { id: 'hp', parent: play });

// 1) halves
ok(zoneAt(799, W, false) === 'fire' && zoneAt(400, W, false) === 'fire', 'right-handed: right half (from the middle) fires');
ok(zoneAt(0, W, false) === 'aim' && zoneAt(399, W, false) === 'aim', 'right-handed: left half aims');
ok(zoneAt(10, W, true) === 'fire' && zoneAt(700, W, true) === 'aim', 'left-handed: halves swap');
// 2) anywhere in the half, including plain HUD pictures
ok(classify(drag, 600, W, false) === 'fire' && classify(hpBar, 100, W, false) === 'aim', 'empty screen and HUD panels count as zone');
// 3) controls are never zones
const reload = el('button', { id: 'fReload', cls: ['hud-btn', 'ctl'], parent: play }), svgIn = el('svg', { parent: reload });
const pause = el('div', { id: 'pause', parent: play }), toggle = el('input', { parent: el('label', { cls: ['tg'], parent: pause }) }), panel = el('div', { parent: pause });
ok(classify(reload, 700, W, false) === null, 'reload button: ignored');
ok(classify(svgIn, 700, W, false) === null, 'icon inside a button: ignored');
ok(classify(toggle, 300, W, false) === null && classify(panel, 600, W, false) === null, 'pause panel and its toggles: ignored');
ok(classify(el('div', { attrs: ['data-nozone'], parent: play }), 600, W, false) === null, 'data-nozone: ignored');
ok(['button', '.hud-btn', '.ctl', '#pause'].every(s => UI_SEL.includes(s)), 'selector covers buttons, HUD buttons and the pause panel');
ok(classify(null, 600, W, false) === 'fire', 'no target (keyboard / synthetic): falls back to the half');

// 4) the pointer machine
const log = [];
const Z = createZones({ fireDown: id => log.push('F+' + id), fireUp: id => log.push('F-' + id), pan: (dx, dy, z) => log.push(`P${z[0]}${dx},${dy}`), aimTap: id => log.push('A' + id) });
// right thumb holds fire and drags; left thumb taps aim meanwhile (two pointers at once)
ok(Z.down(1, drag, 650, 300, 0, W, false) === 'fire' && Z.firing(), 'fire down');
Z.move(1, 660, 296);
ok(Z.down(2, drag, 120, 300, 50, W, false) === 'aim', 'aim down while firing (multi-touch)');
Z.up(2, 50 + TAP_MS - 50, false);
ok(Z.firing(), 'aim tap does not stop firing');
Z.move(1, 670, 296); Z.up(1, 400, false);
ok(!Z.firing() && Z.active() === 0, 'fire released, nothing left pressed');
ok(log.join(' ') === 'F+1 Pf10,-4 A2 Pf10,0 F-1', 'events in order: ' + log.join(' '));
// aim: a slow press, a long drag and a cancelled touch are not taps; the drag still turns the view
log.length = 0;
Z.down(3, drag, 100, 200, 0, W, false); Z.up(3, TAP_MS + 1, false);
Z.down(4, drag, 100, 200, 0, W, false); Z.move(4, 100 + TAP_PX, 200); Z.up(4, 100, false);
Z.down(5, drag, 100, 200, 0, W, false); Z.up(5, 50, true);
ok(log.join(' ') === `Pa${TAP_PX},0`, 'no tap after hold / drag / cancel, drag pans: ' + log.join(' '));
// two fire pointers: trigger stays down until both lift
log.length = 0;
Z.down(6, drag, 500, 100, 0, W, false); Z.down(7, hpBar, 700, 300, 0, W, false); Z.up(6, 10);
ok(Z.firing(), 'second finger keeps firing'); Z.up(7, 20); ok(!Z.firing(), 'both lifted: stops');
// ignored touches leave no state; unknown ids are harmless; same id twice is refused
ok(Z.down(8, reload, 700, 100, 0, W, false) === null && Z.active() === 0, 'touch on a button: not tracked');
ok(Z.up(99, 0) === null && Z.move(99, 1, 1) === false, 'unknown pointer: ignored');
Z.down(9, drag, 700, 100, 0, W, false); ok(Z.down(9, drag, 700, 100, 0, W, false) === null, 'duplicate pointer id refused');
Z.reset(); ok(!Z.firing() && Z.active() === 0, 'reset clears everything');
// left-handed: left half fires
log.length = 0; Z.down(10, drag, 50, 100, 0, W, true); Z.up(10, 30); Z.down(11, drag, 750, 100, 0, W, true); Z.up(11, 30);
ok(log.join(' ') === 'F+10 F-10 A11', 'left-handed: left fires, right taps aim: ' + log.join(' '));
// no allocation while moving: the pointer records are pooled
const Y = createZones({}); Y.down(1, drag, 600, 0, 0, W, false); Y.up(1, 1); Y.down(2, drag, 600, 0, 0, W, false);
ok(Y.active() === 1, 'pooled records reused');

console.log(fails ? fails + ' FAILED' : 'all zone tests passed'); process.exit(fails ? 1 : 0);
