import { settings } from './ui.js';
let A = null, NB = null;
export function ac() {
  if (!A) { try { A = new (window.AudioContext || window.webkitAudioContext)(); } catch (e) { } }
  if (A && A.state === 'suspended') A.resume();
  return A;
}
function nbuf(a) {
  if (!NB) { NB = a.createBuffer(1, a.sampleRate, a.sampleRate); const d = NB.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; }
  return NB;
}
function tone(f1, f2, dur, type = 'square', vol = .12, delay = 0) {
  if (!settings.snd) return; const a = ac(); if (!a) return;
  const t = a.currentTime + delay, o = a.createOscillator(), g = a.createGain();
  o.type = type; o.frequency.setValueAtTime(f1, t); o.frequency.exponentialRampToValueAtTime(Math.max(30, f2), t + dur);
  g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur);
  o.connect(g).connect(a.destination); o.start(t); o.stop(t + dur + .03);
}
function burst(dur, vol, freq, q = .7, delay = 0, type = 'lowpass') {
  if (!settings.snd) return; const a = ac(); if (!a) return;
  const t = a.currentTime + delay, s = a.createBufferSource(), f = a.createBiquadFilter(), g = a.createGain();
  s.buffer = nbuf(a); f.type = type; f.frequency.setValueAtTime(freq, t); f.frequency.exponentialRampToValueAtTime(Math.max(60, freq * .25), t + dur); f.Q.value = q;
  g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur);
  s.connect(f).connect(g).connect(a.destination); s.start(t, Math.random() * .5); s.stop(t + dur + .05);
}
export const sfx = {
  rifle: () => { burst(.1, .32, 3000); tone(170, 60, .07, 'square', .1); },
  shotgun: () => { burst(.38, .6, 1200); tone(110, 35, .25, 'sawtooth', .18); },
  sniper: () => { burst(.55, .55, 4200, .5); tone(700, 60, .45, 'sawtooth', .12); },
  boom: () => { burst(1.3, .9, 500, .5); tone(80, 28, 1.1, 'sine', .5); },
  pin: () => tone(1900, 1300, .07, 'triangle', .1),
  hit: () => tone(2300, 2300, .045, 'sine', .14),
  head: () => { tone(2900, 2900, .05, 'sine', .14); tone(3600, 3600, .05, 'sine', .1, .04); },
  kill: () => [660, 990, 1320].forEach((f, i) => tone(f, f, .1, 'triangle', .14, i * .07)),
  hurt: () => { burst(.25, .35, 700); tone(240, 70, .3, 'sawtooth', .16); },
  die: () => { tone(420, 40, 1, 'sawtooth', .2); burst(.8, .3, 400); },
  reload: () => { tone(380, 620, .07, 'square', .07); tone(820, 820, .05, 'square', .08, .3); tone(500, 900, .06, 'square', .07, .55); },
  empty: () => tone(220, 200, .04, 'square', .07),
  beep: hi => tone(hi ? 1250 : 720, hi ? 1250 : 720, .12, 'sine', .15),
  wave: () => { tone(196, 196, .45, 'sawtooth', .1); tone(294, 294, .6, 'sawtooth', .09, .45); },
  zap: () => tone(1100, 240, .16, 'sawtooth', .045),
  heal: () => [523, 659, 784].forEach((f, i) => tone(f, f, .14, 'sine', .1, i * .1)),
  lock: () => tone(1600, 1600, .035, 'sine', .06),
  block: () => tone(900, 300, .15, 'triangle', .1),
  swap: () => tone(500, 800, .05, 'triangle', .06),
  beepFast: () => tone(1800, 1800, .03, 'square', .05)
};
export const vib = p => { if (settings.vib && navigator.vibrate) try { navigator.vibrate(p); } catch (e) { } };
