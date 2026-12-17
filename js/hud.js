// Weapons + the shared 2-thumb controls used by solo and multiplayer (landscape).
import { $, esc, settings, saveSettings } from './ui.js';
import { sfx, vib, ac } from './audio.js';

export const W = {
  rifle:   { name: 'AR-7',     mag: 30, rate: 105,  reload: 2000, auto: true,  mp: 10,   solo: 20,  spread: .012, kick: .5 },
  shotgun: { name: 'BREACHER', mag: 6,  rate: 750,  reload: 2400, auto: false, mp: 30,  solo: 14,  spread: .06, pellets: 8, kick: 1.4 },
  sniper:  { name: 'LONGSHOT', mag: 5,  rate: 1300, reload: 2700, auto: false, mp: 70, solo: 150, spread: 0,   kick: 2, scope: true }
};
export const ORDER = ['rifle', 'shotgun', 'sniper'];
export const NADE = { mp: 60, solo: 130, radius: 6.5, fuse: 1500 };
export const MED = { heal: 50, time: 2500 };
export const ICON = {
  rifle: '<svg viewBox="0 0 120 40"><path d="M4 16h14l4-4h40l2-4h10v4h30v6h8v5H86l-4 4H70l-6 13H52l4-13H40l-3 6H25l3-6h-8l-4 4H4z" fill="currentColor"/></svg>',
  shotgun: '<svg viewBox="0 0 120 40"><path d="M3 18h12l6-5h30v-3h62v8h4v5H70l-3 3H56l-8 13H36l7-13H22l-6 5H3z" fill="currentColor"/><rect x="58" y="20" width="22" height="5" rx="2" fill="currentColor"/></svg>',
  sniper: '<svg viewBox="0 0 120 40"><path d="M2 20h10l6-5h22v-2h4v2h70v5h4v4H72l-3 3H60l-6 12H44l5-12H30l-5 4H2z" fill="currentColor"/><rect x="40" y="5" width="28" height="7" rx="3" fill="currentColor"/></svg>',
  nade: '<svg viewBox="0 0 40 40"><ellipse cx="20" cy="24" rx="11" ry="12" fill="currentColor"/><rect x="15" y="8" width="10" height="7" rx="2" fill="currentColor"/><path d="M25 10q8-2 7 8" stroke="currentColor" stroke-width="2.5" fill="none"/></svg>'
};

const A = { cur: 'rifle', ammo: {}, reloading: null, last: 0, holding: false, nades: 3, meds: 1, cooking: 0, healing: 0, scoped: false, bloom: 0 };
let bloomShown = -1;
let H = {}, vm = null, vmOwn = null, vmShared = null, vmP = null;
export const arsenal = A;

// 3D gun in hand. Solo draws it inside its own renderer (one GPU context = less battery); multiplayer uses #gunc.
export async function startGun(shared) {
  const m = await import('./gun3d.js');
  if (shared) { vmShared = vmShared || m.createViewmodel(null, { shared: true }); vm = vmShared; $('#gunc').style.display = 'none'; }
  else { vmOwn = vmOwn || m.createViewmodel($('#gunc')); vm = vmOwn; $('#gunc').style.display = ''; }
  vm.setWeapon(A.cur); vm.start(); return vm;
}
export const viewmodel = () => vm;
export const viewmodelReady = () => vmP;
export function stopGun() { if (vm) vm.stop(); }
export const gunMuzzle = () => vm ? vm.muzzleNDC() : { x: .35, y: -.45 };

export function initHud(hooks) {
  H = hooks;
  A.cur = 'rifle'; A.reloading = null; A.holding = false; A.cooking = 0; A.healing = 0; A.scoped = false;
  ORDER.forEach(w => A.ammo[w] = W[w].mag);
  A.nades = hooks.nades ?? 3; A.meds = hooks.meds ?? 1;
  A.bloom = 0; bloomShown = -1; resetFx();
  render(); setScope(false); vmP = startGun(!!hooks.shared);
}
// clear every transient HUD effect (new match / respawn screen)
function resetFx() {
  ['#lowhp', '#vig', '#kconf', '#hitm'].forEach(s => { const e = $(s); if (e) e.className = ''; });
  const hd = $('#hurtdir'); if (hd) hd.innerHTML = '';
  const hn = $('#hnote'); if (hn) hn.innerHTML = '';
  lastHp = -1; streak = 0;
}
export function refill(nades, meds) { ORDER.forEach(w => A.ammo[w] = W[w].mag); A.reloading = null; if (nades != null) A.nades = nades; if (meds != null) A.meds = meds; render(); }
export function addItems(n = 0, m = 0) { A.nades += n; A.meds += m; render(); }

