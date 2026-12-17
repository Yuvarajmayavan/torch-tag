// Sound: real recorded samples (Kenney CC0 sci-fi pack + dklon "Bangs" CC-BY 3.0), with synth fallback.
import { settings } from './ui.js';
let A = null, master = null, comp = null, NB = null, verb = null;
const buf = {}, FILES = ['rifle', 'shotgun', 'sniper', 'laser1', 'laser2', 'laserBig', 'boom1', 'boom2', 'boomSmall', 'metal1', 'metal2', 'metal3', 'shield', 'hum', 'ui', 'reload'];
let loading = null;
export function ac() {
  if (!A) {
    try {
      A = new (window.AudioContext || window.webkitAudioContext)();
      // loud but clean: hard limiter on the output
      comp = A.createDynamicsCompressor(); comp.threshold.value = -9; comp.knee.value = 2; comp.ratio.value = 12; comp.attack.value = .002; comp.release.value = .12;
      const out = A.createGain(); out.gain.value = 1.35;
      master = A.createGain(); master.gain.value = 1; master.connect(comp).connect(out).connect(A.destination);
      // short "outdoor slap" reverb for gunshots
      const len = A.sampleRate * 1.3, ir = A.createBuffer(2, len, A.sampleRate);
      for (let c = 0; c < 2; c++) { const d = ir.getChannelData(c); for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 3.2) * (i < A.sampleRate * .012 ? .2 : 1); }
      verb = A.createConvolver(); verb.buffer = ir; const vg = A.createGain(); vg.gain.value = .55; verb.connect(vg).connect(master);
    } catch (e) { }
  }
  if (A && A.state === 'suspended') A.resume();
  if (A && !loading) loading = Promise.all(FILES.map(f => fetch(`assets/sfx/${f}.mp3`).then(r => r.arrayBuffer()).then(b => A.decodeAudioData(b)).then(d => buf[f] = d).catch(() => { })));
  return A;
}
// play a sample: rate jitter, volume, stereo pan (-1..1)
function play(name, { vol = 1, rate = 1, jit = .06, pan = 0, delay = 0, loop = false, rev = 0 } = {}) {
  if (!settings.snd) return null; const a = ac(); if (!a || !buf[name]) return null;
  const s = a.createBufferSource(), g = a.createGain(); s.buffer = buf[name]; s.loop = loop;
  s.playbackRate.value = rate * (1 + (Math.random() * 2 - 1) * jit); g.gain.value = vol;
  let node = s.connect(g);
  if (pan && a.createStereoPanner) { const p = a.createStereoPanner(); p.pan.value = Math.max(-1, Math.min(1, pan)); node = node.connect(p); }
  node.connect(master); if (rev && verb) { const r = a.createGain(); r.gain.value = rev; node.connect(r).connect(verb); }
  s.start(a.currentTime + delay); return { s, g };
}
function tone(f1, f2, dur, type = 'square', vol = .12, delay = 0) {
  if (!settings.snd) return; const a = ac(); if (!a) return;
  const t = a.currentTime + delay, o = a.createOscillator(), g = a.createGain();
  o.type = type; o.frequency.setValueAtTime(f1, t); o.frequency.exponentialRampToValueAtTime(Math.max(30, f2), t + dur);
  g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur);
  o.connect(g).connect(master); o.start(t); o.stop(t + dur + .03);
}
function noise(dur, vol, freq, type = 'lowpass', q = .7, rev = 0) {
  if (!settings.snd) return; const a = ac(); if (!a) return;
  if (!NB) { NB = a.createBuffer(1, a.sampleRate, a.sampleRate); const d = NB.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; }
  const s = a.createBufferSource(), f = a.createBiquadFilter(), g = a.createGain(), t = a.currentTime;
  s.buffer = NB; f.type = type; f.frequency.value = freq; f.Q.value = q; g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur);
  s.connect(f).connect(g).connect(master); if (rev && verb) { const r = a.createGain(); r.gain.value = rev; g.connect(r).connect(verb); }
  s.start(t, Math.random() * .5); s.stop(t + dur + .02);
}
function thump(f1, f2, dur, vol) {           // the chest-hit bass of a gunshot
  if (!settings.snd) return; const a = ac(); if (!a) return;
  const t = a.currentTime, o = a.createOscillator(), g = a.createGain(); o.type = 'sine';
  o.frequency.setValueAtTime(f1, t); o.frequency.exponentialRampToValueAtTime(f2, t + dur);
  g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur); o.connect(g).connect(master); o.start(t); o.stop(t + dur + .02);
}
// layered gunshot: recorded bang + crack + body + bass thump + echo
function gun(name, o) {
  play(name, { vol: 1, rate: o.rate, jit: .05, rev: o.rev });
  noise(o.crack, o.cv, 3200, 'highpass', .7, o.rev * .5);
  noise(o.body, o.bv, o.bf, 'bandpass', 1.1, o.rev);
  thump(o.t1, o.t2, o.td, o.tv);
}
const or = (name, opts, fb) => { if (!play(name, opts)) fb && fb(); };
export const sfx = {
  rifle: () => gun('rifle', { rate: 1.12, rev: .28, crack: .04, cv: .75, body: .09, bv: .7, bf: 900, t1: 160, t2: 48, td: .1, tv: .9 }),
  shotgun: () => gun('shotgun', { rate: .86, rev: .45, crack: .06, cv: .85, body: .22, bv: .9, bf: 550, t1: 120, t2: 38, td: .2, tv: 1 }),
  sniper: () => { gun('sniper', { rate: .74, rev: .7, crack: .05, cv: 1, body: .3, bv: .8, bf: 420, t1: 95, t2: 32, td: .28, tv: 1 }); play('boomSmall', { vol: .3, rate: 1.3, delay: .03, rev: .5 }); },
  boom: (pan = 0, vol = 1) => { or('boom1', { vol: .9 * vol, pan }, () => noise(1.2, .8, 500)); play('boom2', { vol: .7 * vol, pan, delay: .02 }); },
  boomSmall: (pan = 0, vol = 1) => or('boomSmall', { vol: .7 * vol, pan }, () => noise(.6, .5, 700)),
  enemyShot: (pan = 0, vol = 1, big) => or(big ? 'laserBig' : (Math.random() < .5 ? 'laser1' : 'laser2'), { vol: .35 * vol, pan, rate: big ? .8 : 1 }, () => tone(1100, 240, .16, 'sawtooth', .04)),
  metal: (vol = 1) => or('metal' + (1 + Math.floor(Math.random() * 3)), { vol: .45 * vol, rate: 1.2 }),
  shieldHit: (pan = 0) => or('shield', { vol: .35, pan, rate: 1.4 }),
  pin: () => tone(1900, 1300, .07, 'triangle', .1),
  hit: () => tone(2300, 2300, .045, 'sine', .14),
  head: () => { tone(2900, 2900, .05, 'sine', .14); tone(3600, 3600, .05, 'sine', .1, .04); },
  kill: () => [660, 990, 1320].forEach((f, i) => tone(f, f, .1, 'triangle', .12, i * .07)),
  hurt: () => { noise(.22, .35, 700); tone(240, 70, .28, 'sawtooth', .14); },
  die: () => { tone(420, 40, 1, 'sawtooth', .18); noise(.8, .3, 400); },
  reload: () => { or('reload', { vol: .6, rate: 1.3 }, () => tone(380, 620, .07, 'square', .07)); play('metal2', { vol: .25, rate: 1.8, delay: .45 }); },
  empty: () => tone(220, 200, .04, 'square', .07),
  beep: hi => tone(hi ? 1250 : 720, hi ? 1250 : 720, .12, 'sine', .15),
  wave: () => { tone(196, 196, .45, 'sawtooth', .08); tone(294, 294, .6, 'sawtooth', .07, .45); play('ui', { vol: .3 }); },
  zap: () => sfx.enemyShot(),
  heal: () => [523, 659, 784].forEach((f, i) => tone(f, f, .14, 'sine', .1, i * .1)),
  lock: () => tone(1600, 1600, .035, 'sine', .06),
  block: () => { or('shield', { vol: .4, rate: 1.2 }, () => tone(900, 300, .15, 'triangle', .1)); },
  swap: () => { play('metal3', { vol: .25, rate: 2 }) || tone(500, 800, .05, 'triangle', .06); },
  beepFast: () => tone(1800, 1800, .03, 'square', .05),
  ui: () => play('ui', { vol: .25, rate: 1.5 }),
  spawn: (pan = 0, vol = 1) => or('shield', { vol: .35 * vol, pan, rate: .7 })
};
// looping drone hum, volume follows the nearest drone
let hum = null;
export function humLevel(v) {
  if (!settings.snd || !A || !buf.hum) { if (hum) { hum.s.stop(); hum = null; } return; }
  if (!hum && v > 0) hum = play('hum', { vol: 0, loop: true, jit: 0, rate: 1.6 });
  if (hum) { hum.g.gain.setTargetAtTime(Math.min(.12, v * .12), A.currentTime, .15); if (v <= 0) { const h = hum; hum = null; setTimeout(() => { try { h.s.stop(); } catch (e) { } }, 400); } }
}
export const vib = p => { if (settings.vib && navigator.vibrate) try { navigator.vibrate(p); } catch (e) { } };
