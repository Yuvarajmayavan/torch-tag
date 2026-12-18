// Weapons + the shared thumb controls and HUD used by solo and multiplayer (landscape).
// Smoothness rules for this file: no innerHTML or layout reads in per-frame code, DOM writes only when a value changes,
// effects restart through the Web Animations API (no forced reflow), and only transform/opacity animate.
import { esc, settings, saveSettings } from './ui.js';
import { sfx, vib, ac, HAPTIC } from './audio.js';
import { applyLayout } from './layout.js';
import { createZones } from './zones.js';
export { openLayoutEditor, applyLayout, loadLayout, resetLayout, layoutEditorOpen } from './layout.js';

export const W = {
  rifle:   { name: 'AR-7',     mag: 30, rate: 105,  reload: 2000, auto: true,  mp: 10,   solo: 20,  spread: .012, kick: .5 },
  shotgun: { name: 'BREACHER', mag: 6,  rate: 750,  reload: 2400, auto: false, mp: 30,  solo: 14,  spread: .06, pellets: 8, kick: 1.4 },
  sniper:  { name: 'LONGSHOT', mag: 5,  rate: 1300, reload: 2700, auto: false, mp: 70, solo: 150, spread: 0,   kick: 2, scope: true },
  pistol:  { name: 'VIPER-9',  mag: 12, rate: 220,  reload: 1500, auto: false, mp: 14,  solo: 34,  spread: .008, kick: .7 }
};
// pistol last: the sidearm (key 4, and after the sniper in the chip's cycle)
export const ORDER = ['rifle', 'shotgun', 'sniper', 'pistol'];
export const NADE = { mp: 60, solo: 130, radius: 6.5, fuse: 1500 };
export const MED = { heal: 50, time: 2500 };
// Reload choreography, shared by the gun animation (gun3d.js) and the sound stages. Numbers are fractions of W[w].reload.
// tac = magazine still has rounds; empty = adds the charging handle (rifle) or the slide release (pistol). The sniper always works the bolt.
// Shotgun loads shell by shell: intro + one 'shell' per missing round + outro (ms); 6 shells from empty = 2400 ms.
export const RPLAN = {
  rifle: {
    tac: { grab: .1, out: .18, pouch: .36, back: .52, in: .6, rest: .8 },
    empty: { grab: .08, out: .14, pouch: .3, back: .44, in: .5, charge: .6, bolt: .68, rest: .84 }
  },
  sniper: {
    tac: { open: .1, grab: .2, out: .26, pouch: .4, back: .52, in: .6, close: .74, rest: .86 },
    empty: { open: .1, grab: .2, out: .26, pouch: .4, back: .52, in: .6, close: .74, rest: .86 }
  },
  pistol: {
    tac: { grab: .12, out: .16, pouch: .36, back: .52, in: .62, rest: .8 },
    empty: { grab: .1, out: .13, pouch: .32, back: .48, in: .56, charge: .68, bolt: .76, rest: .88 }
  },
  shotgun: { intro: 300, shell: 300, outro: 300, at: .62, pump: .45 }
};
const SOUND_STAGES = ['open', 'out', 'in', 'bolt', 'close'];
// reload stage list for a mag-fed gun: [[fraction, name], ...] in time order (pure; tested)
export function stageList(w, empty) {
  const p = RPLAN[w][empty ? 'empty' : 'tac'];
  return SOUND_STAGES.filter(s => p[s] != null).map(s => [p[s], s]).sort((a, b) => a[0] - b[0]);
}
// shotgun: total time and stage list for loading `need` shells
export function shotgunPlan(need, empty) {
  const P = RPLAN.shotgun, d = P.intro + need * P.shell + P.outro, st = [];
  for (let i = 0; i < need; i++) st.push([(P.intro + (i + P.at) * P.shell) / d, 'shell']);
  if (empty) st.push([(P.intro + need * P.shell + P.outro * P.pump) / d, 'pump']);
  return { d, st };
}

