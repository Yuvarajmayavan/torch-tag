// Sound engine: sound effects + music.
// All music and most effects are original, made for Torch Tag (offline synthesis + mastering; generator scripts in
// assets/music/_src and assets/sfx/_src). Shield and robot-metal hits: Kenney (CC0), reworked to be heavier.
//
// Volumes come from settings (ui.js) and are applied whenever ui.js saves them (window 'tt-settings' event), or at
// once with music.refresh():  settings.snd (false = all sound off) · settings.sfxVol 0..1 (default 1) ·
//                             settings.music 0..1 music volume (0 = off; true = on at settings.musicVol or .5)
import { settings } from './ui.js';
let A = null, master = null, sfxBus = null, musBus = null, musDuck = null, musLP = null, NB = null;
const buf = {}, FILES = [
  'tap', 'confirm', 'back', 'tick', 'start',
  'g_rifle1', 'g_rifle2', 'g_rifle3', 'g_shotgun1', 'g_shotgun2', 'g_sniper1', 'g_sniper2', 'g_pistol1', 'g_pistol2', 'g_pistol3',
  'pump', 'bolt', 'dryfire', 'draw', 'pin', 'rl_rifle', 'rl_shotgun', 'rl_sniper', 'rl_pistol', 'rack',
  'blast1', 'blast2', 'blastSmall', 'hurt', 'die',
  'laser1', 'laser2', 'laserBig', 'metal1', 'metal2', 'metal3', 'shield', 'hum',
  'lockon', 'hm_hit', 'hm_head', 'hm_kill', 'arm', 'heal', 'pickup', 'heartbeat', 'powerdown', 'warp',
  'wave', 'waveclear', 'victory', 'defeat'];
// seamless loops: [loopStart, loop length] in seconds (the files carry the loop's end before it and its start after it)
const LOOPS = { hum: [.1, 2.0], heartbeat: [.1, 1.5] };
export const START_LEAD = .6;   // sfx.start(): the hit lands this long after the call (riser first)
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
      // sfx bus ─┐
      // music bus (volume) -> duck -> low-pass ─┴─> fast peak limiter -> soft clipper -> speakers
      const lim = A.createDynamicsCompressor();
      lim.threshold.value = -4; lim.knee.value = 0; lim.ratio.value = 20; lim.attack.value = .001; lim.release.value = .09;
      const clip = A.createWaveShaper(); clip.curve = softClip(); clip.oversample = '2x';
      master = A.createGain(); master.gain.value = 1;
      master.connect(lim).connect(clip).connect(A.destination);
      sfxBus = A.createGain(); sfxBus.connect(master);
      musBus = A.createGain(); musDuck = A.createGain(); musLP = A.createBiquadFilter();
      musLP.type = 'lowpass'; musLP.frequency.value = 20000; musLP.Q.value = .5;
      musBus.connect(musDuck).connect(musLP).connect(master);
      applyVolumes(true); addEventListener('tt-settings', () => applyVolumes());
    } catch (e) { A = null; }
  }
  if (A && A.state === 'suspended' && !document.hidden) A.resume().catch(() => { });
  if (A && !loading) {
    loading = Promise.all(FILES.map(f => fetch(`assets/sfx/${f}.mp3`).then(r => r.arrayBuffer()).then(b => A.decodeAudioData(b)).then(d => buf[f] = d).catch(() => { })));
    if (want) music.play(want);                                  // a track asked for before the first tap
  }
  return A;
}
const clamp = v => Math.max(-1, Math.min(1, v));
const num = (v, d) => typeof v === 'number' && isFinite(v) ? Math.max(0, Math.min(1, v)) : d;
const rnd = j => 1 + (Math.random() * 2 - 1) * j;
function musicVol() {
  if (!settings.snd) return 0; const m = settings.music;
  if (m === false || m === 0 || m === 'off') return 0;
  return m === true ? num(settings.musicVol, .5) : num(m, .5);
}
let lastSv = -1, lastMv = -1;
function applyVolumes(now) {
  if (!A) return; const sv = settings.snd ? num(settings.sfxVol, 1) : 0, mv = musicVol(), t = A.currentTime;
  if (sv !== lastSv) { lastSv = sv; if (now === true) sfxBus.gain.value = sv; else sfxBus.gain.setTargetAtTime(sv, t, .05); }
  if (mv !== lastMv) {
    lastMv = mv; if (now === true) musBus.gain.value = mv; else musBus.gain.setTargetAtTime(mv, t, .15);
    if (mv <= 0 && cur) { fadeOut(cur, .4); cur = null; }                   // off: stop decoding work, remember the wish
    else if (mv > 0 && want && !cur) music.play(want);                       // back on
  }
}

