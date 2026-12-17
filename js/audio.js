// Sound engine.
// Gunshots, explosions, reloads and other foley: original sounds made for Torch Tag (offline synthesis + mastering:
// blast wave, combustion burst, body resonance, saturation for small speakers, slap reflections and outdoor tail).
// Enemy lasers, robot hits, shield, hum, UI: Kenney (CC0); lasers and robot hits reworked to be heavier.
import { settings } from './ui.js';
let A = null, master = null, NB = null;
const buf = {}, FILES = [
  'g_rifle1', 'g_rifle2', 'g_rifle3', 'g_shotgun1', 'g_shotgun2', 'g_sniper1', 'g_sniper2',
  'pump', 'bolt', 'dryfire', 'draw', 'pin', 'rl_rifle', 'rl_shotgun', 'rl_sniper',
  'blast1', 'blast2', 'blastSmall', 'hurt', 'die',
  'laser1', 'laser2', 'laserBig', 'metal1', 'metal2', 'metal3', 'shield', 'hum', 'ui'];
let loading = null;
const MAX_VOICES = 28;          // hard cap on one-shot sources alive at once
const voices = [];              // { s, g, tag, vol }

// gentle soft clipper after the limiter: linear up to .85, then rounds off (never above ~-0.3 dBFS)
function softClip() {
  const n = 4096, c = new Float32Array(n);
  for (let i = 0; i < n; i++) { const x = i / (n - 1) * 2 - 1, a = Math.abs(x); c[i] = a < .85 ? x : Math.sign(x) * (.85 + .15 * Math.tanh((a - .85) / .15)); }
  return c;
}
export function ac() {
  if (!A) {
    try {
      A = new (window.AudioContext || window.webkitAudioContext)({ latencyHint: 'interactive' });
      // bus -> fast peak limiter (Chrome adds ~6 ms look-ahead) -> soft clipper -> speakers.
      // The samples are already mastered loud and dense, so the bus only has to catch overlaps.
      const lim = A.createDynamicsCompressor();
      lim.threshold.value = -4; lim.knee.value = 0; lim.ratio.value = 20; lim.attack.value = .001; lim.release.value = .09;
      const clip = A.createWaveShaper(); clip.curve = softClip(); clip.oversample = '2x';
      master = A.createGain(); master.gain.value = 1;
      master.connect(lim).connect(clip).connect(A.destination);
    } catch (e) { }
  }
  if (A && A.state === 'suspended') A.resume();
  if (A && !loading) loading = Promise.all(FILES.map(f => fetch(`assets/sfx/${f}.mp3`).then(r => r.arrayBuffer()).then(b => A.decodeAudioData(b)).then(d => buf[f] = d).catch(() => { })));
  return A;
}
const clamp = v => Math.max(-1, Math.min(1, v));
const rnd = j => 1 + (Math.random() * 2 - 1) * j;

// play a sample: rate jitter, volume, stereo pan (-1..1), optional low-pass (distance)
function play(name, { vol = 1, rate = 1, jit = .04, pan = 0, delay = 0, loop = false, lpf = 0, tag = '' } = {}) {
  if (!settings.snd) return null; const a = ac(); if (!a || !buf[name]) return null;
  const s = a.createBufferSource(), g = a.createGain(); s.buffer = buf[name]; s.loop = loop;
  s.playbackRate.value = rate * rnd(jit); g.gain.value = vol;
  let node = s;
  if (lpf) { const f = a.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = lpf; f.Q.value = .5; node = node.connect(f); }
  node = node.connect(g);
  if (pan && a.createStereoPanner) { const p = a.createStereoPanner(); p.pan.value = clamp(pan); node = node.connect(p); }
  node.connect(master);
  const v = { s, g, tag, vol };
  if (!loop) {
    voices.push(v);
    s.onended = () => { const i = voices.indexOf(v); if (i >= 0) voices.splice(i, 1); };
    while (voices.length > MAX_VOICES) kill(voices[0]);
  }
  s.start(a.currentTime + delay); return v;
}
// fade a voice out quickly (no click) and drop it
function kill(v, fade = .012) {
  const i = voices.indexOf(v); if (i >= 0) voices.splice(i, 1);
  try { const t = A.currentTime; v.g.gain.cancelScheduledValues(t); v.g.gain.setTargetAtTime(0, t, fade / 3); v.s.stop(t + fade + .02); } catch (e) { }
}
const tagged = tag => voices.filter(v => v.tag === tag);
function cap(tag, n) { const l = tagged(tag); while (l.length >= n) kill(l.shift()); }
const rr = {};                  // round-robin: never the same variant twice in a row
function pick(list, key) { let i = Math.floor(Math.random() * list.length); if (list.length > 1 && i === rr[key]) i = (i + 1) % list.length; rr[key] = i; return list[i]; }

