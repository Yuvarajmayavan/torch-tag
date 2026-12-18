import { $, $$, esc, toast, show, settings, saveSettings, store, notice, loading } from './ui.js';
import { ac, sfx, vib, music } from './audio.js';
import * as hud from './hud.js';
import * as cam from './cam.js';
import * as mp from './mp.js';
import * as track from './track.js';
import { detect } from './detect.js';
import { requestAR, arWanted, arSupported, xrReady } from './xr.js';

export const VERSION = '7.2.0';
let solo = null;                         // loaded on demand (three.js is big)
const loadSolo = async () => solo || (solo = await import('./solo.js'));
let lastSolo = 'survival';

/* ---------- menu ---------- */
const commas = n => String(Math.round(+n || 0)).replace(/\B(?=(\d{3})+(?!\d))/g, ',');
function refreshMenu() {
  $('#nameLbl').textContent = settings.name || 'Set your name';
  $('#avatar').textContent = (settings.name || '?').slice(0, 1).toUpperCase();
  const b = store.get('tt2-best', { score: 0, wave: 0 });
  $('#bestS').textContent = commas(b.score); $('#bestS2').textContent = commas(b.score); $('#bestW').textContent = b.wave;
  document.body.classList.toggle('lefty', !!settings.lefty);
  hud.applyLayout();   // places the floating controls (mirrored when left-handed) and shows/hides the left FIRE button
  document.body.classList.toggle('gfx-saver', settings.gfx === 'saver');
  document.body.classList.toggle('gfx-high', settings.gfx === 'high');
}
function sheet(html, wide) {
  const i = $('#sheetIn'); i.className = 'in' + (wide ? ' wide' : '');
  i.innerHTML = '<div class="grab"></div><button class="icon-b shx" data-close aria-label="Close"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round"><path d="M6 6l12 12M18 6L6 18"/></svg></button>' + html;
  i.querySelector('[data-close]').onclick = closeSheet; i.scrollTop = 0; $('#sheet').classList.add('on');
}
const closeSheet = () => $('#sheet').classList.remove('on');
$('#sheet').addEventListener('click', e => { if (e.target.id === 'sheet') closeSheet(); });
addEventListener('keydown', e => { if (e.key === 'Escape') { closeSheet(); $('#dlg').classList.remove('on'); } });

function askName(then) {
  sheet(`<span class="k">PROFILE</span><h2>Your call sign</h2><p class="dim">Other players see this name in the lobby and kill feed.</p>
   <input id="nmIn" maxlength="12" placeholder="e.g. Yuvi" value="${esc(settings.name)}" autocomplete="nickname">
   <div style="height:12px"></div><button id="nmOk" class="cta" style="width:100%">SAVE</button>`);
  const i = $('#nmIn'); setTimeout(() => i.focus(), 250);
  const ok = () => { const v = i.value.trim(); if (!v) return toast('Enter a name', 2000, 'err'); settings.name = v.slice(0, 12); saveSettings(); refreshMenu(); closeSheet(); then && then(); };
  $('#nmOk').onclick = ok; i.onkeydown = e => { if (e.key === 'Enter') ok(); };
}
const needName = then => settings.name ? then() : askName(then);