// play a sample: rate jitter, volume, stereo pan (-1..1), optional low-pass (distance), start offset
// dur: play only that many seconds from offset (a slice of a longer file), with a short fade so it doesn't click
function play(name, { vol = 1, rate = 1, jit = .04, pan = 0, delay = 0, loop = false, lpf = 0, tag = '', offset = 0, dur = 0 } = {}) {
  if (!settings.snd) return null; const a = ac(); if (!a || !buf[name]) return null;
  const s = a.createBufferSource(), g = a.createGain(); s.buffer = buf[name]; s.loop = loop;
  if (loop && LOOPS[name]) { s.loopStart = LOOPS[name][0]; s.loopEnd = LOOPS[name][0] + LOOPS[name][1]; offset = offset || LOOPS[name][0]; }
  s.playbackRate.value = rate * rnd(jit); g.gain.value = vol;
  let node = s;
  if (lpf) { const f = a.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = lpf; f.Q.value = .5; node = node.connect(f); }
  node = node.connect(g);
  if (pan && a.createStereoPanner) { const p = a.createStereoPanner(); p.pan.value = clamp(pan); node = node.connect(p); }
  node.connect(sfxBus);
  const v = { s, g, tag, vol };
  if (!loop) {
    voices.push(v);
    s.onended = () => { const i = voices.indexOf(v); if (i >= 0) voices.splice(i, 1); };
    while (voices.length > MAX_VOICES) kill(voices[0]);
  }
  const t0 = a.currentTime + delay;
  if (dur > 0) { const r = s.playbackRate.value || 1, end = t0 + dur / r; g.gain.setValueAtTime(vol, Math.max(t0, end - .02)); g.gain.linearRampToValueAtTime(0, end); s.start(t0, offset, dur + .01); }
  else s.start(t0, offset);
  return v;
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

// noise burst: only a stand-in for a gun/explosion whose sample is not decoded yet (no tonal beeps anywhere)
function noise(dur, vol, freq, type = 'lowpass', q = .7) {
  if (!settings.snd) return; const a = ac(); if (!a) return;
  if (!NB) { NB = a.createBuffer(1, a.sampleRate, a.sampleRate); const d = NB.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; }
  const s = a.createBufferSource(), f = a.createBiquadFilter(), g = a.createGain(), t = a.currentTime;
  s.buffer = NB; f.type = type; f.frequency.value = freq; f.Q.value = q; g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + dur);
  s.connect(f).connect(g).connect(sfxBus); s.start(t, Math.random() * .5); s.stop(t + dur + .02);
}
const or = (name, opts, fb) => { const v = play(name, opts); if (!v && fb) fb(); return v; };

// ---- music ducking: dips the music under gunfire / explosions / stingers, then lets it come back ----
function duck(depth, hold = .06, rel = .3) {
  if (!musDuck || !cur) return; const t = A.currentTime, p = musDuck.gain;
  depth = Math.min(depth, p.value + .02);
  p.cancelScheduledValues(t); p.setTargetAtTime(depth, t, .01); p.setTargetAtTime(1, t + hold, rel);
}