const SV = (vb, body) => `<svg viewBox="${vb}">${body}</svg>`;
export const ICON = {
  rifle: SV('0 0 120 40', '<path d="M4 16h14l4-4h40l2-4h10v4h30v6h8v5H86l-4 4H70l-6 13H52l4-13H40l-3 6H25l3-6h-8l-4 4H4z" fill="currentColor"/>'),
  shotgun: SV('0 0 120 40', '<path d="M3 18h12l6-5h30v-3h62v8h4v5H70l-3 3H56l-8 13H36l7-13H22l-6 5H3z" fill="currentColor"/><rect x="58" y="20" width="22" height="5" rx="2" fill="currentColor"/>'),
  sniper: SV('0 0 120 40', '<path d="M2 20h10l6-5h22v-2h4v2h70v5h4v4H72l-3 3H60l-6 12H44l5-12H30l-5 4H2z" fill="currentColor"/><rect x="40" y="5" width="28" height="7" rx="3" fill="currentColor"/>'),
  pistol: SV('0 0 120 40', '<path d="M30 8h62l3 3v8H86v3H60l-3 3h-4l-2 10q0 3-3 3H37q-3 0-2-3l4-13H30z" fill="currentColor"/><path d="M55 25q2 6 9 6h6v-4h-5q-3 0-4-2z" fill="currentColor"/>'),
  nade: SV('0 0 40 40', '<ellipse cx="20" cy="24" rx="11" ry="12" fill="currentColor"/><rect x="15" y="8" width="10" height="7" rx="2" fill="currentColor"/><path d="M25 10q8-2 7 8" stroke="currentColor" stroke-width="2.5" fill="none"/>'),
  skull: SV('0 0 24 24', '<path d="M12 2C7 2 3.5 5.6 3.5 10.2c0 2.8 1.3 4.8 3 6V20a1 1 0 0 0 1 1H9v-2h2v2h2v-2h2v2h1.5a1 1 0 0 0 1-1v-3.8c1.7-1.2 3-3.2 3-6C20.5 5.6 17 2 12 2zM8.5 13.5a2 2 0 1 1 0-4 2 2 0 0 1 0 4zm7 0a2 2 0 1 1 0-4 2 2 0 0 1 0 4z" fill="currentColor"/>'),
  head: SV('0 0 24 24', '<circle cx="12" cy="9" r="5.5" fill="none" stroke="currentColor" stroke-width="2.2"/><path d="M4 22c1-4.5 4.3-6.5 8-6.5s7 2 8 6.5" fill="none" stroke="currentColor" stroke-width="2.2"/><path d="M12 1v4M12 13v4M5 9h4M15 9h4" stroke="currentColor" stroke-width="2"/>'),
  hit: SV('0 0 24 24', '<path d="M5 5l5 5M19 5l-5 5M5 19l5-5M19 19l-5-5" stroke="currentColor" stroke-width="2.6" stroke-linecap="round"/>'),
  shield: SV('0 0 24 24', '<path d="M12 2l8 3v6c0 5-3.4 9.4-8 11-4.6-1.6-8-6-8-11V5z" fill="currentColor"/>'),
  heart: SV('0 0 24 24', '<path d="M10 3h4v7h7v4h-7v7h-4v-7H3v-4h7z" fill="currentColor"/>'),
  person: SV('0 0 24 24', '<circle cx="12" cy="7" r="4" fill="currentColor"/><path d="M4 22c.6-5 3.8-8 8-8s7.4 3 8 8z" fill="currentColor"/>')
};

const A = { cur: 'rifle', ammo: {}, reloading: null, last: 0, holding: false, nades: 3, meds: 1, cooking: 0, healing: 0, scoped: false, bloom: 0 };
let H = {}, vm = null, vmOwn = null, vmShared = null, vmP = null, E = null, padCb = null;
export const arsenal = A;
const now = () => performance.now();

// 3D gun in hand. Solo draws it inside its own renderer (one GPU context = less battery); multiplayer uses #gunc.
export async function startGun(shared) {
  const m = await import('./gun3d.js'), c = document.getElementById('gunc');
  if (shared) { vmShared = vmShared || m.createViewmodel(null, { shared: true }); vm = vmShared; c.style.display = 'none'; }
  else { vmOwn = vmOwn || m.createViewmodel(c); vm = vmOwn; c.style.display = ''; }
  vm.setWeapon(A.cur, true); vm.start(); return vm;
}
export const viewmodel = () => vm;
export const viewmodelReady = () => vmP;
export function stopGun() { if (vm) vm.stop(); stopLoop(); }
export const gunMuzzle = () => vm ? vm.muzzleNDC() : { x: .35, y: -.45 };
// drag-to-fire: while a FIRE button is held, thumb movement (dx, dy in px) is passed here (solo uses it to aim)
export function onPad(fn) { padCb = fn; }

// element cache (looked up once; the HUD markup never changes ids)
function els() {
  if (E) return E;
  const g = id => document.getElementById(id);
  E = {
    play: g('play'), pause: g('pause'), x: g('xhair'), hitm: g('hitm'), vig: g('vig'), lowhp: g('lowhp'), kconf: g('kconf'), hurt: g('hurtdir'),
    note: g('hnote'), feed: g('feed'), banner: g('banner'), floats: g('floats'), hp: g('hp'), hpn: g('hpn'), hpf: g('hpf'), hpg: g('hpg'),
    amC: g('amC'), amM: g('amM'), amW: g('amW'), ammo: g('ammo'), bar: g('ammoBar'), chip: g('wchip'), relp: g('relp'), rring: g('rring'),
    nade: g('fNade'), med: g('fMed'), fire: g('fFire'), fire2: g('fFire2'), aim: g('fAim'), rel: g('fReload'),
    cmp: g('compass'), cmpR: g('cmpR'), cmpN: g('cmpN'), cmpM: g('cmpM'), tc: g('tCenter')
  };
  E.nadeN = E.nade.querySelector('.cnt'); E.medN = E.med.querySelector('.cnt');
  E.kn = E.kconf.querySelector('.kn'); E.ks = E.kconf.querySelector('.ks'); E.ki = E.kconf.querySelector('.sk');
  return E;
}
// restart a one-shot effect on an element without a forced reflow
function fx(el, kf, opt) {
  if (!el || !el.animate) return null;
  if (el._fx) el._fx.cancel();
  el._fx = el.animate(kf, opt); return el._fx;
}