function mpSheet(mode) {
  sheet(`<span class="k">MULTIPLAYER</span><h2>${mode === 'team' ? 'Team Battle' : 'Battle Royale'}</h2>
   <p class="dim">${mode === 'team' ? 'Red vs Blue, up to 4 per team. Wipe out the other team.' : 'Up to 8 players. Everyone for themselves. Last one standing wins.'}</p>
   <button id="sCreate" class="cta" style="width:100%">CREATE ROOM</button>
   <div class="sec">OR JOIN A FRIEND</div><div style="height:8px"></div>
   <div class="joinrow"><input id="sCode" maxlength="4" placeholder="ABCD" autocapitalize="characters" autocomplete="off" aria-label="Room code"><button id="sJoin" class="ghost">JOIN</button></div>
   <p class="dim" style="margin-top:14px">Everyone needs internet. If phones can't connect on mobile data, join one phone's hotspot. <a href="#" id="sHow" style="color:var(--acc)">How multiplayer works</a></p>`);
  $('#sCreate').onclick = () => { closeSheet(); ac(); if (mpLoad('CREATING ROOM') !== false) mp.createRoom(mode); };
  $('#sJoin').onclick = () => joinCode($('#sCode').value);
  $('#sCode').onkeydown = e => { if (e.key === 'Enter') joinCode($('#sCode').value); };
  $('#sHow').onclick = e => { e.preventDefault(); howTo('mp'); };
}
function joinCode(v) {
  const c = String(v || '').trim().toUpperCase(); if (!/^[A-Z]{4}$/.test(c)) return toast('Enter the 4-letter room code', 2600, 'err');
  needName(() => { closeSheet(); ac(); if (mpLoad('JOINING ' + c) !== false) mp.joinRoom(c); });
}

/* ---------- connecting screen for multiplayer: hides when the lobby (or home, on failure) shows ---------- */
let mpL = null, mpCreep = 0;
function mpLoad(title) {
  if (typeof Peer === 'undefined') { notice('Multiplayer unavailable', 'The network library did not load. Check your internet connection, then reload the game.', { kind: 'err', ok: 'RELOAD', alt: 'CLOSE', onOk: () => location.reload() }); return false; }
  mpL = loading(title, 'MULTIPLAYER'); mpL.step(.15, 'Contacting game server');
  const mine = mpL; setTimeout(() => { if (mpL === mine) { mp.leave(); mpLoadEnd(); notice('Connection timed out', 'Could not reach the game server. Check your internet, or connect both phones to the same Wi-Fi or hotspot.', { kind: 'err' }); } }, 22000);
  let p = .15; clearInterval(mpCreep); mpCreep = setInterval(() => { p = Math.min(.9, p + (.9 - p) * .08); mpL && mpL.step(p, p > .5 ? 'Waiting for the room to answer' : 'Contacting game server'); }, 400);
}
function mpLoadEnd() { clearInterval(mpCreep); if (mpL) { mpL.done(); mpL = null; } }

/* ---------- how to play / first run ---------- */
const STEP = (n, t, d) => `<div class="step"><i>${n}</i><b>${t}</b><span>${d}</span></div>`;
const PRIV = `<div class="privacy"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 3l8 3v6c0 4.5-3.4 8.4-8 9-4.6-.6-8-4.5-8-9V6z"/><path d="M8.5 12l2.5 2.5 4.5-5"/></svg><span>Torch Tag uses your camera to show the game in your room. Video stays on your phone; nothing is recorded or uploaded.</span></div>`;
function howTo(kind = 'solo', then) {
  const solo = kind === 'solo';
  sheet(`<span class="k">${solo ? 'HOW TO PLAY · SOLO' : 'HOW TO PLAY · MULTIPLAYER'}</span><h2>${solo ? 'Robots in your room' : 'Real-world laser tag'}</h2>
   ${PRIV}
   <div class="steps">${solo
      ? STEP(1, 'ALLOW CAMERA', 'Tap Allow when asked. Stand where you can turn around freely.') + STEP(2, 'TURN TO AIM', 'Hold the phone like a gun and turn your body. Red arrows point at robots off-screen.') + STEP(3, 'FIRE + AIM', 'Hold anywhere on the right half of the screen to fire; slide to turn. Tap the left half to aim. Prefer buttons? Settings · Controls.') + STEP(4, 'RELOAD', 'Tap the reload button or flick the phone up. Tap the gun button to cycle rifle, shotgun, sniper and the VIPER-9 pistol; hold it to inspect.')
      : STEP(1, 'ONE PHONE HOSTS', 'Create a room and share the 4-letter code. Everyone joins it.') + STEP(2, 'ARM CAMERA & FLASH', 'Each phone blinks its flash in a unique code. Screen faces you, flash points out.') + STEP(3, 'LOCK ON', 'Put a player inside the aim box. It locks to them by body and flash. Hold the right half of the screen to fire, tap the left half to aim.') + STEP(4, 'STAY SAFE', 'Play in an open space. Don\'t run, and keep the flash away from eyes up close.')}</div>
   <p class="dim">Headshots do the most damage (gold marker). ${solo ? 'Between waves you get health and grenades back.' : 'You respawn with a short shield unless lives run out.'}</p>
   <button id="htGo" class="cta" style="width:100%">${then ? 'GOT IT · START' : 'GOT IT'}</button>
   ${solo ? '' : '<p class="dim" style="font-size:12px">Needs Chrome on Android with a back flash. iPhones can play Solo only.</p>'}`, true);
  $('#htGo').onclick = () => { store.set('tt2-howto-' + kind, 1); closeSheet(); then && then(); };
}