// ---- guns ----
// duck: how far earlier shots' tails drop when the next shot fires (keeps full-auto tight, no smear / pile-up)
// mduck: music level while this gun fires
const GUNS = {
  rifle: { v: ['g_rifle1', 'g_rifle2', 'g_rifle3'], vol: .92, jit: .035, duck: .3, cap: 4, mduck: .55 },
  shotgun: { v: ['g_shotgun1', 'g_shotgun2'], vol: 1, jit: .03, duck: .45, cap: 2, mech: ['pump', .27, .85], mduck: .42 },
  sniper: { v: ['g_sniper1', 'g_sniper2'], vol: 1, jit: .02, duck: .45, cap: 2, mech: ['bolt', .55, .9], mduck: .38 },
  pistol: { v: ['g_pistol1', 'g_pistol2', 'g_pistol3'], vol: .9, jit: .04, duck: .35, cap: 3, mduck: .6 }
};
// stronger, weapon-shaped haptics (ms, or [on, off, on] patterns) for callers that want them
export const HAPTIC = { rifle: 18, shotgun: [45, 30, 25], sniper: [70, 40, 30], pistol: 24, nade: [130, 40, 70], hurt: 60, hurtBig: [90, 40, 90], die: 500 };
let curGun = 'rifle', lastShot = 0;
function gun(w) {
  curGun = w; const G = GUNS[w];
  if (!settings.snd) return; const a = ac(); if (!a) return;
  const t = a.currentTime; lastShot = t; duck(G.mduck, w === 'rifle' ? .08 : w === 'pistol' ? .12 : .25);
  tagged(w).forEach(v => { if (!v.ducked) { v.ducked = 1; v.g.gain.cancelScheduledValues(t); v.g.gain.setTargetAtTime(v.vol * G.duck, t, .012); } });
  cap(w, G.cap);
  const vol = G.vol * rnd(.08);
  if (!play(pick(G.v, w), { vol, jit: G.jit, tag: w })) {      // sample not decoded yet: short noise stand-in
    noise(.12, .9, 2400, 'bandpass', .6); noise(w === 'rifle' ? .15 : .4, .8, 600); return;
  }
  if (G.mech) { tagged(w + 'M').forEach(v => kill(v)); play(G.mech[0], { vol: G.mech[2], delay: G.mech[1], jit: .03, tag: w + 'M' }); }
}
// reload slices: [offset s, length s] into rl_<gun>.mp3 (see foley.py); shell: one slice per thumbed shell, rotated
const RSTAGE = {
  rifle: { start: [.1, .08], out: [.14, .3], in: [.76, .26], bolt: [1.3, .36] },
  sniper: { start: [.08, .08], open: [.14, .24], out: [.6, .3], in: [1.28, .32], close: [1.93, .38] },
  shotgun: { shell: [[.16, .3], [.53, .3], [.9, .3], [1.27, .3]] },
  pistol: { start: [.05, .07], out: [.07, .24], in: [.6, .28], bolt: [1.08, .4] }
};
function stopMech() { ['reload', 'shotgunM', 'sniperM'].forEach(tag => tagged(tag).forEach(v => kill(v, .03))); }
const dist = vol => vol < .85 ? 1800 + vol * 14000 : 0;          // far away = duller

// ---- low-health heartbeat loop (also muffles the music); idempotent, cheap to call every frame ----
let hb = null, hbOn = false;
function heartbeat(on) {
  on = !!on && !!settings.snd; if (on === hbOn || !A) return;
  const t = A.currentTime;
  if (on) {
    if (!hb) hb = play('heartbeat', { vol: 0, loop: true, jit: 0 });
    if (!hb) return;                                             // not decoded yet: try again on the next call
    hbOn = true; hb.g.gain.cancelScheduledValues(t); hb.g.gain.setTargetAtTime(.75, t, .25);
    musLP.frequency.cancelScheduledValues(t); musLP.frequency.setTargetAtTime(1100, t, .3);
  } else {
    hbOn = false;
    if (hb) { const h = hb; hb = null; h.g.gain.cancelScheduledValues(t); h.g.gain.setTargetAtTime(0, t, .2); setTimeout(() => { try { h.s.stop(); } catch (e) { } }, 1200); }
    musLP.frequency.cancelScheduledValues(t); musLP.frequency.setTargetAtTime(20000, t, .4);
  }
}

