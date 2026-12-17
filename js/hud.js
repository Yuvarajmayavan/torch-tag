// Weapons + the shared on-screen controls used by solo and multiplayer.
import { $, $$ } from './ui.js';
import { sfx, vib, ac } from './audio.js';

export const W = {
  rifle:   { name: 'AR-7',     mag: 30, rate: 105,  reload: 2000, auto: true,  mp: 9,   solo: 20,  spread: .012, kick: .5 },
  shotgun: { name: 'BREACHER', mag: 6,  rate: 750,  reload: 2400, auto: false, mp: 34,  solo: 14,  spread: .06, pellets: 8, kick: 1.4 },
  sniper:  { name: 'LONGSHOT', mag: 5,  rate: 1300, reload: 2700, auto: false, mp: 100, solo: 150, spread: 0,   kick: 2, scope: true }
};
export const ORDER = ['rifle', 'shotgun', 'sniper'];
export const NADE = { mp: 60, solo: 130, radius: 6.5, fuse: 1500 };
export const MED = { heal: 50, time: 2500 };

export const ICON = {
  rifle: '<svg viewBox="0 0 120 40"><path d="M4 16h14l4-4h40l2-4h10v4h30v6h8v5H86l-4 4H70l-6 13H52l4-13H40l-3 6H25l3-6h-8l-4 4H4z" fill="currentColor"/></svg>',
  shotgun: '<svg viewBox="0 0 120 40"><path d="M3 18h12l6-5h30v-3h62v8h4v5H70l-3 3H56l-8 13H36l7-13H22l-6 5H3z" fill="currentColor"/><rect x="58" y="20" width="22" height="5" rx="2" fill="currentColor"/></svg>',
  sniper: '<svg viewBox="0 0 120 40"><path d="M2 20h10l6-5h22v-2h4v2h70v5h4v4H72l-3 3H60l-6 12H44l5-12H30l-5 4H2z" fill="currentColor"/><rect x="40" y="5" width="28" height="7" rx="3" fill="currentColor"/><rect x="47" y="12" width="3" height="4" fill="currentColor"/><rect x="58" y="12" width="3" height="4" fill="currentColor"/></svg>',
  nade: '<svg viewBox="0 0 40 40"><ellipse cx="20" cy="24" rx="11" ry="12" fill="currentColor"/><rect x="15" y="8" width="10" height="7" rx="2" fill="currentColor"/><path d="M25 10q8-2 7 8" stroke="currentColor" stroke-width="2.5" fill="none"/><path d="M11 22h18M11 28h18M20 13v22" stroke="#0007" stroke-width="2"/></svg>',
  med: '<svg viewBox="0 0 40 40"><rect x="5" y="9" width="30" height="24" rx="5" fill="currentColor"/><path d="M20 14v14M13 21h14" stroke="#0009" stroke-width="5" stroke-linecap="round"/></svg>',
  scope: '<svg viewBox="0 0 40 40"><circle cx="20" cy="20" r="13" stroke="currentColor" stroke-width="3" fill="none"/><path d="M20 3v10M20 27v10M3 20h10M27 20h10" stroke="currentColor" stroke-width="3"/></svg>',
  reload: '<svg viewBox="0 0 40 40"><path d="M31 14a13 13 0 1 0 2 10" stroke="currentColor" stroke-width="4" fill="none" stroke-linecap="round"/><path d="M33 5v11H22z" fill="currentColor"/></svg>'
};

const A = { cur: 'rifle', ammo: {}, reloading: null, last: 0, holding: false, nades: 3, meds: 1, cooking: 0, healing: 0, scoped: false };
let H = {};             // hooks from the active mode
export const arsenal = A;

export function initHud(hooks) {
  H = hooks;
  A.cur = 'rifle'; A.reloading = null; A.holding = false; A.cooking = 0; A.healing = 0; A.scoped = false;
  ORDER.forEach(w => A.ammo[w] = W[w].mag);
  A.nades = hooks.nades ?? 3; A.meds = hooks.meds ?? 1;
  render(); setScope(false);
}
export function refill(nades, meds) { ORDER.forEach(w => A.ammo[w] = W[w].mag); A.reloading = null; if (nades != null) A.nades = nades; if (meds != null) A.meds = meds; render(); }
export function addItems(n = 0, m = 0) { A.nades += n; A.meds += m; render(); }

