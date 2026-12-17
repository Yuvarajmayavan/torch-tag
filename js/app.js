import { $, $$, esc, toast, show, settings, saveSettings, store } from './ui.js';
import { ac } from './audio.js';
import * as hud from './hud.js';
import * as cam from './cam.js';
import * as mp from './mp.js';
import { detect } from './detect.js';

let solo = null;                         // loaded on demand (three.js is big)
const loadSolo = async () => solo || (solo = await import('./solo.js'));

/* ---------- menu ---------- */
function refreshMenu() {
  $('#nameLbl').textContent = settings.name || 'Set your name';
  $('#avatar').textContent = (settings.name || '?').slice(0, 1).toUpperCase();
  const b = store.get('tt2-best', { score: 0, wave: 0 });
  $('#bestS').textContent = b.score.toLocaleString(); $('#bestS2').textContent = b.score.toLocaleString(); $('#bestW').textContent = b.wave;
  document.body.classList.toggle('lefty', !!settings.lefty);
}
function sheet(html) { $('#sheetIn').innerHTML = '<div class="grab"></div>' + html; $('#sheet').classList.add('on'); }
const closeSheet = () => $('#sheet').classList.remove('on');
$('#sheet').addEventListener('click', e => { if (e.target.id === 'sheet') closeSheet(); });

function askName(then) {
  sheet(`<h2>Your call sign</h2><p class="dim">Other players see this name.</p>
   <input id="nmIn" maxlength="12" placeholder="e.g. Yuvi" value="${esc(settings.name)}" autocomplete="nickname">
   <div style="height:12px"></div><button id="nmOk" style="width:100%">SAVE</button>`);
  const i = $('#nmIn'); setTimeout(() => i.focus(), 250);
  const ok = () => { const v = i.value.trim(); if (!v) return toast('Enter a name'); settings.name = v.slice(0, 12); saveSettings(); refreshMenu(); closeSheet(); then && then(); };
  $('#nmOk').onclick = ok; i.onkeydown = e => { if (e.key === 'Enter') ok(); };
}
const needName = then => settings.name ? then() : askName(then);