export function initHud(hooks) {
  H = hooks; els();
  A.cur = 'rifle'; A.reloading = null; A.holding = false; A.cooking = 0; A.healing = 0; A.scoped = false; firePtrs.clear(); Z.reset();
  ORDER.forEach(w => A.ammo[w] = W[w].mag);
  A.nades = hooks.nades ?? 3; A.meds = hooks.meds ?? 1;
  A.bloom = 0; bloomShown = -1; resetFx(); applyLayout(); buildCompass(); tcKey = '';
  render(true); setScope(false); vmP = startGun(!!hooks.shared); startLoop();
}
// clear every transient HUD effect (new match / respawn screen)
function resetFx() {
  const e = els();
  [e.lowhp, e.vig, e.kconf, e.hitm].forEach(x => { if (x) { x.classList.remove('on', 'crit', 'head', 'kill', 'shield', 'hit'); if (x._fx) x._fx.cancel(); } });
  for (const i of wedges) { if (i._fx) i._fx.cancel(); i.style.opacity = 0; }
  e.note.textContent = '';
  lastHp = -1; streak = 0; shown.hp = -1;
}
export function refill(nades, meds) { ORDER.forEach(w => A.ammo[w] = W[w].mag); cancelReload(true); if (nades != null) A.nades = nades; if (meds != null) A.meds = meds; render(); }
export function addItems(n = 0, m = 0) { A.nades += n; A.meds += m; if (n > 0 || m > 0) sfx.pickup(); render(); }

const busy = () => A.cooking || A.healing;
function shoot() {
  const w = W[A.cur], t = now();
  if (!H.canAct || !H.canAct()) return;
  if (A.reloading) {                           // a shotgun reload can be cut short by firing once a shell is in
    if (A.reloading.w === 'shotgun' && A.ammo.shotgun > 0) cancelReload(); else return;
  }
  if (busy()) return;
  if (t - A.last < w.rate) return;
  if (A.ammo[A.cur] <= 0) { sfx.empty(); A.last = t; reload(); return; }
  A.last = t; A.ammo[A.cur]--;
  sfx[A.cur](); vib(HAPTIC[A.cur]);
  vm && vm.fire(w.kick, A.ammo[A.cur] === 0); kickX(); A.bloom = Math.min(1, A.bloom + .18 + w.kick * .22);
  H.onFire && H.onFire(A.cur);
  if (A.ammo[A.cur] === 0) reload(); else render();
}
export function reload() {
  const w = A.cur, cap = W[w].mag, n = A.ammo[w];
  if (A.reloading || busy() || n === cap) return;
  if (A.scoped) setScope(false);
  const empty = n === 0, t = now();
  let d, st;
  if (w === 'shotgun') ({ d, st } = shotgunPlan(cap - n, empty));
  else { d = W[w].reload; st = stageList(w, empty); }
  A.reloading = { w, t0: t, d, until: t + d, empty, st, si: 0 };
  if (sfx.reloadStage) sfx.reloadStage(w, 'start', { empty, ms: d }); else sfx.reload(w);
  vm && vm.reload(d, { w, empty, need: cap - n, plan: RPLAN[w] });
  render();
}
// stop a reload (weapon switch, death, or a shotgun shot); keeps any shells already loaded
function cancelReload(silent) {
  const r = A.reloading; if (!r) return;
  A.reloading = null; vm && vm.cancelReload && vm.cancelReload();
  if (!silent && sfx.reloadStage) sfx.reloadStage(r.w, 'cancel');
  render();
}
function reloadStage(r, name) {
  if (name === 'shell') { if (A.ammo.shotgun < W.shotgun.mag) A.ammo.shotgun++; vib(6); render(); }
  else if (name === 'in' || name === 'bolt' || name === 'close') vib(10);
  if (sfx.reloadStage) sfx.reloadStage(r.w, name);
}
export function select(w) {
  if (w === A.cur || busy()) return;
  cancelReload(true);
  A.cur = w; A.holding = false; if (A.scoped) setScope(false); sfx.swap(w); vm && vm.setWeapon(w); render();
  H.onSwap && H.onSwap(w);
}
const nextWeapon = () => select(ORDER[(ORDER.indexOf(A.cur) + 1) % ORDER.length]);
export function setScope(on) {
  A.scoped = on; const b = document.body.classList; b.toggle('scoped', on && A.cur === 'sniper'); b.toggle('ads', on);
  els().aim.classList.toggle('sel', on); vm && vm.ads(on, A.cur); H.onScope && H.onScope(on);
}
// look the gun over (long-press the weapon button); any action cancels it
export function inspect() { if (!A.reloading && !A.scoped && !busy() && vm && vm.inspect) vm.inspect(); }