/* ---------- settings ---------- */
function settingsSheet() {
  sheet(`<span class="k">OPTIONS</span><h2>Settings</h2>
   <div class="sec">SOUND &amp; FEEL</div>
   <div class="sw"><span>Sound effects</span><input type="checkbox" id="oSnd" ${settings.snd ? 'checked' : ''}></div>
   <div class="sw" style="display:grid;gap:4px"><span>Effects volume</span><input type="range" id="oSfxV" min="0" max="1" step=".05" value="${settings.sfxVol}"></div>
   <div class="sw"><span>Music</span><input type="checkbox" id="oMusic" ${settings.music > 0 ? 'checked' : ''}></div>
   <div class="sw" style="display:grid;gap:4px"><span>Music volume</span><input type="range" id="oMusicV" min="0" max="1" step=".05" value="${settings.music > 0 ? settings.music : settings.musicLast}"></div>
   <div class="sw"><span>Show FPS counter<br><small class="dim">Solo: frame rate and load, top left (for testing smoothness)</small></span><input type="checkbox" id="oFps" ${settings.fps ? 'checked' : ''}></div>
   <div class="sw"><span>Vibration</span><input type="checkbox" id="oVib" ${settings.vib ? 'checked' : ''}></div>
   <div class="sec">CONTROLS</div>
   <div class="sw" style="display:grid;gap:8px;border:0"><div class="seg" id="oCtl">${[['half', 'Half screen'], ['buttons', 'Buttons']].map(([v, t]) => `<button data-v="${v}" class="${settings.ctl === v ? 'sel' : ''}">${t}</button>`).join('')}</div><small class="dim" id="oCtlNote">${ctlNote(settings.ctl)}</small></div>
   <button class="ghost" style="width:100%;margin:6px 0" id="oLayout">CUSTOMISE CONTROLS</button>
   <div class="sw"><span>Left-handed controls<br><small class="dim">Mirror all buttons</small></span><input type="checkbox" id="oLefty" ${settings.lefty ? 'checked' : ''}></div>
   <div class="sw"><span>Second FIRE button<br><small class="dim">Extra FIRE on the other side</small></span><input type="checkbox" id="oFire2" ${settings.fire2 ? 'checked' : ''}></div>
   <div class="sw"><span>Flick to reload<br><small class="dim">Flick the phone up quickly to reload</small></span><input type="checkbox" id="oFlick" ${settings.flick ? 'checked' : ''}></div>
   <div class="sw" style="display:grid;gap:4px"><span>Drag-to-aim speed <small class="dim">(solo)</small></span><input type="range" id="oSens" min=".4" max="2.2" step=".1" value="${settings.sens}"></div>
   <div class="sec">GRAPHICS</div>
   <div class="sw" style="display:grid;gap:8px;border:0"><div class="seg" id="oGfx">${['saver', 'balanced', 'high'].map(g => `<button data-v="${g}" class="${settings.gfx === g ? 'sel' : ''}">${{ saver: 'Battery saver', balanced: 'Balanced', high: 'High' }[g]}</button>`).join('')}</div><small class="dim" id="oGfxNote">${gfxNote(settings.gfx)}</small></div>
   <div class="sec">SOLO WORLD TRACKING</div>
   <div class="sw" style="display:grid;gap:8px;border:0"><div class="seg" id="oTrack">${[['ar', 'Room (ARCore)'], ['gyro', 'Gyro only']].map(([v, t]) => `<button data-v="${v}" class="${(settings.track === 'gyro' || !arSupported() ? 'gyro' : 'ar') === v ? 'sel' : ''}" ${v === 'ar' && !arSupported() ? 'disabled' : ''}>${t}</button>`).join('')}</div><small class="dim" id="oTrackNote">${trackNote()}</small></div>
   <div class="sec">FLASH RANGE TEST · 2 PHONES</div>
   <p class="dim">Check how far your phones can tag each other before a match.</p>
   <div class="row"><button class="ghost f" id="rBlink">THIS PHONE BLINKS</button><button class="ghost f" id="rDetect">THIS PHONE AIMS</button></div>
   <div class="sec">HELP</div>
   <div class="row"><button class="ghost f" id="oHowS">HOW TO PLAY: SOLO</button><button class="ghost f" id="oHowM">MULTIPLAYER</button></div>
   <details class="cred"><summary>CREDITS</summary>3D robots and guns by Quaternius (CC0). Music and most sound effects are original. Shield and robot-metal hits: Kenney (CC0). Body tracking: MediaPipe Pose (Apache 2.0).</details>
   <p class="dim" style="font-size:11px;letter-spacing:.14em">TORCH TAG v${VERSION}</p>
   <button class="cta" style="width:100%" id="sDone">DONE</button>`);
  $('#oSnd').onchange = e => { settings.snd = e.target.checked; saveSettings(); };
  $('#oFps').onchange = e => { settings.fps = e.target.checked; saveSettings(); };
  $('#oVib').onchange = e => { settings.vib = e.target.checked; saveSettings(); if (settings.vib) vib(30); };
  $('#oSfxV').onchange = e => { settings.sfxVol = +e.target.value; saveSettings(); sfx.tap(); };
  $('#oMusic').onchange = e => { setMusic(e.target.checked); $('#oMusicV').value = settings.musicLast; };
  $('#oMusicV').onchange = e => { const v = +e.target.value; if (v > 0) settings.musicLast = v; settings.music = v; $('#oMusic').checked = v > 0; saveSettings(); };
  $('#oCtl').onclick = e => { const b = e.target.closest('button'); if (!b) return; setCtl(b.dataset.v); $('#oCtl').querySelectorAll('button').forEach(x => x.classList.toggle('sel', x === b)); $('#oCtlNote').textContent = ctlNote(settings.ctl); };
  $('#oFire2').onchange = e => { settings.fire2 = e.target.checked; saveSettings(); hud.applyLayout(); };
  $('#oLayout').onclick = () => { closeSheet(); hud.openLayoutEditor(() => settingsSheet()); };
  $('#oLefty').onchange = e => { settings.lefty = e.target.checked; saveSettings(); refreshMenu(); };
  $('#oFlick').onchange = e => { settings.flick = e.target.checked; saveSettings(); };
  $('#oSens').oninput = e => { settings.sens = +e.target.value; saveSettings(); };
  $('#oTrack').onclick = e => { const b = e.target.closest('button'); if (!b || b.disabled) return; settings.track = b.dataset.v; saveSettings(); $('#oTrack').querySelectorAll('button').forEach(x => x.classList.toggle('sel', x === b)); $('#oTrackNote').textContent = trackNote(); };
  $('#oGfx').onclick = e => { const b = e.target.closest('button'); if (!b) return; settings.gfx = b.dataset.v; saveSettings(); refreshMenu(); $('#oGfx').querySelectorAll('button').forEach(x => x.classList.toggle('sel', x === b)); $('#oGfxNote').textContent = gfxNote(settings.gfx); };
  $('#rBlink').onclick = () => { closeSheet(); range('blink'); };
  $('#rDetect').onclick = () => { closeSheet(); range('detect'); };
  $('#oHowS').onclick = () => howTo('solo'); $('#oHowM').onclick = () => howTo('mp');
  $('#sDone').onclick = closeSheet;
}
// Music on/off keeps the last volume so switching back on restores it.
function setMusic(on) {
  if (on) settings.music = settings.musicLast || .5;
  else { if (settings.music > 0) settings.musicLast = settings.music; settings.music = 0; }
  saveSettings();
}
// Controls: 'half' = touch anywhere on a screen half to fire / aim; 'buttons' = the floating FIRE + AIM buttons
function setCtl(v) { settings.ctl = v === 'buttons' ? 'buttons' : 'half'; saveSettings(); hud.applyLayout(); }
function ctlNote(c) { return c === 'buttons' ? 'Floating FIRE and AIM buttons. Move them in Customise controls.' : (settings.lefty ? 'Left half fires (hold, slide to turn). Tap the right half to aim.' : 'Right half fires (hold, slide to turn). Tap the left half to aim.'); }
function trackNote() {
  if (!arSupported()) return 'Room tracking needs Chrome on Android with Google Play Services for AR. This phone uses the gyro: the robots turn with you, but walking moves them with you.';
  return arWanted() ? 'Robots, bullet holes and the floor stay fixed in your room, even when you walk. Best accuracy.' : 'Gyro only: turning works, walking drags the robots along. Use if room tracking misbehaves.';
}
function gfxNote(g) { return { saver: '30 fps, lower resolution, fewer effects. Coolest and longest battery.', balanced: 'Smooth 60 fps with most effects. Recommended.', high: 'Full resolution and anti-aliasing. Uses more battery.' }[g] + ' Applies from the next game.'; }

