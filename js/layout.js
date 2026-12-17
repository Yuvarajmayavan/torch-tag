// On-screen control layout: where FIRE, AIM, reload, weapon switch, grenade and medkit sit, how big and how see-through.
// Positions are fractions of the safe area (0..1, x from the left, y from the top), stored for a RIGHT-handed player;
// left-handed play mirrors x when the layout is applied. Size is the button diameter in px on a ~380 px tall screen.
// Pure logic first (tested in node), the drag editor after it (DOM only inside functions).
import { $, store, settings, saveSettings } from './ui.js';

export const KEYS = ['fire', 'fire2', 'aim', 'reload', 'swap', 'nade', 'med'];
// element id for each control
export const IDS = { fire: 'fFire', fire2: 'fFire2', aim: 'fAim', reload: 'fReload', swap: 'wchip', nade: 'fNade', med: 'fMed' };
// thumb-reach defaults for landscape phones (640-900 px wide): right thumb fires, reloads, switches and throws;
// left thumb aims and heals. The optional second FIRE sits above AIM.
export const DEFAULTS = Object.freeze({
  fire: { x: .885, y: .6, s: 100, o: .9 },
  fire2: { x: .1, y: .3, s: 78, o: .8 },
  aim: { x: .1, y: .64, s: 80, o: .9 },
  reload: { x: .735, y: .47, s: 58, o: .9 },
  swap: { x: .67, y: .86, s: 58, o: .9 },
  nade: { x: .79, y: .87, s: 52, o: .9 },
  med: { x: .22, y: .87, s: 52, o: .9 }
});
export const LIMITS = { s: [44, 160], o: [.2, 1] };
const KEY = 'tt7-layout', VER = 1;
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
const num = (v, d) => (typeof v === 'number' && isFinite(v)) ? v : d;

// one control, cleaned: anything missing or broken falls back to the default
export function sanitize(k, c) {
  const d = DEFAULTS[k]; c = c && typeof c === 'object' ? c : {};
  return { x: clamp(num(c.x, d.x), 0, 1), y: clamp(num(c.y, d.y), 0, 1), s: Math.round(clamp(num(c.s, d.s), LIMITS.s[0], LIMITS.s[1])), o: Math.round(clamp(num(c.o, d.o), LIMITS.o[0], LIMITS.o[1]) * 100) / 100 };
}
export function defaults() { const L = {}; for (const k of KEYS) L[k] = { ...DEFAULTS[k] }; return L; }
export function loadLayout(get = store.get) {
  const raw = get(KEY, null), L = {};
  const src = raw && raw.v === VER && raw.c ? raw.c : {};
  for (const k of KEYS) L[k] = sanitize(k, src[k]);
  return L;
}
export function saveLayout(L, set = store.set) { const c = {}; for (const k of KEYS) c[k] = sanitize(k, L[k]); set(KEY, { v: VER, c }); cur = defaults(); for (const k of KEYS) cur[k] = { ...c[k] }; return c; }
export function resetLayout(set = store.set) { set(KEY, null); cur = defaults(); return defaults(); }
export const isDefault = L => KEYS.every(k => ['x', 'y', 's', 'o'].every(p => Math.abs(L[k][p] - DEFAULTS[k][p]) < 1e-6));
// screen-space x for a stored x (left-handed mirrors), and back
export const toScreenX = (x, lefty) => lefty ? 1 - x : x;
export const fromScreenX = (x, lefty) => lefty ? 1 - x : x;
// fraction of the safe area from a pointer position; safe = { l, t, w, h } in px
export function fracFromPoint(px, py, safe) {
  return { x: clamp((px - safe.l) / Math.max(1, safe.w), 0, 1), y: clamp((py - safe.t) / Math.max(1, safe.h), 0, 1) };
}

/* ---------------- applying to the HUD ---------------- */
let cur = null;
export const layout = () => cur || (cur = loadLayout());
// write the layout to the real buttons as CSS custom properties (no per-frame work; CSS does the maths, so it follows resizes)
export function applyLayout(root = document) {
  const L = layout();
  for (const k of KEYS) {
    const el = root.querySelector('#' + IDS[k]); if (!el) continue;
    setVars(el, L[k], settings.lefty);
  }
  document.body.classList.toggle('fire2', !!settings.fire2);
  document.body.classList.toggle('ctl-half', settings.ctl !== 'buttons');   // half-screen fire/aim: floating FIRE + AIM hidden
}
function setVars(el, c, lefty) {
  const s = el.style; s.setProperty('--x', toScreenX(c.x, lefty).toFixed(4)); s.setProperty('--y', c.y.toFixed(4)); s.setProperty('--s', c.s); s.setProperty('--o', c.o);
}