function mpSheet(mode) {
  sheet(`<h2>${mode === 'team' ? 'Team Battle' : 'Battle Royale'}</h2>
   <p class="dim">${mode === 'team' ? 'Red vs Blue, up to 4 per team. Wipe out the other team.' : 'Up to 8 players. Everyone for themselves. Last one standing wins.'}</p>
   <button id="sCreate" style="width:100%">CREATE ROOM</button>
   <div style="height:14px"></div><div class="dim d" style="letter-spacing:.14em">OR JOIN A FRIEND</div><div style="height:8px"></div>
   <div class="joinrow"><input id="sCode" maxlength="4" placeholder="ABCD" autocapitalize="characters" autocomplete="off"><button id="sJoin" class="ghost">JOIN</button></div>
   <p class="dim" style="margin-top:14px">Everyone needs internet. If phones can't connect on mobile data, join one phone's hotspot.</p>`);
  $('#sCreate').onclick = () => { closeSheet(); ac(); mp.createRoom(mode); };
  $('#sJoin').onclick = () => joinCode($('#sCode').value);
}
function joinCode(v) {
  const c = String(v || '').trim().toUpperCase(); if (!/^[A-Z]{4}$/.test(c)) return toast('Enter the 4-letter room code');
  needName(() => { closeSheet(); ac(); mp.joinRoom(c); });
}
function settingsSheet() {
  sheet(`<h2>Settings</h2>
   <div class="sw"><span>Sound effects</span><input type="checkbox" id="oSnd" ${settings.snd ? 'checked' : ''}></div>
   <div class="sw"><span>Vibration</span><input type="checkbox" id="oVib" ${settings.vib ? 'checked' : ''}></div>
   <div class="sw"><span>Left-handed controls<br><small class="dim">Fire button on the left</small></span><input type="checkbox" id="oLefty" ${settings.lefty ? 'checked' : ''}></div>
   <div class="sw" style="display:grid"><span>Drag-to-aim speed (solo)</span><input type="range" id="oSens" min=".4" max="2.2" step=".1" value="${settings.sens}"></div>
   <div class="sw" style="display:grid;gap:8px"><span>Graphics<br><small class="dim">Battery saver runs at 30 fps and lower resolution</small></span><div class="seg" id="oGfx">${['saver', 'balanced', 'high'].map(g => `<button data-v="${g}" class="${settings.gfx === g ? 'sel' : ''}">${{ saver: 'Battery saver', balanced: 'Balanced', high: 'High' }[g]}</button>`).join('')}</div></div>
   <div style="height:14px"></div>
   <div class="dim d" style="letter-spacing:.14em">FLASH RANGE TEST (2 PHONES)</div>
   <p class="dim">Check how far your phones can tag each other before a match.</p>
   <div class="row"><button class="ghost f" id="rBlink">THIS PHONE BLINKS</button><button class="ghost f" id="rDetect">THIS PHONE AIMS</button></div>
   <p class="dim" style="font-size:11px;margin-top:14px">Credits: 3D robots and guns by Quaternius (CC0). Sci-fi sounds by Kenney (CC0). Gunshot sounds "Bangs" by dklon (CC-BY 3.0, opengameart.org).</p>
   <div style="height:8px"></div><button style="width:100%" id="sDone">DONE</button>`);
  $('#oSnd').onchange = e => { settings.snd = e.target.checked; saveSettings(); };
  $('#oVib').onchange = e => { settings.vib = e.target.checked; saveSettings(); };
  $('#oLefty').onchange = e => { settings.lefty = e.target.checked; saveSettings(); refreshMenu(); };
  $('#oSens').oninput = e => { settings.sens = +e.target.value; saveSettings(); };
  $('#oGfx').onclick = e => { const b = e.target.closest('button'); if (!b) return; settings.gfx = b.dataset.v; saveSettings(); $('#oGfx').querySelectorAll('button').forEach(x => x.classList.toggle('sel', x === b)); toast('Applies next time a game starts'); };
  $('#rBlink').onclick = () => { closeSheet(); range('blink'); };
  $('#rDetect').onclick = () => { closeSheet(); range('detect'); };
  $('#sDone').onclick = closeSheet;
}
$('#bName').onclick = () => askName();
$('#bSettings').onclick = settingsSheet;
$$('.mode').forEach(b => b.onclick = async () => {
  ac(); const g = b.dataset.go;
  if (g === 'royale' || g === 'team') return needName(() => mpSheet(g));
  goLandscape(); const s = await loadSolo(); stopShow(); s.startSolo(g);
});
$('#bJoin').onclick = () => joinCode($('#jc').value);
$('#jc').onkeydown = e => { if (e.key === 'Enter') joinCode($('#jc').value); };

/* ---------- lobby ---------- */
$('#bLeave').onclick = () => mp.leave();
$('#bShare').onclick = () => mp.share();
$('#bSwitch').onclick = () => mp.switchTeam();
$('#bReady').onclick = () => mp.arm();
$('#bStart').onclick = () => mp.startMatch();
$$('#lSet .seg').forEach(g => g.addEventListener('click', e => { const b = e.target.closest('button'); if (b) mp.lobbySet(g.dataset.k, b.dataset.v); }));