/* ---------------- frame loop: runs while the play screen is up ---------------- */
let raf = 0, lastT = 0, bloomShown = -1;
const shown = { rr: -1, nade: -1, med: -1, hp: -1 };
function startLoop() { cancelAnimationFrame(raf); lastT = now(); raf = requestAnimationFrame(frame); }
function stopLoop() { cancelAnimationFrame(raf); raf = 0; }
function frame(t) { raf = requestAnimationFrame(frame); step(t); }
// kept for solo.js / mp.js: the HUD now drives itself every frame, so an outside tick only runs when the loop is off
export function tick() { if (!raf) step(now()); }
// solo drives the HUD from its own frame (one loop, at the game's frame rate instead of every 120 Hz refresh)
export function outerTick() { stopLoop(); }
function step(t) {
  const dt = Math.max(0, Math.min(250, t - lastT)); lastT = t;
  const e = els();
  // paused (menu, pause panel, layout editor): freeze every timer instead of letting it run out
  if (document.body.dataset.screen !== 'play' || (e.pause.classList.contains('on') && document.body.dataset.mode !== 'mp') || document.body.classList.contains('editing')) {
    if (A.reloading) { A.reloading.t0 += dt; A.reloading.until += dt; }
    if (A.cooking) A.cooking += dt;
    if (A.healing) A.healing += dt;
    A.holding = false; return;
  }
  const r = A.reloading;
  if (r) {
    const k = (t - r.t0) / r.d;
    while (r.si < r.st.length && k >= r.st[r.si][0]) reloadStage(r, r.st[r.si++][1]);
    if (A.reloading === r && t >= r.until) { A.ammo[r.w] = W[r.w].mag; A.reloading = null; render(); }
  }
  if (A.holding && W[A.cur].auto) shoot();
  if (A.cooking) {
    const p = Math.min(1, (t - A.cooking) / NADE.fuse), q = Math.round(p * 50) / 50;
    if (q !== shown.nade) { shown.nade = q; e.nade.style.setProperty('--p', q); }
    if (p >= 1) { A.cooking = 0; A.nades--; e.nade.classList.remove('cook'); H.onNade && H.onNade(); render(); }
  }
  if (A.healing) {
    const p = Math.min(1, (t - A.healing) / MED.time), q = Math.round(p * 50) / 50;
    if (q !== shown.med) { shown.med = q; e.med.style.setProperty('--p', q); }
    if (p >= 1) { A.healing = 0; A.meds--; e.med.classList.remove('cook'); sfx.heal(); H.onMed && H.onMed(); render(); }
  }
  const rp = A.reloading ? Math.round(Math.min(1, (t - A.reloading.t0) / A.reloading.d) * 60) / 60 : 0;
  if (rp !== shown.rr) { shown.rr = rp; e.rel.style.setProperty('--p', rp); e.rring.style.setProperty('--p', rp); }
  // crosshair bloom: opens while firing, settles back when you stop (frame-rate independent)
  if (A.bloom > 0) A.bloom = Math.max(0, A.bloom - (A.holding ? .0012 : .0036) * dt);
  const b = Math.round(A.bloom * 20) / 20;
  if (b !== bloomShown) { bloomShown = b; e.x.style.setProperty('--b', b); }
  compassStep();
}
export function cancelActions() {
  const e = els();
  A.holding = false; firePtrs.clear(); Z.reset(); A.cooking = 0; A.healing = 0; e.nade.classList.remove('cook'); e.med.classList.remove('cook');
  e.fire.classList.remove('down'); e.fire2 && e.fire2.classList.remove('down'); if (A.scoped) setScope(false);
  vm && vm.stopInspect && vm.stopInspect();
}

const KICK = [{ '--s': 3 }, { '--s': 1 }], KICK_O = { duration: 160, easing: 'ease-out' };
function kickX() { if (!document.body.classList.contains('gfx-saver')) fx(els().x, KICK, KICK_O); }

/* ---------------- ammo / weapon / items: DOM writes only on change ---------------- */
const R = { w: '', n: -1, rel: null, low: null, empty: null, nades: -1, meds: -1, pips: 0 };
export function render(force) {
  const e = els(), w = W[A.cur], n = A.ammo[A.cur], rel = !!(A.reloading && A.reloading.w === A.cur);
  if (force) { R.w = ''; R.n = -1; R.rel = null; R.low = null; R.empty = null; R.nades = -1; R.meds = -1; }
  if (R.w !== A.cur) {
    R.w = A.cur; R.n = -1;
    e.chip.innerHTML = `<span class="wi">${ICON[A.cur]}</span><span class="wd">${ORDER.map(x => `<i class="${x === A.cur ? 'on' : ''}"></i>`).join('')}</span>`;
    e.amM.textContent = '/' + w.mag; e.amW.innerHTML = ICON[A.cur];
    const k = Math.min(w.mag, 30); if (k !== R.pips) { R.pips = k; e.bar.innerHTML = '<i></i>'.repeat(k); }
    document.body.dataset.weapon = A.cur;
  }
  if (n !== R.n) {
    const k = R.pips, kids = e.bar.children, lo = Math.min(n, R.n < 0 ? 0 : R.n), hi = Math.min(k, Math.max(n, R.n < 0 ? k : R.n));
    for (let i = lo; i < hi; i++) kids[i].className = i < n ? '' : 'e';
    R.n = n; e.amC.textContent = n;
  }
  const low = !rel && n <= Math.ceil(w.mag * .25), empty = !rel && n === 0;
  if (low !== R.low) { R.low = low; e.ammo.classList.toggle('low', low); e.amC.classList.toggle('low', low); }
  if (rel !== R.rel) { R.rel = rel; e.play.classList.toggle('rel', rel); }
  if (empty !== R.empty) { R.empty = empty; e.play.classList.toggle('empty', empty); e.relp.classList.toggle('on', empty); }
  if (A.nades !== R.nades) { R.nades = A.nades; e.nadeN.textContent = A.nades; e.nade.classList.toggle('none', A.nades <= 0); }
  if (A.meds !== R.meds) { R.meds = A.meds; e.medN.textContent = A.meds; e.med.classList.toggle('none', A.meds <= 0); }
}