/* ---------------- drag editor ---------------- */
const LABEL = { fire: 'FIRE', fire2: 'FIRE 2', aim: 'AIM', reload: 'RELOAD', swap: 'WEAPON', nade: 'GRENADE', med: 'MEDKIT' };
let ed = null;
export function openLayoutEditor(onClose) {
  const box = $('#layEd'); if (!box) return;
  const work = {}; const L = layout(); for (const k of KEYS) work[k] = { ...L[k] };
  const stage = $('#leStage'); stage.textContent = '';
  const btns = {};
  for (const k of KEYS) {
    const src = $('#' + IDS[k]), b = document.createElement('div');
    b.className = 'ctl le-b ' + (src ? src.className.replace(/\b(ctl|sel|down|cook)\b/g, '') : '');
    b.dataset.k = k; b.innerHTML = src ? src.innerHTML : LABEL[k];
    const tag = document.createElement('span'); tag.className = 'le-t'; tag.textContent = LABEL[k]; b.appendChild(tag);
    stage.appendChild(b); btns[k] = b;
  }
  let sel = 'fire', drag = null;
  const safe = () => { const r = $('#safeBox').getBoundingClientRect(); return { l: r.left, t: r.top, w: r.width, h: r.height }; };
  const paint = k => { setVars(btns[k], work[k], settings.lefty); btns[k].classList.toggle('on', k === sel); btns[k].classList.toggle('off', k === 'fire2' && !settings.fire2); };
  const paintAll = () => KEYS.forEach(paint);
  const tools = () => {
    $('#leName').textContent = LABEL[sel];
    $('#leSize').value = work[sel].s; $('#leOp').value = work[sel].o;
    $('#leF2').checked = !!settings.fire2;
  };
  const select = k => { sel = k; KEYS.forEach(x => btns[x].classList.toggle('on', x === sel)); tools(); };
  stage.onpointerdown = e => {
    const b = e.target.closest('.le-b'); if (!b) return; e.preventDefault();
    select(b.dataset.k); drag = { id: e.pointerId, k: b.dataset.k, sf: safe() };
    try { b.setPointerCapture(e.pointerId); } catch (x) { }
    b.classList.add('drag');
  };
  stage.onpointermove = e => {
    if (!drag || e.pointerId !== drag.id) return;
    const f = fracFromPoint(e.clientX, e.clientY, drag.sf), c = work[drag.k];
    c.x = fromScreenX(f.x, settings.lefty); c.y = f.y; setVars(btns[drag.k], c, settings.lefty);
  };
  const end = e => { if (!drag || (e && e.pointerId !== drag.id)) return; btns[drag.k].classList.remove('drag'); drag = null; };
  stage.onpointerup = end; stage.onpointercancel = end;
  $('#leSize').oninput = e => { work[sel].s = +e.target.value; paint(sel); };
  $('#leOp').oninput = e => { work[sel].o = +e.target.value; paint(sel); };
  $('#leF2').onchange = e => { settings.fire2 = e.target.checked; saveSettings(); if (settings.fire2) select('fire2'); paintAll(); };
  $('#leReset').onclick = () => { const d = defaults(); for (const k of KEYS) work[k] = d[k]; paintAll(); tools(); };
  const close = save => {
    if (save) saveLayout(work);
    box.classList.remove('on'); document.body.classList.remove('editing'); stage.onpointerdown = stage.onpointermove = stage.onpointerup = stage.onpointercancel = null;
    applyLayout(); ed = null; onClose && onClose(save);
  };
  $('#leDone').onclick = () => close(true);
  $('#leCancel').onclick = () => close(false);
  ed = { close };
  box.classList.add('on'); document.body.classList.add('editing'); paintAll(); select('fire');
}
export const layoutEditorOpen = () => !!ed;