$('#bName').onclick = () => askName();
$('#bSettings').onclick = settingsSheet;
$('#bHelp').onclick = () => howTo('solo');
$$('.mode').forEach(b => b.onclick = () => {
  ac(); const g = b.dataset.go;
  if (g === 'royale' || g === 'team') return needName(() => store.get('tt2-howto-mp') ? mpSheet(g) : howTo('mp', () => mpSheet(g)));
  if (!store.get('tt2-howto-solo')) return howTo('solo', () => startSoloMode(g));
  startSoloMode(g);
});
$('#bJoin').onclick = () => joinCode($('#jc').value);
$('#jc').onkeydown = e => { if (e.key === 'Enter') joinCode($('#jc').value); };

/* ---------- solo start with a real loading screen ---------- */
const SOLO_MODELS = [['Enemy_EyeDrone', 'drones'], ['Enemy_QuadShell', 'walkers'], ['Enemy_Trilobite', 'heavy robots'], ['Gun_Rifle', 'weapons'], ['Gun_Shotgun', 'weapons'], ['Gun_Sniper', 'weapons']];
let soloTok = 0;
async function startSoloMode(g) {
  lastSolo = g; const tok = ++soloTok, stale = () => tok !== soloTok;   // a quit or a newer start cancels this one
  const xrp = requestAR();                         // inside the tap: AR room tracking (null: gyro view)
  if (xrp) xrp.then(x => { if (!x) goLandscape(); }); else goLandscape();
  stopShow(); sfx.start();
  const L = loading(g === 'training' ? 'TRAINING' : 'SURVIVAL', 'SOLO');
  try {
    L.step(.06, 'Loading 3D engine');
    const s = await loadSolo(); if (stale()) { if (xrp) xrp.then(x => x && x.end().catch(() => { })); return; } L.step(.3, 'Loading robots');
    try {               // warm the shared model cache so we can show real progress (solo.js reuses it)
      const A = await import('./assets.js'); let n = 0;
      await Promise.all(SOLO_MODELS.map(([m, lbl]) => A.loadModel(m).then(() => L.step(.3 + .5 * (++n / SOLO_MODELS.length), 'Loading ' + lbl)).catch(() => { })));
    } catch (e) { }
    if (stale()) { if (xrp) xrp.then(x => x && x.end().catch(() => { })); return; }
    L.step(.85, xrp ? 'Starting room tracking · move the phone slowly' : cam.live() ? 'Starting' : 'Starting camera · tap Allow if asked');
    $('#oKind').textContent = (g === 'training' ? 'TRAINING' : 'SURVIVAL') + ' RESULTS';
    s.setXrEndHandler(() => { cam.stop(); show('home'); refreshMenu(); });
    await s.startSolo(g, xrp);
    if (stale()) return;
    L.done();
    if (document.body.classList.contains('nocam')) setTimeout(() => hud.notify('NO CAMERA · PLAYING IN A 3D ROOM', 'warn', 3500), 600);
  } catch (e) {
    console.warn(e);
    const gl = (() => { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (x) { return false; } })();
    const why = String(e && e.message || e || '').slice(0, 90);
    L.fail(gl ? 'Could not load the game. Check your internet and try again.' + (why ? ' (' + why + ')' : '') : 'This browser cannot show 3D graphics. Open the game in Chrome with hardware acceleration on.', () => startSoloMode(g), () => { soloTok++; try { solo && solo.stopSolo(); } catch (x) { } cam.stop(); show('modes'); });
  }
}