/* ---------------- phone motion: gun sway + bob, flick to reload ---------------- */
let lastFlick = 0;
addEventListener('devicemotion', e => {
  const r = e.rotationRate; if (!r || document.body.dataset.screen !== 'play') return;
  const a = e.acceleration;
  vm && vm.motion && vm.motion(r.alpha || 0, r.beta || 0, r.gamma || 0, a ? Math.hypot(a.x || 0, a.y || 0, a.z || 0) : 0);
  if (!settings.flick || A.reloading) return;
  const t = now();
  if (Math.abs(r.gamma || 0) > 420 && Math.abs(r.beta || 0) < 250 && t - lastFlick > 1200 && t - A.last > 300) { lastFlick = t; reload(); }
}, { passive: true });

/* ---------------- compass strip (rear-camera heading) ---------------- */
const PXD = 2;                                   // px per degree on the strip
let heading = NaN, absOri = false, hShown = 1e9, cmpW = 0, marks = [], marksDirty = false;
function onOri(e, abs) {
  if (e.alpha == null || (absOri && !abs)) return; if (abs) absOri = true;
  const d = Math.PI / 180, a = e.alpha * d, b = (e.beta || 0) * d, g = (e.gamma || 0) * d;
  const sa = Math.sin(a), ca = Math.cos(a), sb = Math.sin(b), sg = Math.sin(g), cg = Math.cos(g);
  // direction the back camera looks (device -Z) in earth axes (x east, y north)
  const ex = -(cg * sa * sb + ca * sg), ny = -(sa * sg - ca * cg * sb);
  if (Math.abs(ex) + Math.abs(ny) < .15) return;             // pointing straight up/down: heading undefined
  heading = (Math.atan2(ex, ny) / d + 360) % 360;
}
addEventListener('deviceorientationabsolute', e => onOri(e, true), { passive: true });
addEventListener('deviceorientation', e => onOri(e, false), { passive: true });
export const compassHeading = () => heading;
function buildCompass() {
  const e = els(); if (!e.cmp) return;
  if (!e.cmpR.childElementCount) {
    const N = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW']; let h = '';
    for (let d = -180; d <= 540; d += 45) h += `<b style="left:${(d + 180) * PXD}px"${d % 90 ? ' class="m"' : ''}>${N[(((d % 360) + 360) % 360) / 45]}</b>`;
    e.cmpR.innerHTML = h; e.cmpM.innerHTML = '<i></i>'.repeat(8);
    addEventListener('resize', () => { cmpW = 0; });
  }
  cmpW = 0; hShown = 1e9;
}
// markers on the strip: [{ b: bearing in degrees (same frame as the heading), c: css colour }], up to 8
export function compassMarks(list) { marks = list || []; marksDirty = true; }
function compassStep() {
  if (!isFinite(heading)) return;
  const e = els(); if (!e.cmp) return;
  if (!cmpW) { e.cmp.classList.add('on'); cmpW = e.cmp.clientWidth; hShown = 1e9; if (!cmpW) return; }   // measured once (and after a resize)
  if (Math.abs(heading - hShown) < .35 && !marksDirty) return;
  hShown = heading; marksDirty = false;
  e.cmpR.style.transform = `translate3d(${(cmpW / 2 - (heading + 180) * PXD).toFixed(1)}px,0,0)`;
  const n = Math.round(heading) % 360; if (e.cmpN._n !== n) { e.cmpN._n = n; e.cmpN.textContent = n; }
  const kids = e.cmpM.children;
  for (let i = 0; i < kids.length; i++) {
    const m = marks[i], k = kids[i];
    if (!m) { if (k._on) { k._on = false; k.style.opacity = 0; } continue; }
    const rel = ((m.b - heading + 540) % 360) - 180, x = cmpW / 2 + rel * PXD;
    k._on = true; k.style.opacity = Math.abs(rel) * PXD < cmpW / 2 - 4 ? 1 : 0; k.style.transform = `translate3d(${x.toFixed(1)}px,0,0)`;
    if (k._c !== m.c) { k._c = m.c; k.style.background = m.c; }
  }
}

