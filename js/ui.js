export const $ = s => document.querySelector(s);
export const $$ = s => [...document.querySelectorAll(s)];
export const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
export const sleep = ms => new Promise(r => setTimeout(r, ms));
export const fmt = ms => { ms = Math.max(0, ms); const s = Math.ceil(ms / 1000); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); };

let tt;
// kind: '' (info), 'err' or 'ok' — only changes the accent colour
export function toast(t, ms = 2600, kind = '') {
  if (!kind && /blocked|not found|problem|failed|could not|disconnected|not supported|no flash|camera is off/i.test(t)) kind = 'err';
  const e = $('#toast'); e.textContent = t; e.className = 'on' + (kind ? ' ' + kind : '');
  clearTimeout(tt); tt = setTimeout(() => e.classList.remove('on'), ms);
}

// screen switch with a short cross-fade (the old screen stays visible ~200 ms while it fades out)
export function show(id) {
  const prev = document.querySelector('.screen.on');
  $$('.screen').forEach(s => { s.classList.toggle('on', s.id === id); if (s.id === id) s.classList.remove('out'); });
  if (prev && prev.id !== id && !document.body.classList.contains('gfx-saver')) {
    prev.classList.add('out'); clearTimeout(prev._outT); prev._outT = setTimeout(() => prev.classList.remove('out'), 220);
  }
  document.body.dataset.screen = id;
}

/* ---------- dialog: errors and choices that need a decision ----------
   notice(title, text, { kind:'err', tag, ok:'OK', alt:'Cancel', onOk, onAlt, html }) */
export function notice(title, text, o = {}) {
  const box = $('#dlgBox'), d = $('#dlg');
  box.className = 'box card brk' + (o.kind ? ' ' + o.kind : '');
  box.innerHTML = `<span class="k">${o.kind === 'err' ? 'PROBLEM' : esc(o.tag || 'NOTICE')}</span><h2>${esc(title)}</h2>${o.html || `<p>${esc(text)}</p>`}<div class="acts">${o.alt ? `<button class="ghost" data-a="alt">${esc(o.alt)}</button>` : ''}<button data-a="ok">${esc(o.ok || 'OK')}</button></div>`;
  d.classList.add('on');
  box.querySelectorAll('[data-a]').forEach(b => b.onclick = () => { d.classList.remove('on'); (b.dataset.a === 'ok' ? o.onOk : o.onAlt)?.(); });
  setTimeout(() => box.querySelector('[data-a=ok]')?.focus(), 50);
}
export const closeNotice = () => $('#dlg').classList.remove('on');

/* ---------- loading screen ----------
   const L = loading('SURVIVAL', 'SOLO'); L.step(.4, 'Loading robots'); L.fail('msg', retryFn, backFn); L.done(); */
const TIPS = [
  ['AIM', 'Turn your whole body to aim. The robots are placed around you in the room.'],
  ['HEADSHOTS', 'A gold hit marker means a headshot. Heads take more than double damage.'],
  ['RELOAD', 'Flick the phone up quickly to reload without touching the screen.'],
  ['SHIELDS', 'A blue bubble is a shield. Break it first, then the robot takes damage.'],
  ['WASPS', 'Orange wasps fly straight at you and explode. Shoot them early.'],
  ['MEDKIT', 'Healing takes 2.5 seconds. Use it between waves.'],
  ['SNIPER', 'Tap AIM with the LONGSHOT to look through the scope.'],
  ['BATTERY', 'Settings > Graphics > Battery saver if your phone gets warm.']
];
let ldT = 0, ldHide = 0;
export function loading(title, kind = 'LOADING') {
  const el = $('#loader'), bar = $('#ldBar');
  clearTimeout(ldHide); el.classList.remove('err'); el.classList.add('on');
  $('#ldTitle').textContent = title; $('#ldKind').textContent = kind;
  let ti = Math.floor(Math.random() * TIPS.length);
  const tip = () => { const [h, t] = TIPS[ti++ % TIPS.length]; $('#ldTip').innerHTML = `<b>TIP · ${h}</b>${esc(t)}`; };
  tip(); clearInterval(ldT); ldT = setInterval(tip, 4500);
  let shown = 0;
  const api = {
    step(p, msg) { shown = Math.max(shown, Math.min(1, p)); bar.style.setProperty('--p', shown); $('#ldPct').textContent = Math.round(shown * 100) + '%'; if (msg) $('#ldMsg').textContent = msg; return api; },
    fail(msg, retry, back) {
      el.classList.add('err'); $('#ldMsg').textContent = msg; $('#ldPct').textContent = ''; clearInterval(ldT);
      $('#ldRetry').style.display = retry ? '' : 'none';
      $('#ldRetry').onclick = () => { el.classList.remove('err'); retry && retry(); };
      $('#ldBack').onclick = () => { api.done(); back && back(); };
    },
    done() { clearInterval(ldT); api.step(1); clearTimeout(ldHide); ldHide = setTimeout(() => el.classList.remove('on'), 180); }
  };
  shown = 0; bar.style.setProperty('--p', 0);
  return api.step(0, 'Starting…');
}
export const loadingOn = () => $('#loader').classList.contains('on');

export const store = {
  get(k, d) { try { const v = localStorage.getItem(k); return v == null ? d : JSON.parse(v); } catch (e) { return d; } },
  set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { } }
};
// music: 0..1 (0 = off; musicLast remembers the level for the on/off toggle). sfxVol: 0..1 effects volume.
// fire2: second FIRE button on the left. ctl: 'half' (touch the right/left half of the screen to fire/aim) | 'buttons'. Listen for the 'tt-settings' window event to react to changes.
export const settings = Object.assign({ name: '', snd: true, vib: true, sens: 1, lefty: false, chip: 150, flick: true, gfx: 'balanced', music: .5, musicLast: .5, sfxVol: 1, fire2: false, ctl: 'half', fps: false }, store.get('tt2-settings', {}));
const clamp01 = v => Math.min(1, Math.max(0, Number.isFinite(+v) ? +v : 0));
settings.ctl = settings.ctl === 'buttons' ? 'buttons' : 'half';
settings.music = clamp01(settings.music); settings.sfxVol = clamp01(settings.sfxVol); settings.musicLast = clamp01(settings.musicLast) || .5;
export const saveSettings = () => {
  store.set('tt2-settings', settings);
  try { window.dispatchEvent(new CustomEvent('tt-settings', { detail: settings })); } catch (e) { }
};