const busy = () => A.cooking || A.healing;
function shoot() {
  const w = W[A.cur], t = performance.now();
  if (!H.canAct || !H.canAct()) return;
  if (A.reloading || busy()) return;
  if (t - A.last < w.rate) return;
  if (A.ammo[A.cur] <= 0) { sfx.empty(); reload(); return; }
  A.last = t; A.ammo[A.cur]--;
  sfx[A.cur](); vib(A.cur === 'rifle' ? 12 : 35);
  vm && vm.fire(w.kick); kickX(); A.bloom = Math.min(1, A.bloom + .18 + w.kick * .22);
  H.onFire && H.onFire(A.cur);
  if (A.ammo[A.cur] === 0) reload(); else render();
}
export function reload() {
  if (A.reloading || busy() || A.ammo[A.cur] === W[A.cur].mag) return;
  if (A.scoped) setScope(false);
  A.reloading = { w: A.cur, until: performance.now() + W[A.cur].reload }; sfx.reload(); vm && vm.reload(W[A.cur].reload); render();
}
export function select(w) {
  if (w === A.cur || busy()) return;
  A.cur = w; A.reloading = null; A.holding = false; if (A.scoped) setScope(false); sfx.swap(); vm && vm.setWeapon(w); render();
  H.onSwap && H.onSwap(w);
}
const nextWeapon = () => select(ORDER[(ORDER.indexOf(A.cur) + 1) % ORDER.length]);
export function setScope(on) {
  A.scoped = on; document.body.classList.toggle('scoped', on && A.cur === 'sniper'); document.body.classList.toggle('ads', on);
  $('#fAim').classList.toggle('sel', on); vm && vm.ads(on && A.cur !== 'sniper'); H.onScope && H.onScope(on);
}
export function tick() {
  const t = performance.now();
  if (A.reloading && t >= A.reloading.until) { A.ammo[A.reloading.w] = W[A.reloading.w].mag; A.reloading = null; render(); }
  if (A.holding && W[A.cur].auto) shoot();
  if (A.cooking) {
    const p = Math.min(1, (t - A.cooking) / NADE.fuse); $('#fNade').style.setProperty('--p', p);
    if (p >= 1) { A.cooking = 0; A.nades--; $('#fNade').classList.remove('cook'); H.onNade && H.onNade(); render(); }
  }
  if (A.healing) {
    const p = Math.min(1, (t - A.healing) / MED.time); $('#fMed').style.setProperty('--p', p);
    if (p >= 1) { A.healing = 0; A.meds--; $('#fMed').classList.remove('cook'); sfx.heal(); H.onMed && H.onMed(); render(); }
  }
  const r = A.reloading ? 1 - (A.reloading.until - t) / W[A.reloading.w].reload : 0;
  $('#fReload').style.setProperty('--p', r); if (A.reloading) $('#rring').style.setProperty('--p', r);
  // crosshair bloom: opens while firing, settles back when you stop
  if (A.bloom > 0) A.bloom = Math.max(0, A.bloom - (A.holding ? .02 : .06));
  const b = Math.round(A.bloom * 20) / 20;
  if (b !== bloomShown) { bloomShown = b; $('#xhair').style.setProperty('--b', b); }
}
export function cancelActions() { A.holding = false; A.cooking = 0; A.healing = 0; $('#fNade').classList.remove('cook'); $('#fMed').classList.remove('cook'); $('#fFire').classList.remove('down'); if (A.scoped) setScope(false); }

