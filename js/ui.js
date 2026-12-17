export const $ = s => document.querySelector(s);
export const $$ = s => [...document.querySelectorAll(s)];
export const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
export const sleep = ms => new Promise(r => setTimeout(r, ms));
export const fmt = ms => { ms = Math.max(0, ms); const s = Math.ceil(ms / 1000); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); };

let tt;
export function toast(t, ms = 2600) {
  const e = $('#toast'); e.textContent = t; e.classList.add('on');
  clearTimeout(tt); tt = setTimeout(() => e.classList.remove('on'), ms);
}
export function show(id) {
  $$('.screen').forEach(s => s.classList.toggle('on', s.id === id));
  document.body.dataset.screen = id;
}
export const store = {
  get(k, d) { try { const v = localStorage.getItem(k); return v == null ? d : JSON.parse(v); } catch (e) { return d; } },
  set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { } }
};
export const settings = Object.assign({ name: '', snd: true, vib: true, sens: 1, lefty: false, chip: 150, flick: true, gfx: 'balanced' }, store.get('tt2-settings', {}));
export const saveSettings = () => store.set('tt2-settings', settings);