/* ---------------- controls ---------------- */
const firePtrs = new Map();       // pointerId -> last x, y (both FIRE buttons share one trigger)
// half-screen controls (settings.ctl 'half', the default): touch the fire half to shoot, tap the aim half to aim
// (zones.js). The floating FIRE / AIM buttons are hidden then; every other button still works on its own.
export const ctlHalf = () => settings.ctl !== 'buttons';
const releaseTrigger = () => { if (!firePtrs.size && !Z.firing()) A.holding = false; };
const Z = createZones({
  fireDown: () => { ac(); A.holding = true; vm && vm.stopInspect && vm.stopInspect(); shoot(); },
  fireUp: releaseTrigger,
  pan: (dx, dy) => { if (padCb) padCb(dx, dy); },
  aimTap: () => { ac(); vm && vm.stopInspect && vm.stopInspect(); setScope(!A.scoped); }
});
// faint split line + icons for the first seconds of a match (half-screen mode only)
const HINT = [{ opacity: 0 }, { opacity: 1, offset: .08 }, { opacity: 1, offset: .78 }, { opacity: 0 }], HINT_O = { duration: 3600, easing: 'ease-out', fill: 'forwards' };
export function zoneHint() {
  const h = document.getElementById('zhint'); if (!h) return;
  if (!ctlHalf()) { if (h._fx) h._fx.cancel(); return; }
  fx(h, HINT, HINT_O);
}
export function bindControls() {
  const e = els();
  if (!e.chip.firstChild) e.chip.innerHTML = `<span class="wi">${ICON[A.cur || 'rifle']}</span>`;   // so the layout editor shows the icon before the first match
  const fireDown = (b, ev) => {
    ev.preventDefault(); ac(); try { b.setPointerCapture(ev.pointerId); } catch (x) { }
    firePtrs.set(ev.pointerId, { x: ev.clientX, y: ev.clientY }); b.classList.add('down');
    A.holding = true; vm && vm.stopInspect && vm.stopInspect(); shoot();
  };
  const fireMove = ev => {
    const p = firePtrs.get(ev.pointerId); if (!p) return;
    const dx = ev.clientX - p.x, dy = ev.clientY - p.y; p.x = ev.clientX; p.y = ev.clientY;
    if (padCb && (dx || dy)) padCb(dx, dy);
  };
  const fireUp = (b, ev) => { if (!firePtrs.delete(ev.pointerId)) return; b.classList.remove('down'); releaseTrigger(); };
  const zoneOk = () => ctlHalf() && document.body.dataset.screen === 'play' && !document.body.classList.contains('editing') && !e.pause.classList.contains('on');
  e.play.addEventListener('pointerdown', ev => {
    if (!zoneOk() || !Z.down(ev.pointerId, ev.target, ev.clientX, ev.clientY, ev.timeStamp, innerWidth, settings.lefty)) return;
    try { e.play.setPointerCapture(ev.pointerId); } catch (x) { }
  }, { passive: true });
  e.play.addEventListener('pointermove', ev => { Z.move(ev.pointerId, ev.clientX, ev.clientY); }, { passive: true });
  addEventListener('pointerup', ev => Z.up(ev.pointerId, ev.timeStamp, false), { passive: true });
  addEventListener('pointercancel', ev => Z.up(ev.pointerId, ev.timeStamp, true), { passive: true });
  e.play.addEventListener('lostpointercapture', ev => Z.up(ev.pointerId, ev.timeStamp, true), { passive: true });   // screen switched mid-touch
  for (const b of [e.fire, e.fire2]) {
    if (!b) continue;
    b.addEventListener('pointerdown', ev => fireDown(b, ev));
    b.addEventListener('pointermove', fireMove, { passive: true });
    for (const t of ['pointerup', 'pointercancel', 'lostpointercapture']) b.addEventListener(t, ev => fireUp(b, ev));
  }
  const tap = (b, fn) => b.addEventListener('pointerdown', ev => { ev.preventDefault(); ac(); fn(ev); });
  tap(e.aim, () => { vm && vm.stopInspect && vm.stopInspect(); setScope(!A.scoped); });
  tap(e.rel, () => reload());
  // weapon button: tap = next weapon, long-press = inspect the gun
  let lp = 0, lpFired = false, lpOn = false;
  e.chip.addEventListener('pointerdown', ev => {
    ev.preventDefault(); ac(); lpFired = false; lpOn = true; clearTimeout(lp);
    try { e.chip.setPointerCapture(ev.pointerId); } catch (x) { }
    lp = setTimeout(() => { lpFired = true; inspect(); vib(10); }, 450);
  });
  e.chip.addEventListener('pointerup', () => { clearTimeout(lp); if (lpOn && !lpFired) nextWeapon(); lpOn = false; });
  e.chip.addEventListener('pointercancel', () => { clearTimeout(lp); lpOn = false; });
  const nade = () => {
    if (!H.canAct || !H.canAct() || A.nades <= 0 || busy() || A.reloading) return;
    A.cooking = now(); shown.nade = -1; A.holding = false; sfx.pin(); e.nade.classList.add('cook'); H.onCook && H.onCook();
  };
  tap(e.nade, nade);
  tap(e.med, () => {
    if (!H.canAct || !H.canAct() || A.meds <= 0 || busy() || A.reloading || (H.canHeal && !H.canHeal())) return;
    A.healing = now(); shown.med = -1; A.holding = false; e.med.classList.add('cook');
  });
  addEventListener('keydown', ev => {
    if (document.body.dataset.screen !== 'play') return;
    if (ev.key === ' ' && !ev.repeat) { A.holding = true; shoot(); }
    if (ev.key === 'r') reload();
    if (ev.key === 'g') nade();
    if (ev.key === 'q') setScope(!A.scoped);
    if (ev.key === 'f') inspect();
    if ('1234'.includes(ev.key)) select(ORDER[+ev.key - 1]);
  });
  addEventListener('keyup', ev => { if (ev.key === ' ') A.holding = false; });
  applyLayout();
}