/* ---------- lobby ---------- */
$('#bLeave').onclick = () => notice('Leave the room?', 'You will leave this room. You can join again with the same code.', { tag: 'ROOM ' + ($('#lCode').textContent || ''), ok: 'LEAVE', alt: 'STAY', onOk: () => mp.leave() });
$('#bShare').onclick = () => mp.share();
$('#bSwitch').onclick = () => mp.switchTeam();
$('#bReady').onclick = async () => {
  $('#bReady').disabled = true; $('#bReady').textContent = '📷 …';
  try { await mp.arm(); } finally { $('#bReady').disabled = false; }
  if (!cam.live()) { $('#bReady').textContent = '📷 ARM'; return camHelp(); }
  poseStatus();
};
$('#bStart').onclick = () => mp.startMatch();
$$('#lSet .seg').forEach(g => g.addEventListener('click', e => { const b = e.target.closest('button'); if (b) mp.lobbySet(g.dataset.k, b.dataset.v); }));
function camHelp() {
  notice('Camera is blocked', '', { kind: 'err', ok: 'TRY AGAIN', alt: 'CLOSE', onOk: () => $('#bReady').click(),
    html: `<p>Torch Tag needs the camera to see other players and blink your flash.</p><p>In Chrome: tap the <b>lock icon</b> next to the address, open <b>Permissions</b>, set <b>Camera</b> to Allow, then try again.</p>` });
}
// body-tracking model status in the lobby (loads in the background after arming)
function poseStatus() {
  const el = $('#lTrk'); if (!el || !track.initPose) return;
  el.className = ''; el.textContent = '🧍 …';
  try { track.initPose().then(() => { el.className = 'ok'; el.textContent = '🧍 ✓'; }, () => { el.className = 'warn'; el.textContent = '🧍 ✗ · 🔦 ONLY'; }); } catch (e) { }
}