/* ---------- play ---------- */
hud.bindControls();
const isSolo = () => document.body.dataset.mode === 'solo';
$('#bPause').onclick = () => {
  $('#pSnd').checked = settings.snd; $('#pVib').checked = settings.vib; $('#pFlick').checked = settings.flick; $('#pLefty').checked = settings.lefty;
  if (isSolo()) solo.setPaused(true); else { mp.renderBoard(); $('#pause').classList.add('on'); }
};
$('#pSnd').onchange = e => { settings.snd = e.target.checked; saveSettings(); };
$('#pVib').onchange = e => { settings.vib = e.target.checked; saveSettings(); };
$('#pFlick').onchange = e => { settings.flick = e.target.checked; saveSettings(); };
$('#pLefty').onchange = e => { settings.lefty = e.target.checked; saveSettings(); refreshMenu(); };
$('#bPortrait').onclick = () => document.body.classList.add('portraitok');
export async function goLandscape() { try { if (!document.fullscreenElement) await document.documentElement.requestFullscreen({ navigationUI: 'hide' }); await screen.orientation.lock('landscape'); } catch (e) { } }
$('#bResume').onclick = () => { if (isSolo()) solo.setPaused(false); else $('#pause').classList.remove('on'); };
$('#bRecenter').onclick = () => { solo && solo.recenter(); solo.setPaused(false); };
$('#bQuit').onclick = () => { $('#pause').classList.remove('on'); if (isSolo()) { solo.stopSolo(); cam.stop(); show('home'); refreshMenu(); } else mp.leave(); };
$('#bRetry').onclick = () => { goLandscape(); solo.startSolo('survival'); };
$('#bOverMenu').onclick = () => { cam.stop(); show('home'); refreshMenu(); };
new MutationObserver(() => { document.body.dataset.screen === 'home' ? startShow() : stopShow(); }).observe(document.body, { attributes: true, attributeFilter: ['data-screen'] });
$('#bAgain').onclick = () => mp.backToLobby();
$('#bEndLeave').onclick = () => mp.leave();
document.addEventListener('visibilitychange', () => { if (document.hidden && isSolo() && solo && document.body.dataset.screen === 'play') solo.setPaused(true); });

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
const SHOW = [['rifle', 'AR-7', 'ASSAULT RIFLE · FULL AUTO', [45, 95, 90, 70]], ['shotgun', 'BREACHER', 'PUMP SHOTGUN · CLOSE RANGE', [85, 25, 25, 45]], ['sniper', 'LONGSHOT', 'SNIPER · ONE-SHOT TAG', [100, 12, 20, 35]]];
const statHtml = v => ['DAMAGE', 'FIRE RATE', 'MAGAZINE', 'HANDLING'].map((n, i) => `<div><span>${n}</span><i style="--v:${v[i]}%"></i></div>`).join('');
let show3d = null, showI = 0;
async function startShow() {
  try { if (!show3d) { const m = await import('./gun3d.js'); show3d = m.createShowcase($('#showc')); show3d.setWeapon(SHOW[0][0]); } show3d.start(); } catch (e) { console.warn(e); }
}
function stopShow() { show3d && show3d.stop(); }
function setShow(d) { showI = (showI + d + SHOW.length) % SHOW.length; const [w, n, t, v] = SHOW[showI]; $('#wName').innerHTML = `${n}<small id="wDesc">${t}</small>`; $('#wStats').innerHTML = statHtml(v); show3d && show3d.setWeapon(w); }
$('#wPrev').onclick = () => setShow(-1); $('#wNext').onclick = () => setShow(1);
$('#wStats').innerHTML = statHtml(SHOW[0][3]);

/* ---------- splash: tap = fullscreen + landscape + sound on ---------- */
$('#splash').onclick = () => { ac(); goLandscape(); show('home'); };
$('#bPlay').onclick = () => { ac(); goLandscape(); show('modes'); };
$('#bModesBack').onclick = () => show('home');

/* ---------- start ---------- */
refreshMenu();
const q = new URLSearchParams(location.search).get('room');
if (q) { $('#jc').value = q.toUpperCase().slice(0, 4); setTimeout(() => toast('Tap JOIN to enter room ' + q.toUpperCase()), 400); }
if ('serviceWorker' in navigator) navigator.serviceWorker.register('sw.js').catch(() => { });