function tone(f1, f2, dur, type = 'square', vol = .12, delay = 0) {
  if (!settings.snd) return; const a = ac(); if (!a) return;
  const t = a.currentTime + delay, o = a.createOscillator(), g = a.createGain();
  o.type = type; o.frequency.setValueAtTime(f1, t); o.frequency.exponentialRampToValueAtTime(Math.max(30, f2), t + dur);
  g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur);
  o.connect(g).connect(master); o.start(t); o.stop(t + dur + .03);
}
function noise(dur, vol, freq, type = 'lowpass', q = .7) {
  if (!settings.snd) return; const a = ac(); if (!a) return;
  if (!NB) { NB = a.createBuffer(1, a.sampleRate, a.sampleRate); const d = NB.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; }
  const s = a.createBufferSource(), f = a.createBiquadFilter(), g = a.createGain(), t = a.currentTime;
  s.buffer = NB; f.type = type; f.frequency.value = freq; f.Q.value = q; g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur);
  s.connect(f).connect(g).connect(master); s.start(t, Math.random() * .5); s.stop(t + dur + .02);
}
const or = (name, opts, fb) => { const v = play(name, opts); if (!v && fb) fb(); return v; };

// ---- guns ----
// duck: how far earlier shots' tails drop when the next shot fires (keeps full-auto tight, no smear / pile-up)
const GUNS = {
  rifle: { v: ['g_rifle1', 'g_rifle2', 'g_rifle3'], vol: .92, jit: .035, duck: .3, cap: 4 },
  shotgun: { v: ['g_shotgun1', 'g_shotgun2'], vol: 1, jit: .03, duck: .45, cap: 2, mech: ['pump', .27, .85] },
  sniper: { v: ['g_sniper1', 'g_sniper2'], vol: 1, jit: .02, duck: .45, cap: 2, mech: ['bolt', .55, .9] }
};
// stronger, weapon-shaped haptics (ms, or [on, off, on] patterns) for callers that want them
export const HAPTIC = { rifle: 18, shotgun: [45, 30, 25], sniper: [70, 40, 30], nade: [130, 40, 70], hurt: 60, hurtBig: [90, 40, 90], die: 500 };
let curGun = 'rifle', lastShot = 0;
function gun(w) {
  curGun = w; const G = GUNS[w];
  if (!settings.snd) return; const a = ac(); if (!a) return;
  const t = a.currentTime; lastShot = t;
  tagged(w).forEach(v => { if (!v.ducked) { v.ducked = 1; v.g.gain.cancelScheduledValues(t); v.g.gain.setTargetAtTime(v.vol * G.duck, t, .012); } });
  cap(w, G.cap);
  const vol = G.vol * rnd(.08);
  if (!play(pick(G.v, w), { vol, jit: G.jit, tag: w })) {      // sample not decoded yet: short synth stand-in
    noise(.12, .9, 2400, 'bandpass', .6); noise(w === 'rifle' ? .15 : .4, .8, 600); return;
  }
  if (G.mech) { tagged(w + 'M').forEach(v => kill(v)); play(G.mech[0], { vol: G.mech[2], delay: G.mech[1], jit: .03, tag: w + 'M' }); }
}
function stopMech() { ['reload', 'shotgunM', 'sniperM'].forEach(tag => tagged(tag).forEach(v => kill(v, .03))); }
const dist = vol => vol < .85 ? 1800 + vol * 14000 : 0;          // far away = duller