/* ---------- play ---------- */
hud.bindControls();
const isSolo = () => document.body.dataset.mode === 'solo';
$('#bPause').onclick = () => {
  $('#pSnd').checked = settings.snd; $('#pVib').checked = settings.vib; $('#pFlick').checked = settings.flick; $('#pLefty').checked = settings.lefty; $('#pMusic').checked = settings.music > 0; $('#pHalf').checked = settings.ctl !== 'buttons';
  if (isSolo()) solo.setPaused(true); else { mp.renderBoard(); $('#pause').classList.add('on'); }
};
$('#pSnd').onchange = e => { settings.snd = e.target.checked; saveSettings(); };
$('#pVib').onchange = e => { settings.vib = e.target.checked; saveSettings(); };
$('#pFlick').onchange = e => { settings.flick = e.target.checked; saveSettings(); };
$('#pLefty').onchange = e => { settings.lefty = e.target.checked; saveSettings(); refreshMenu(); };
$('#pMusic').onchange = e => setMusic(e.target.checked);
$('#pHalf').onchange = e => setCtl(e.target.checked ? 'half' : 'buttons');
$('#pLayout').onclick = () => hud.openLayoutEditor();   // opens over the pause panel; the game stays paused (hud timers freeze while editing)
$('#pHelp').onclick = () => howTo(isSolo() ? 'solo' : 'mp');
$('#bPortrait').onclick = () => document.body.classList.add('portraitok');
export async function goLandscape() { try { if (!document.fullscreenElement) await document.documentElement.requestFullscreen({ navigationUI: 'hide' }); await screen.orientation.lock('landscape'); } catch (e) { } }
$('#bResume').onclick = () => { if (isSolo()) solo.setPaused(false); else $('#pause').classList.remove('on'); };
$('#bRecenter').onclick = () => { solo && solo.recenter(); solo.setPaused(false); };
$('#bQuit').onclick = () => {
  const quit = () => { $('#pause').classList.remove('on'); if (isSolo()) { soloTok++; solo.stopSolo(); cam.stop(); show('home'); refreshMenu(); } else mp.leave(); };
  notice(isSolo() ? 'Quit this run?' : 'Leave the match?', isSolo() ? 'Your score for this run will be lost.' : 'You will leave the room. The match goes on without you.', { ok: 'QUIT', alt: 'KEEP PLAYING', onOk: quit });
};
$('#bRetry').onclick = () => startSoloMode(lastSolo);
$('#bOverMenu').onclick = () => { cam.stop(); goLandscape(); show('home'); refreshMenu(); };
new MutationObserver(() => {
  const sc = document.body.dataset.screen;
  sc === 'home' ? startShow() : stopShow();
  if (sc === 'home') refreshMenu();
  if (sc === 'home' || sc === 'modes' || sc === 'lobby') music.play('menu');
  if (mpL && (sc === 'lobby' || sc === 'home' || sc === 'play')) mpLoadEnd();
}).observe(document.body, { attributes: true, attributeFilter: ['data-screen'] });
$('#bAgain').onclick = () => mp.backToLobby();
$('#bEndLeave').onclick = () => mp.leave();
document.addEventListener('visibilitychange', () => { if (document.hidden && isSolo() && solo && document.body.dataset.screen === 'play') solo.setPaused(true); });