export const sfx = {
  // ---- UI ----
  tap: () => { cap('ui', 3); play('tap', { vol: .55, jit: .03, tag: 'ui' }); },
  confirm: () => { cap('ui', 3); play('confirm', { vol: .6, jit: .02, tag: 'ui' }); },
  back: () => { cap('ui', 3); play('back', { vol: .5, jit: .03, tag: 'ui' }); },
  // PLAY / match start: riser, then the hit lands START_LEAD s after the call
  start: () => { cap('stinger', 2); duck(.5, START_LEAD + .4, .6); play('start', { vol: .9, jit: 0, tag: 'stinger' }); },
  // just the hit (e.g. "FIGHT" at the end of a countdown)
  go: () => { cap('stinger', 2); duck(.5, .5, .6); play('start', { vol: .9, jit: 0, offset: START_LEAD - .04, tag: 'stinger' }); },
  // countdown: tick() for 3-2-1, tick(true) for GO
  tick: hi => { if (hi) sfx.go(); else play('tick', { vol: .75, jit: .01 }); },
  // results stingers also fade the music out
  victory: () => { music.stop(.8); heartbeat(false); cap('stinger', 2); play('victory', { vol: .95, jit: 0, tag: 'stinger' }); },
  defeat: () => { music.stop(.8); heartbeat(false); cap('stinger', 2); play('defeat', { vol: .95, jit: 0, tag: 'stinger' }); },
  heartbeat,
  // ---- guns ----
  rifle: () => gun('rifle'),
  shotgun: () => gun('shotgun'),
  sniper: () => gun('sniper'),
  pistol: () => gun('pistol'),
  // another player's gunfire (multiplayer): distant, muffled, panned. vol 0..1 = how close / loud
  remoteShot: (w = 'rifle', pan = 0, vol = .6) => {
    const G = GUNS[w] || GUNS.rifle; vol = num(vol, .6); cap('remote', 4); duck(.8, .05, .3);
    play(pick(G.v, 'r' + w), { vol: G.vol * (.22 + .48 * vol), pan: clamp(pan) * .85, jit: .05, rate: .96, lpf: 1500 + 4500 * vol, tag: 'remote' });
  },
  boom: (pan = 0, vol = 1) => { cap('boom', 3); duck(.35 + .4 * (1 - num(vol, 1)), .3, .5); or(pick(['blast1', 'blast2'], 'boom'), { vol: vol, pan: pan * .8, jit: .05, lpf: dist(vol), tag: 'boom' }, () => noise(1.2, .8, 500)); },
  boomSmall: (pan = 0, vol = 1) => { cap('boom', 3); duck(.55 + .3 * (1 - num(vol, 1)), .15, .4); or('blastSmall', { vol: .9 * vol, pan: pan * .8, jit: .08, lpf: dist(vol), tag: 'boom' }, () => noise(.6, .5, 700)); },
  enemyShot: (pan = 0, vol = 1, big) => { cap('enemy', 6); play(big ? 'laserBig' : pick(['laser1', 'laser2'], 'las'), { vol: (big ? .55 : .4) * vol, pan, rate: big ? .95 : 1, jit: .07, lpf: dist(vol), tag: 'enemy' }); },
  metal: (vol = 1) => { cap('hit', 4); play(pick(['metal1', 'metal2', 'metal3'], 'metal'), { vol: .5 * vol, rate: 1.05, jit: .08, tag: 'hit' }); },
  shieldHit: (pan = 0) => play('shield', { vol: .35, pan, rate: 1.4 }),
  pin: () => play('pin', { vol: .75, jit: .04 }),
  // hit markers
  hit: () => { cap('hm', 3); play('hm_hit', { vol: .7, jit: .04, tag: 'hm' }); },
  head: () => { cap('hm', 3); play('hm_head', { vol: .72, jit: .02, tag: 'hm' }); },
  kill: () => { cap('hm', 3); play('hm_kill', { vol: .85, jit: .02, tag: 'hm' }); },
  hurt: () => { duck(.6, .2, .4); or('hurt', { vol: .85, jit: .06 }, () => noise(.22, .35, 700)); },
  die: () => { heartbeat(false); or('die', { vol: .95, jit: .02 }, () => noise(.8, .3, 400)); },
  // optional weapon name ('rifle' | 'shotgun' | 'sniper' | 'pistol'); without it, the last gun fired
  reload: w => {
    w = GUNS[w] ? w : curGun; stopMech();
    const a = ac(); const wait = a ? Math.max(0, .28 - (a.currentTime - lastShot)) : 0;   // let the last shot ring first
    play('rl_' + w, { vol: .85, jit: .015, delay: wait, tag: 'reload' });
  },
  // staged reload, driven by hud.js in step with the gun animation (hud.RPLAN). stage: 'start' (opts {empty, ms}),
  // 'open' / 'out' / 'in' / 'bolt' / 'close' (mag-fed guns), 'shell' / 'pump' (shotgun), 'cancel'.
  // Each stage plays its own slice of the gun's reload recording (timings from assets/sfx/_src/foley.py).
  reloadStage: (w, stage) => {
    w = GUNS[w] ? w : curGun;
    if (stage === 'cancel') { stopMech(); return; }
    if (stage === 'start') { stopMech(); curGun = w; }
    if (stage === 'pump') { tagged('reload').forEach(v => kill(v, .03)); play('pump', { vol: .9, jit: .03, tag: 'reload' }); return; }
    const S = RSTAGE[w] && RSTAGE[w][stage]; if (!S) return;
    const o = stage === 'shell' ? S[(rr.shell = ((rr.shell | 0) + 1) % S.length)] : S;
    play('rl_' + w, { vol: .9, jit: .02, offset: o[0], dur: o[1], tag: 'reload' });
  },
  empty: () => play('dryfire', { vol: .9, jit: .05 }),
  // wave start: brass stab + drums; waveClear: short brass cadence
  wave: () => { duck(.45, 1.0, .6); cap('stinger', 2); play('wave', { vol: .85, jit: 0, tag: 'stinger' }); },
  waveClear: () => { duck(.5, 1.2, .8); cap('stinger', 2); play('waveclear', { vol: .85, jit: 0, tag: 'stinger' }); },
  heal: () => play('heal', { vol: .7, jit: .02 }),
  pickup: () => play('pickup', { vol: .7, jit: .03 }),
  // target acquired (keep it subtle: fires on every lock change)
  lock: () => { cap('lock', 1); play('lockon', { vol: .42, jit: .02, tag: 'lock' }); },
  block: () => play('shield', { vol: .4, rate: 1.2 }),
  // optional weapon name: the gun being switched to
  swap: w => { if (GUNS[w]) curGun = w; stopMech(); play('draw', { vol: .75, jit: .04 }); if (w === 'pistol') play('rack', { vol: .55, delay: .1, jit: .04, tag: 'reload' }); },
  // wasp arming close by
  beepFast: () => { cap('arm', 2); play('arm', { vol: .5, jit: .03, tag: 'arm' }); },
  // robot warping in
  spawn: (pan = 0, vol = 1) => { cap('warp', 3); play('warp', { vol: .5 * vol, pan, jit: .05, tag: 'warp' }); },
  // brass casing hitting the floor a moment after the shot
  casing: () => { cap('foley', 4); play(pick(['metal1', 'metal2', 'metal3'], 'case'), { vol: .12, rate: 2.6, jit: .12, delay: .32 + Math.random() * .12, tag: 'foley' }); },
  // heavy robot foot landing
  stomp: (pan = 0, vol = 1) => { cap('foley', 4); play('blastSmall', { vol: .22 * vol, rate: .55, jit: .1, pan, lpf: 900, tag: 'foley' }); },
  // robot powering down before it explodes
  powerDown: (pan = 0) => play('powerdown', { vol: .6, pan, jit: .05 }),
  // ---- old names, kept so every caller still works ----
  ui: () => sfx.tap(),
  beep: hi => sfx.tick(hi),
  zap: () => sfx.enemyShot()
};