function kickX() { const c = $('#xhair'); c.classList.remove('kick'); void c.offsetWidth; c.classList.add('kick'); }
export function render() {
  const w = W[A.cur], n = A.ammo[A.cur], rel = A.reloading && A.reloading.w === A.cur;
  const low = !rel && n <= Math.ceil(w.mag * .25);
  $('#ammoN').innerHTML = rel ? '<span class="rl">RELOADING</span>' : `${n}<small>/${w.mag}</small>`;
  $('#ammoN').classList.toggle('low', low); $('#ammo').classList.toggle('low', low);
  const play = $('#play'); play.classList.toggle('rel', !!rel); play.classList.toggle('empty', !rel && n === 0);
  $('#ammoBar').innerHTML = Array.from({ length: Math.min(w.mag, 30) }, (_, i) => `<i class="${i < (rel ? 0 : n) ? '' : 'e'}"></i>`).join('');
  $('#wchip').innerHTML = `<span class="wi">${ICON[A.cur]}</span><b>${w.name}</b>`;
  $('#relp').classList.toggle('on', !rel && n === 0);
  $('#fNade .cnt').textContent = A.nades; $('#fNade').disabled = A.nades <= 0;
  $('#fMed .cnt').textContent = A.meds; $('#fMed').disabled = A.meds <= 0;
  document.body.dataset.weapon = A.cur;
}

// flick the phone upward to reload (a sharp tilt of the gun barrel)
let lastFlick = 0;
addEventListener('devicemotion', e => {
  const r = e.rotationRate; if (!r || document.body.dataset.screen !== 'play') return;
  vm && vm.swayBy((r.beta || 0) / 300, (r.gamma || 0) / 300);
  if (!settings.flick || A.reloading) return;
  const now = performance.now();
  if (Math.abs(r.gamma || 0) > 420 && Math.abs(r.beta || 0) < 250 && now - lastFlick > 1200 && now - A.last > 300) { lastFlick = now; reload(); }
});

export function bindControls() {
  const fire = $('#fFire');
  fire.addEventListener('pointerdown', e => { e.preventDefault(); ac(); try { fire.setPointerCapture(e.pointerId); } catch (x) { } A.holding = true; shoot(); fire.classList.add('down'); });
  const up = () => { A.holding = false; fire.classList.remove('down'); };
  fire.addEventListener('pointerup', up); fire.addEventListener('pointercancel', up); fire.addEventListener('lostpointercapture', up);
  $('#fAim').addEventListener('pointerdown', e => { e.preventDefault(); ac(); setScope(!A.scoped); });
  $('#fReload').onclick = () => reload();
  $('#wchip').onclick = () => nextWeapon();
  $('#fNade').onclick = () => {
    if (!H.canAct || !H.canAct() || A.nades <= 0 || busy()) return;
    A.cooking = performance.now(); A.holding = false; sfx.pin(); $('#fNade').classList.add('cook'); H.onCook && H.onCook();
  };
  $('#fMed').onclick = () => {
    if (!H.canAct || !H.canAct() || A.meds <= 0 || busy() || (H.canHeal && !H.canHeal())) return;
    A.healing = performance.now(); A.holding = false; $('#fMed').classList.add('cook');
  };
  addEventListener('keydown', e => {
    if (document.body.dataset.screen !== 'play') return;
    if (e.key === ' ' && !e.repeat) { A.holding = true; shoot(); }
    if (e.key === 'r') reload(); if (e.key === 'g') $('#fNade').click(); if (e.key === 'q') setScope(!A.scoped);
    if ('123'.includes(e.key)) select(ORDER[+e.key - 1]);
  });
  addEventListener('keyup', e => { if (e.key === ' ') A.holding = false; });
}