/* ---------- menu feedback: a soft click + light tick on every menu button (not the in-game HUD) ---------- */
document.addEventListener('pointerdown', e => {
  const b = e.target.closest && e.target.closest('button'); if (!b || b.disabled) return;
  if (b.closest('#play') && !b.closest('#pause')) return;     // in-game buttons have their own sounds
  try { /Back|Leave/.test(b.id) || b.classList.contains('ghost') ? sfx.back() : b.id === 'bPlay' ? sfx.confirm() : sfx.tap(); } catch (x) { } vib(8);
}, { passive: true });

/* ---------- flash range test ---------- */
let rangeT = 0;
async function range(kind) {
  show('range'); const ok = await cam.start(true); if (!ok) { show('home'); return; }
  const chip = 150, clock = () => performance.timeOrigin + performance.now();
  cam.setClock(clock);
  if (kind === 'blink') {
    $('#rBox').style.display = 'none'; $('#rGraph').style.display = 'none';
    $('#rTxt').textContent = cam.S.torchOK ? 'BLINKING · point this flash at the other phone' : 'No flash found on this phone';
    cam.setBeacon(() => ({ chip, shift: 0, clock })); return;
  }
  $('#rBox').style.display = ''; $('#rGraph').style.display = ''; cam.setSampling(true);
  clearInterval(rangeT); rangeT = setInterval(() => {
    const H = cam.H, r = detect(H.t, H.v[4], clock(), chip, [{ id: 'A', slot: 0 }], { lagMax: chip * 31, margin: 0 });
    const g = $('#rGraph'), w = g.width = g.clientWidth * devicePixelRatio, h = g.height = g.clientHeight * devicePixelRatio, x = g.getContext('2d');
    const t1 = clock(), t0 = t1 - 3500, v = H.v[4]; let mn = 255, mx = 0; for (const a of v) { mn = Math.min(mn, a); mx = Math.max(mx, a); }
    const sp = Math.max(10, mx - mn); x.strokeStyle = r.id ? '#3dff9a' : '#fff'; x.lineWidth = 2 * devicePixelRatio; x.beginPath();
    H.t.forEach((t, i) => { const X = (t - t0) / 3500 * w, Y = h - (v[i] - mn) / sp * (h - 8) - 4; i ? x.lineTo(X, Y) : x.moveTo(X, Y); }); x.stroke();
    $('#rTxt').textContent = r.id ? `LOCKED ✓  signal ${Math.round(r.score * 100)}%` : r.sd < 5 ? 'No blinking light in the box' : `Searching… ${Math.round(Math.max(0, r.score) * 100)}%`;
    $('#rBox').style.borderColor = r.id ? '#3dff9a' : '#fff';
  }, 150);
}
$('#bRangeStop').onclick = () => { clearInterval(rangeT); cam.setSampling(false); cam.stop(); show('home'); location.reload(); };