// ---------------- music ----------------
// Each file is one seamless loop: `loop` seconds starting at MPRE (the file holds MPRE s of the loop's end before it
// and of its start after it, so the loop points land on identical audio whatever the MP3 decoder offset).
// combat and calm share tempo (128 BPM) and length, so switching between them stays on the beat.
const MPRE = .25;
const TRACKS = { menu: { loop: 55.384, gain: 1 }, combat: { loop: 30, gain: .85, sync: 1 }, calm: { loop: 30, gain: .8, sync: 1 } };
const mbuf = {}, mload = {}; let lru = [], cur = null, want = null, prefetched = false;
const maxDecoded = () => settings.gfx === 'saver' || document.body.classList.contains('gfx-saver') ? 1 : 2;
function keep(name) {                                            // drop decoded tracks we don't need (each is 10-20 MB)
  lru = lru.filter(n => n !== name); lru.push(name);
  while (lru.length > maxDecoded()) {
    const old = lru.find(n => n !== name && (!cur || n !== cur.name)); if (!old) break;
    lru = lru.filter(n => n !== old); delete mbuf[old];
  }
}
function loadTrack(name) {
  if (mbuf[name]) { keep(name); return Promise.resolve(mbuf[name]); }
  if (!mload[name]) mload[name] = fetch(`assets/music/${name}.mp3`).then(r => { if (!r.ok) throw new Error(r.status); return r.arrayBuffer(); })
    .then(b => A.decodeAudioData(b)).then(d => { mbuf[name] = d; keep(name); return d; })
    .catch(() => null).finally(() => { delete mload[name]; });
  return mload[name];
}
function prefetch() {                                            // warm the cache for the in-game tracks (no decode)
  if (prefetched) return; prefetched = true;
  setTimeout(() => ['combat', 'calm'].forEach(n => fetch(`assets/music/${n}.mp3`, { priority: 'low' }).then(r => r.blob()).catch(() => { })), 6000);
}
function fadeOut(c, fade) {
  const t = A.currentTime;
  try { c.g.gain.cancelScheduledValues(t); c.g.gain.setValueAtTime(c.g.gain.value, t); c.g.gain.linearRampToValueAtTime(0, t + Math.max(.03, fade)); c.s.stop(t + fade + .1); } catch (e) { }
}
function startTrack(name, b, fade) {
  const t = A.currentTime, T = TRACKS[name];
  let off = 0;
  if (cur && T.sync && TRACKS[cur.name].sync) off = (t - cur.t0) % T.loop;   // calm <-> combat: keep the beat
  if (cur) fadeOut(cur, fade);
  const s = A.createBufferSource(), g = A.createGain();
  s.buffer = b; s.loop = true; s.loopStart = MPRE; s.loopEnd = MPRE + T.loop;
  g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(T.gain, t + Math.max(.03, fade));
  s.connect(g).connect(musBus); s.start(t, MPRE + off);
  cur = { name, s, g, t0: t - off };
  if (name === 'menu') prefetch();
}
export const music = {
  // name: 'menu' | 'combat' | 'calm'. Crossfades (fade s) from whatever is playing. Safe to call before the first
  // tap (starts once sound is unlocked), while music is off (starts when switched on), and repeatedly.
  play(name, fade = 1) {
    if (!TRACKS[name]) return; want = name;
    if (!A || musicVol() <= 0) return;
    if (cur && cur.name === name) return;
    loadTrack(name).then(b => { if (b && want === name && musicVol() > 0 && (!cur || cur.name !== name)) startTrack(name, b, fade); });
  },
  stop(fade = 1) { want = null; if (cur && A) { fadeOut(cur, fade); cur = null; } },
  // apply settings.snd / music / musicVol / sfxVol now (they are also polled every 0.7 s)
  refresh() { applyVolumes(); },
  get current() { return cur ? cur.name : null; },
  duck
};

// pause everything while the page is hidden; resume when it comes back
document.addEventListener('visibilitychange', () => {
  if (!A) return;
  if (document.hidden) A.suspend().catch(() => { }); else A.resume().catch(() => { });
});
// the first user gesture unlocks audio (and starts any music asked for earlier)
const unlock = () => { ac(); ['click', 'touchend', 'keydown'].forEach(e => removeEventListener(e, unlock, true)); };
['click', 'touchend', 'keydown'].forEach(e => addEventListener(e, unlock, true));

// looping drone hum, volume follows the nearest drone
let hum = null;
export function humLevel(v) {
  if (!settings.snd || !A || !buf.hum) { if (hum) { hum.s.stop(); hum = null; } return; }
  if (!hum && v > 0) hum = play('hum', { vol: 0, loop: true, jit: 0 });
  if (hum) { hum.g.gain.setTargetAtTime(Math.min(.1, v * .1), A.currentTime, .15); if (v <= 0) { const h = hum; hum = null; setTimeout(() => { try { h.s.stop(); } catch (e) { } }, 400); } }
}
export const vib = p => { if (settings.vib && navigator.vibrate) try { navigator.vibrate(p); } catch (e) { } };