// ---------------- feedback (called by solo.js and mp.js) ----------------
// hitMarker(kind): 'hit' white X, 'head' gold X, 'kill' big red X, 'shield' blue X (silent)
export function hitMarker(kind = 'hit') {
  const h = $('#hitm'); h.className = kind; void h.offsetWidth; h.classList.add('on');
  const x = $('#xhair'); if (x && kind !== 'shield') { x.classList.add('hit'); clearTimeout(x._ht); x._ht = setTimeout(() => x.classList.remove('hit'), 120); }
  if (kind !== 'shield') (kind === 'kill' ? sfx.kill : kind === 'head' ? sfx.head : sfx.hit)();   // shield: caller plays its own sound
  if (kind === 'kill') vib(30); else if (kind === 'head') vib(12);
}
export function hurt(big) {
  const v = $('#vig'); v.classList.remove('on'); void v.offsetWidth; v.classList.add('on');
  if (!document.body.classList.contains('gfx-saver')) { document.body.classList.remove('shake'); void document.body.offsetWidth; document.body.classList.add('shake'); }
  sfx.hurt(); vib(big ? [90, 40, 90] : 60);
}
// damage direction: rad = where the damage came from, clockwise from straight ahead
// (0 = in front, PI/2 = right, -PI/2 = left, PI = behind). Each call shows a red wedge for 1 s.
export function damageFrom(rad, strength = 1) {
  const c = $('#hurtdir'); if (!c || !isFinite(rad)) return;
  while (c.children.length >= 4) c.firstChild.remove();
  const i = document.createElement('i'); i.style.transform = `rotate(${rad}rad)`; i.style.opacity = Math.max(.4, Math.min(1, strength));
  c.appendChild(i); setTimeout(() => i.remove(), 1050);
}
let lastHp = -1;
export function setHp(hp, max = 100) {
  const p = Math.max(0, Math.min(100, hp / max * 100));
  $('#hpf').style.height = p + '%'; $('#hpn').textContent = Math.max(0, Math.ceil(hp));
  const g = $('#hpg'); if (g) { if (p >= lastHp || lastHp < 0) { g.style.transition = 'none'; g.style.height = p + '%'; void g.offsetWidth; g.style.transition = ''; } else g.style.height = p + '%'; }
  lastHp = p;
  $('#hp').classList.toggle('low', p <= 30); $('#hp').classList.toggle('mid', p > 30 && p <= 55);
  const lv = $('#lowhp'); if (lv) { lv.classList.toggle('on', p > 0 && p <= 30); lv.classList.toggle('crit', p > 0 && p <= 15); }
}
export function feed(html) {
  const f = $('#feed'), d = document.createElement('div'); d.innerHTML = html; f.prepend(d);
  while (f.children.length > 4) f.lastChild.remove(); setTimeout(() => d.classList.add('out'), 4200); setTimeout(() => d.remove(), 4700);
}
// banner(big, small, ms, kind): kind '' (cyan) or 'warn' (amber, e.g. boss incoming)
export function banner(big, small = '', ms = 1800, kind = '') {
  const b = $('#banner'); b.innerHTML = `${big ? `<b>${big}</b>` : ''}${small ? `<span>${small}</span>` : ''}`;
  b.className = kind; b.style.setProperty('--bd', Math.max(700, ms) + 'ms');
  void b.offsetWidth; b.classList.add('on'); clearTimeout(b._t); b._t = setTimeout(() => b.classList.remove('on'), ms);
}
// wave(n, sub): standard wave intro banner
export const wave = (n, sub = '') => banner('WAVE ' + n, sub, 2000);
// kill(name, {head}): kill confirmation under the crosshair; counts quick multi-kills itself
let streak = 0, streakT = 0;
const STREAK = ['', '', 'DOUBLE KILL', 'TRIPLE KILL', 'MULTI KILL', 'RAMPAGE'];
export function kill(name = '', o = {}) {
  const k = $('#kconf'); if (!k) return;
  const t = performance.now(); streak = t - streakT < 4000 ? streak + 1 : 1; streakT = t;
  const st = STREAK[Math.min(streak, STREAK.length - 1)];
  k.querySelector('b').innerHTML = `${o.head ? 'HEADSHOT' : 'ELIMINATED'}${name ? ' · ' + esc(name) : ''}${st ? `<small>${st}</small>` : ''}`;
  k.className = o.head ? 'head' : ''; void k.offsetWidth; k.classList.add('on');
}
// notify(text, kind, ms): small HUD notice above the weapon panel. kind: '' | 'ok' | 'warn' | 'bad'
export function notify(text, kind = '', ms = 2200) {
  const c = $('#hnote'); if (!c) return;
  const d = document.createElement('div'); d.textContent = text; if (kind) d.className = kind;
  c.appendChild(d); while (c.children.length > 3) c.firstChild.remove();
  setTimeout(() => d.classList.add('out'), ms); setTimeout(() => d.remove(), ms + 450);
}
const pool = [];
export function floatText(x, y, text, cls = '') {
  let d = pool.find(e => !e._busy);
  if (!d) { d = document.createElement('div'); d.className = 'ft'; $('#floats').appendChild(d); pool.push(d); }
  d._busy = true; d.textContent = text; d.className = 'ft ' + cls; d.style.left = x + 'px'; d.style.top = y + 'px';
  void d.offsetWidth; d.classList.add('go'); setTimeout(() => { d._busy = false; d.classList.remove('go'); }, 800);
}
export function setFlick(on) { settings.flick = on; saveSettings(); }