/* ---------- menu weapon showcase ---------- */
const SHOW = [['rifle', 'AR-7', 'ASSAULT RIFLE · FULL AUTO', [45, 95, 90, 70]], ['shotgun', 'BREACHER', 'PUMP SHOTGUN · CLOSE RANGE', [85, 25, 25, 45]], ['sniper', 'LONGSHOT', 'SNIPER · ONE-SHOT TAG', [100, 12, 20, 35]], ['pistol', 'VIPER-9', 'SIDEARM · SEMI-AUTO · FAST DRAW', [55, 60, 40, 95]]];
const statHtml = v => ['DAMAGE', 'FIRE RATE', 'MAGAZINE', 'HANDLING'].map((n, i) => `<div><span>${n}</span><i style="--v:${v[i]}%"></i></div>`).join('');
let show3d = null, showI = 0;
async function startShow() {
  try { if (!show3d) { const m = await import('./gun3d.js'); show3d = m.createShowcase($('#showc')); show3d.setWeapon(SHOW[showI][0]); } show3d.start(); } catch (e) { console.warn(e); }
}
function stopShow() { show3d && show3d.stop(); }
function setShow(d) { showI = (showI + d + SHOW.length) % SHOW.length; const [w, n, t, v] = SHOW[showI]; $('#wName').innerHTML = `${n}<small id="wDesc">${t}</small>`; $('#wStats').innerHTML = statHtml(v); show3d && show3d.setWeapon(w); }
$('#wPrev').onclick = () => setShow(-1); $('#wNext').onclick = () => setShow(1);
// swipe the stats strip (or the name above the gun) left / right to change weapon; dragging the gun itself spins it
for (const el of [$('#wStats').parentElement, $('#wName')]) {
  let sx = null, sy = 0;
  el.addEventListener('pointerdown', e => { sx = e.clientX; sy = e.clientY; }, { passive: true });
  el.addEventListener('pointerup', e => {
    if (sx == null) return; const dx = e.clientX - sx, dy = e.clientY - sy; sx = null;
    if (Math.abs(dx) > 36 && Math.abs(dx) > Math.abs(dy) * 1.3) setShow(dx < 0 ? 1 : -1);
  }, { passive: true });
  el.addEventListener('pointercancel', () => { sx = null; }, { passive: true });
}
$('#wStats').innerHTML = statHtml(SHOW[0][3]);

/* ---------- splash: tap = fullscreen + landscape + sound on ---------- */
$('#splash').onclick = () => { ac(); goLandscape(); show('home'); };
$('#bPlay').onclick = () => { ac(); goLandscape(); show('modes'); };
$('#bModesBack').onclick = () => show('home');

/* ---------- start ---------- */
$('#verS').textContent = 'v' + VERSION;
refreshMenu();
const q = new URLSearchParams(location.search).get('room');
if (q) { $('#jc').value = q.toUpperCase().slice(0, 4); setTimeout(() => toast('Tap JOIN to enter room ' + q.toUpperCase()), 400); }
if ('serviceWorker' in navigator) navigator.serviceWorker.register('sw.js', { updateViaCache: 'none' }).catch(() => { });