function busy() { return A.cooking || A.healing; }
function shoot() {
  const w = W[A.cur], t = performance.now();
  if (!H.canAct || !H.canAct()) return;
  if (A.reloading || busy()) return;
  if (t - A.last < w.rate) return;
  if (A.ammo[A.cur] <= 0) { sfx.empty(); reload(); return; }
  A.last = t; A.ammo[A.cur]--;
  sfx[A.cur](); vib(A.cur === 'rifle' ? 12 : 35);
  kick(w.kick); H.onFire && H.onFire(A.cur);
  if (A.ammo[A.cur] === 0) reload(); else render();
}
export function reload() {
  if (A.reloading || A.ammo[A.cur] === W[A.cur].mag) return;
  if (A.scoped) setScope(false);
  A.reloading = { w: A.cur, until: performance.now() + W[A.cur].reload }; sfx.reload(); render();
}
export function select(w) {
  if (w === A.cur || busy()) return;
  A.cur = w; A.reloading = null; A.holding = false; if (A.scoped) setScope(false); sfx.swap(); render();
  H.onSwap && H.onSwap(w);
}
export function setScope(on) {
  A.scoped = on; document.body.classList.toggle('scoped', on && A.cur === 'sniper'); document.body.classList.toggle('ads', on);
  $('#fScope').classList.toggle('sel', on); H.onScope && H.onScope(on);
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
  // reload ring on the fire button
  const rb = $('#fFire');
  if (A.reloading) rb.style.setProperty('--r', 1 - (A.reloading.until - t) / W[A.reloading.w].reload); else rb.style.setProperty('--r', 0);
}
export function cancelActions() { A.holding = false; A.cooking = 0; A.healing = 0; $('#fNade').classList.remove('cook'); $('#fMed').classList.remove('cook'); if (A.scoped) setScope(false); }

function kick(k) {
  const g = $('#gunv'); g.style.setProperty('--k', k); g.classList.remove('kick'); void g.offsetWidth; g.classList.add('kick');
  const c = $('#xhair'); c.classList.remove('kick'); void c.offsetWidth; c.classList.add('kick');
}
export function render() {
  $('#wbar').innerHTML = ORDER.map(w => {
    const r = A.reloading && A.reloading.w === w;
    return `<button class="wslot${w === A.cur ? ' sel' : ''}" data-w="${w}" aria-label="${W[w].name}"><span class="wi">${ICON[w]}</span><span class="wn">${W[w].name}</span><span class="wa">${r ? 'RELOAD' : A.ammo[w] + '<small>/' + W[w].mag + '</small>'}</span></button>`;
  }).join('');
  $('#fNade .cnt').textContent = A.nades; $('#fNade').disabled = A.nades <= 0;
  $('#fMed .cnt').textContent = A.meds; $('#fMed').disabled = A.meds <= 0;
  $('#fScope').style.display = '';
  document.body.dataset.weapon = A.cur;
}

// controls
export function bindControls() {
  const fire = $('#fFire');
  fire.addEventListener('pointerdown', e => { e.preventDefault(); ac(); fire.setPointerCapture(e.pointerId); A.holding = true; shoot(); fire.classList.add('down'); });
  const up = () => { A.holding = false; fire.classList.remove('down'); };
  fire.addEventListener('pointerup', up); fire.addEventListener('pointercancel', up); fire.addEventListener('lostpointercapture', up);
  $('#wbar').addEventListener('click', e => { const b = e.target.closest('.wslot'); if (b) select(b.dataset.w); });
  $('#fReload').onclick = () => reload();
  $('#fScope').onclick = () => setScope(!A.scoped);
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

// feedback
export function hitMarker(kind = 'hit') {
  const h = $('#hitm'); h.className = kind; void h.offsetWidth; h.classList.add('on');
  (kind === 'kill' ? sfx.kill : kind === 'head' ? sfx.head : sfx.hit)();
}
export function hurt(big) {
  const v = $('#vig'); v.classList.remove('on'); void v.offsetWidth; v.classList.add('on');
  document.body.classList.remove('shake'); void document.body.offsetWidth; document.body.classList.add('shake');
  sfx.hurt(); vib(big ? [90, 40, 90] : 60);
}
export function setHp(hp, max = 100) {
  const p = Math.max(0, hp / max * 100);
  $('#hpf').style.width = p + '%'; $('#hpn').textContent = Math.max(0, Math.ceil(hp));
  $('#hp').classList.toggle('low', p <= 30);
}
export function feed(html) {
  const f = $('#feed'), d = document.createElement('div'); d.innerHTML = html; f.prepend(d);
  while (f.children.length > 5) f.lastChild.remove(); setTimeout(() => d.classList.add('out'), 4200); setTimeout(() => d.remove(), 4700);
}
export function banner(big, small = '', ms = 1800) {
  const b = $('#banner'); b.innerHTML = `<b>${big}</b>${small ? `<span>${small}</span>` : ''}`;
  b.classList.remove('on'); void b.offsetWidth; b.classList.add('on'); clearTimeout(b._t); b._t = setTimeout(() => b.classList.remove('on'), ms);
}
const pool = [];
export function floatText(x, y, text, cls = '') {
  let d = pool.find(e => !e._busy);
  if (!d) { d = document.createElement('div'); d.className = 'ft'; $('#floats').appendChild(d); pool.push(d); }
  d._busy = true; d.textContent = text; d.className = 'ft ' + cls; d.style.left = x + 'px'; d.style.top = y + 'px';
  void d.offsetWidth; d.classList.add('go'); setTimeout(() => { d._busy = false; d.classList.remove('go'); }, 800);
}