/* ---------------- feedback (called by solo.js and mp.js) ---------------- */
// hitMarker(kind): 'hit' white X, 'head' gold X, 'kill' big red X, 'shield' blue X (silent)
const HM = [{ opacity: 1, transform: 'rotate(45deg) scale(1.5)' }, { opacity: 1, transform: 'rotate(45deg) scale(1)', offset: .25 }, { opacity: 0, transform: 'rotate(45deg) scale(.9)' }];
export function hitMarker(kind = 'hit') {
  const e = els(), h = e.hitm; h.className = kind;
  fx(h, HM, { duration: kind === 'kill' ? 450 : 280, easing: 'ease-out' });
  if (kind !== 'shield') { e.x.classList.add('hit'); clearTimeout(e.x._ht); e.x._ht = setTimeout(() => e.x.classList.remove('hit'), 120); }
  if (kind !== 'shield') (kind === 'kill' ? sfx.kill : kind === 'head' ? sfx.head : sfx.hit)();   // shield: caller plays its own sound
  if (kind === 'kill') vib(30); else if (kind === 'head') vib(12);
}
const VIG = [{ opacity: 1 }, { opacity: 0 }], VIG_O = { duration: 500, easing: 'ease-out' };
const SHAKE = [{ transform: 'none' }, { transform: 'translate(-6px,3px)' }, { transform: 'translate(5px,-4px)' }, { transform: 'translate(-3px,2px)' }, { transform: 'translate(2px,-1px)' }, { transform: 'none' }];
export function hurt(big) {
  const e = els(); fx(e.vig, VIG, VIG_O);
  if (!document.body.classList.contains('gfx-saver')) fx(e.play, SHAKE, { duration: big ? 320 : 240 });
  sfx.hurt(); vib(big ? [90, 40, 90] : 60);
}
// damage direction: rad = where the damage came from, clockwise from straight ahead
// (0 = in front, PI/2 = right, -PI/2 = left, PI = behind). Each call shows a red wedge for 1 s (4 pooled wedges).
const wedges = []; let wi = 0;
export function damageFrom(rad, strength = 1) {
  const c = els().hurt; if (!c || !isFinite(rad)) return;
  if (!wedges.length) for (let i = 0; i < 4; i++) { const w = document.createElement('i'); w.style.opacity = 0; c.appendChild(w); wedges.push(w); }
  const w = wedges[wi++ % wedges.length], s = Math.max(.4, Math.min(1, strength));
  w.style.transform = `rotate(${rad}rad)`;
  fx(w, [{ opacity: s }, { opacity: s * .9, offset: .6 }, { opacity: 0 }], { duration: 1000, easing: 'ease-out', fill: 'forwards' });
}
let lastHp = -1;
// health bar (top-left, horizontal): scaleX transforms, a trailing ghost shows the damage just taken
export function setHp(hp, max = 100) {
  const e = els(), p = Math.max(0, Math.min(100, hp / max * 100)), n = Math.max(0, Math.ceil(hp));
  if (n !== shown.hp) { shown.hp = n; e.hpn.textContent = n; }
  if (p === lastHp) return;
  e.hpf.style.transform = `scaleX(${p / 100})`;
  if (e.hpg) {
    if (p >= lastHp || lastHp < 0) { e.hpg.style.transition = 'none'; e.hpg.style.transform = `scaleX(${p / 100})`; requestAnimationFrame(() => { e.hpg.style.transition = ''; }); }
    else e.hpg.style.transform = `scaleX(${p / 100})`;
  }
  lastHp = p;
  sfx.heartbeat(p > 0 && p <= 30);
  e.hp.classList.toggle('low', p <= 30); e.hp.classList.toggle('mid', p > 30 && p <= 55);
  if (e.lowhp) { e.lowhp.classList.toggle('on', p > 0 && p <= 30); e.lowhp.classList.toggle('crit', p > 0 && p <= 15); }
}
// kill feed line (html is built by the caller from escaped names + ICON svgs); 4 lines max
export function feed(html) {
  const f = els().feed, d = document.createElement('div'); d.innerHTML = html; f.prepend(d);
  while (f.children.length > 4) f.lastChild.remove(); setTimeout(() => d.classList.add('out'), 4200); setTimeout(() => d.remove(), 4700);
}
// banner(big, small, ms, kind): kind '' (cyan) or 'warn' (amber, e.g. boss incoming). In multiplayer only the big word shows.
export function banner(big, small = '', ms = 1800, kind = '') {
  const b = els().banner; b.innerHTML = `${big ? `<b>${big}</b>` : ''}${small ? `<span>${small}</span>` : ''}`;
  b.className = kind; if (!big && !small) { if (b._fx) b._fx.cancel(); return; }
  fx(b, [{ opacity: 0, transform: 'scale(1.25)' }, { opacity: 1, transform: 'none', offset: .1 }, { opacity: 1, transform: 'none', offset: .85 }, { opacity: 0, transform: 'none' }],
    { duration: Math.max(700, ms), easing: 'ease-out', fill: 'forwards' });
}
// wave(n, sub): standard wave intro banner
export const wave = (n, sub = '') => banner('WAVE ' + n, sub, 2000);
// kill(name, {head}): killcam-style elimination banner under the crosshair; counts quick multi-kills itself
let streak = 0, streakT = 0;
const STREAK = ['', '', 'DOUBLE', 'TRIPLE', 'MULTI', 'RAMPAGE'];
const KC = [{ opacity: 0, transform: 'translateX(-50%) scaleX(.2)' }, { opacity: 1, transform: 'translateX(-50%) scaleX(1.06)', offset: .08 }, { opacity: 1, transform: 'translateX(-50%) scaleX(1)', offset: .14 }, { opacity: 1, transform: 'translateX(-50%)', offset: .82 }, { opacity: 0, transform: 'translateX(-50%) translateY(-10px)' }];
export function kill(name = '', o = {}) {
  const e = els(), k = e.kconf; if (!k) return;
  const t = now(); streak = t - streakT < 4000 ? streak + 1 : 1; streakT = t;
  k.classList.toggle('head', !!o.head);
  e.ki.innerHTML = o.head ? ICON.head : ICON.skull;
  e.kn.textContent = name || '';
  e.ks.textContent = streak > 1 ? '×' + streak : ''; e.ks.dataset.w = STREAK[Math.min(streak, STREAK.length - 1)];
  fx(k, KC, { duration: 1700, easing: 'ease-out', fill: 'forwards' });
}
// notify(text, kind, ms, icon): small HUD notice above the ammo. kind: '' | 'ok' | 'warn' | 'bad'; icon: a key of ICON
export function notify(text, kind = '', ms = 2200, icon = '') {
  const c = els().note; if (!c) return;
  const d = document.createElement('div'); if (kind) d.className = kind;
  if (icon && ICON[icon]) d.innerHTML = `<span class="ni">${ICON[icon]}</span>`;
  d.appendChild(document.createTextNode(text));
  c.appendChild(d); while (c.children.length > 3) c.firstChild.remove();
  setTimeout(() => d.classList.add('out'), ms); setTimeout(() => d.remove(), ms + 450);
}
// floating damage numbers (pooled; transform-only animation)
const pool = [];
export function floatText(x, y, text, cls = '') {
  let d = pool.find(p => !p._busy);
  if (!d) { if (pool.length >= 12) return null; d = document.createElement('div'); els().floats.appendChild(d); pool.push(d); }
  d._busy = true; d._tok = 0; d.textContent = text; d.className = 'ft ' + cls; d.style.visibility = '';
  d.style.translate = `${x | 0}px ${y | 0}px`;                 // position (solo moves it to follow the robot); the animation only scales and lifts
  const T = 'translate(-50%,-50%)';
  const a = fx(d, [{ opacity: 1, transform: T + ' scale(1.4)' }, { opacity: 1, transform: T + ' translateY(-20%) scale(1)', offset: .2 }, { opacity: 0, transform: T + ' translateY(-120%) scale(.95)' }], { duration: 800, easing: 'ease-out', fill: 'forwards' });
  if (a) a.onfinish = () => { d._busy = false; d._tok = -1; }; else d._busy = false;
  return d;
}
export function setFlick(on) { settings.flick = on; saveSettings(); }

// top-centre counters for multiplayer as icons + numbers (write only on change)
let tcKey = '';
export function aliveTag(n) { const k = 'a' + n; if (k === tcKey) return; tcKey = k; els().tc.innerHTML = `<span class="ti">${ICON.person}</span>${n | 0}`; }
export function teamTag(a, b, ca, cb) {
  const k = `t${a}|${b}|${ca}|${cb}`; if (k === tcKey) return; tcKey = k;
  els().tc.innerHTML = `<b class="tm" style="--c:${esc(ca)}">${a | 0}</b><span class="vs"></span><b class="tm" style="--c:${esc(cb)}">${b | 0}</b>`;
}