export const sfx = {
  rifle: () => gun('rifle'),
  shotgun: () => gun('shotgun'),
  sniper: () => gun('sniper'),
  boom: (pan = 0, vol = 1) => { cap('boom', 3); or(pick(['blast1', 'blast2'], 'boom'), { vol: vol, pan: pan * .8, jit: .05, lpf: dist(vol), tag: 'boom' }, () => noise(1.2, .8, 500)); },
  boomSmall: (pan = 0, vol = 1) => { cap('boom', 3); or('blastSmall', { vol: .9 * vol, pan: pan * .8, jit: .08, lpf: dist(vol), tag: 'boom' }, () => noise(.6, .5, 700)); },
  enemyShot: (pan = 0, vol = 1, big) => { cap('enemy', 6); or(big ? 'laserBig' : pick(['laser1', 'laser2'], 'las'), { vol: (big ? .6 : .42) * vol, pan, rate: big ? .92 : 1, jit: .07, lpf: dist(vol), tag: 'enemy' }, () => tone(1100, 240, .16, 'sawtooth', .04)); },
  metal: (vol = 1) => { cap('hit', 4); or(pick(['metal1', 'metal2', 'metal3'], 'metal'), { vol: .5 * vol, rate: 1.05, jit: .08, tag: 'hit' }); },
  shieldHit: (pan = 0) => or('shield', { vol: .35, pan, rate: 1.4 }),
  pin: () => or('pin', { vol: .75, jit: .04 }, () => tone(1900, 1300, .07, 'triangle', .1)),
  hit: () => { play('dryfire', { vol: .3, rate: 1.9, jit: .05 }); tone(2600, 1900, .035, 'triangle', .1); },
  head: () => { play('dryfire', { vol: .35, rate: 2.2, jit: .03 }); tone(3200, 3200, .09, 'triangle', .12); tone(4200, 4200, .12, 'sine', .08, .03); },
  kill: () => { play('blastSmall', { vol: .28, rate: 1.7, jit: .04 }); play('dryfire', { vol: .4, rate: 1.4 }); tone(880, 880, .08, 'triangle', .1, .02); tone(1320, 1320, .16, 'triangle', .09, .09); },
  hurt: () => or('hurt', { vol: .85, jit: .06 }, () => { noise(.22, .35, 700); tone(240, 70, .28, 'sawtooth', .14); }),
  die: () => or('die', { vol: .95, jit: .02 }, () => { tone(420, 40, 1, 'sawtooth', .18); noise(.8, .3, 400); }),
  // optional weapon name ('rifle' | 'shotgun' | 'sniper'); without it, the last gun fired
  reload: w => {
    w = GUNS[w] ? w : curGun; stopMech();
    const a = ac(); const wait = a ? Math.max(0, .28 - (a.currentTime - lastShot)) : 0;   // let the last shot ring first
    or('rl_' + w, { vol: .85, jit: .015, delay: wait, tag: 'reload' }, () => tone(380, 620, .07, 'square', .07));
  },
  empty: () => or('dryfire', { vol: .9, jit: .05 }, () => tone(220, 200, .04, 'square', .07)),
  beep: hi => tone(hi ? 1250 : 720, hi ? 1250 : 720, .12, 'sine', .15),
  wave: () => { tone(196, 196, .45, 'sawtooth', .08); tone(294, 294, .6, 'sawtooth', .07, .45); play('ui', { vol: .3 }); },
  zap: () => sfx.enemyShot(),
  heal: () => [523, 659, 784].forEach((f, i) => tone(f, f, .14, 'sine', .1, i * .1)),
  lock: () => tone(1600, 1600, .035, 'sine', .06),
  block: () => { or('shield', { vol: .4, rate: 1.2 }, () => tone(900, 300, .15, 'triangle', .1)); },
  // optional weapon name: the gun being switched to
  swap: w => { if (GUNS[w]) curGun = w; stopMech(); or('draw', { vol: .75, jit: .04 }, () => tone(500, 800, .05, 'triangle', .06)); },
  beepFast: () => tone(1800, 1800, .03, 'square', .05),
  ui: () => play('ui', { vol: .25, rate: 1.5 }),
  spawn: (pan = 0, vol = 1) => or('shield', { vol: .35 * vol, pan, rate: .7 }),
  // brass casing hitting the floor a moment after the shot
  casing: () => { cap('foley', 4); play(pick(['metal1', 'metal2', 'metal3'], 'case'), { vol: .12, rate: 2.6, jit: .12, delay: .32 + Math.random() * .12, tag: 'foley' }); },
  // heavy robot foot landing
  stomp: (pan = 0, vol = 1) => { cap('foley', 4); play('blastSmall', { vol: .22 * vol, rate: .55, jit: .1, pan, lpf: 900, tag: 'foley' }); },
  // robot powering down before it explodes
  powerDown: (pan = 0) => { tone(520, 60, .7, 'sawtooth', .07); play('metal2', { vol: .35, rate: .6, pan }); }
};
// looping drone hum, volume follows the nearest drone
let hum = null;
export function humLevel(v) {
  if (!settings.snd || !A || !buf.hum) { if (hum) { hum.s.stop(); hum = null; } return; }
  if (!hum && v > 0) hum = play('hum', { vol: 0, loop: true, jit: 0, rate: 1.6 });
  if (hum) { hum.g.gain.setTargetAtTime(Math.min(.12, v * .12), A.currentTime, .15); if (v <= 0) { const h = hum; hum = null; setTimeout(() => { try { h.s.stop(); } catch (e) { } }, 400); } }
}
export const vib = p => { if (settings.vib && navigator.vibrate) try { navigator.vibrate(p); } catch (e) { } };
