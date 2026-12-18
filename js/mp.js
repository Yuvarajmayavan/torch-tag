// Multiplayer: Battle Royale (last one standing) and Team Battle (up to 4v4).
// One phone hosts and is the referee; everyone connects to it with a 4-letter room code.
import { detect, SHIFT } from './detect.js';
import * as cam from './cam.js';
import * as hud from './hud.js';
import { W, NADE, ICON, arsenal } from './hud.js';
import { $, esc, toast, show, settings, fmt, notice } from './ui.js';
import { sfx, vib, ac, HAPTIC, music } from './audio.js';
import * as track from './track.js';
// bullet burns on people: loaded after the menu (decals.js pulls in three.js)
let mpMarks = { use() {}, add() {}, draw() {}, block() {}, clear() {} };
import('./decals.js').then(m => { mpMarks = m.mpMarks; }).catch(() => {});
import * as enrol from './enrol.js';
import { decode as decodeLook, encode as encodeLook, addLive } from './appear.js';

const PREFIX = 'torchtag-v2-', MAXP = 8, RESPAWN = 5000, SHIELD = 2500;
export const COLORS = ['#2ef2ff', '#ff3df0', '#9dff3a', '#ffb627', '#9b8cff', '#ff7a45', '#3dffd0', '#f4f4f4'];
export const TEAMC = ['#ff3b5c', '#3aa0ff'], TEAMN = ['RED', 'BLUE'];
const now = () => performance.timeOrigin + performance.now();
let offset = 0; const gnow = () => now() + offset;
const S = { peer: null, isHost: false, me: null, code: '', host: null, conns: new Map(), st: null, rtt: 0, meta: {} };
let pingT = 0, hostT = 0, hudT = 0, syncs = [], lastPhase = null, lock = null, lockUntil = 0, lockScore = 0, nadeSet = null, lastLockId = null, lockZone = 'body', lockSrc = '', unknownHintT = 0, fireT = 0, drawRaf = 0;
// players' looks from the lobby scan, kept outside the game state (bigger, rarely changes): id -> { look, enc, by }
const LOOKS = new Map(); let looksV = 0;
const lookList = () => ({ v: looksV, list: [...LOOKS].filter(([id]) => id !== S.me && P()[id]).map(([id, L]) => ({ id, look: L.look })) });
const ZM = { head: 2, body: 1, legs: .55 };
// own keys only: a message naming 'constructor' / '__proto__' must not reach Object.prototype (NaN health, ghost targets)
const has = (o, k) => typeof k === 'string' && Object.prototype.hasOwnProperty.call(o, k);
const HOLD = 30000;
// rate limit by token bucket (tolerates network jitter and 120 Hz frame timing; a strict minimum gap dropped real shots)
function allow(meta, key, gap, burst = 3) {
  const t = now(), b = meta.bk || (meta.bk = {}), x = b[key] || (b[key] = { tok: burst, t });
  x.tok = Math.min(burst, x.tok + (t - x.t) / gap); x.t = t;
  if (x.tok < 1) return false; x.tok -= 1; return true;
}
// state is batched (~16/s) during play; hit / kill events still go out at once, so feedback stays instant
let pushT = 0;
function pushSoon() { if (!pushT) pushT = setTimeout(() => { pushT = 0; if (S.st && S.isHost) pushState(); }, 60); }   // a player whose connection drops keeps their slot (and flash code) this long to come back
const P = () => S.st ? S.st.players : {};
const me = () => P()[S.me];
cam.setClock(gnow);
if (location.search.includes('debug')) window.__tt = { track, S, P: () => S.st && S.st.players };

/* ---------- host (referee) ---------- */
function sendAll(m) { for (const c of S.conns.values()) if (c.open) try { c.send(m); } catch (e) { } }
function pushState() { clearTimeout(pushT); pushT = 0; sendAll({ type: 'state', st: S.st }); onState(S.st); }
function sendEv(ev) { sendAll({ type: 'ev', ev }); onEv(ev); }
function freeSlot() { const u = Object.values(P()).map(p => p.slot); for (let i = 0; i < MAXP; i++) if (!u.includes(i)) return i; return -1; }
function teamCount(t) { return Object.values(P()).filter(p => p.team === t).length; }
function addPlayer(id, name) {
  const slot = freeSlot(), team = teamCount(0) <= teamCount(1) ? 0 : 1;
  S.st.players[id] = { id, name: String(name || 'Player').slice(0, 12), slot, team, hp: 100, lives: 0, alive: true, out: false, k: 0, d: 0, dmg: 0, respawnAt: 0, shieldUntil: 0, ready: false, torch: false, nades: 2, meds: 1 };
  S.meta[id] = { last: {} };
}
function balance() { Object.values(P()).sort((a, b) => a.slot - b.slot).forEach((p, i) => p.team = i % 2); }
function hostMsg(id, m, c) {
  const st = S.st; if (!st || !m || typeof m !== 'object') return;
  if (m.type === 'ping') return c.send({ type: 'pong', t0: m.t0, th: now() });
  if (m.type === 'hello') {
    if (has(st.players, id)) { const q = st.players[id]; if (q.disc) { q.disc = 0; toast('↻ ' + q.name + ' is back'); } }
    else {
      const why = st.phase === 'play' ? 'Match running · join after it ends.' : freeSlot() < 0 ? 'Room full (8/8).' : '';
      if (why) { c.send({ type: 'reject', why }); if (S.conns.get(id) === c) S.conns.delete(id); setTimeout(() => { try { c.close(); } catch (e) { } }, 400); return; }
      addPlayer(id, typeof m.name === 'string' ? m.name : 'Player');
    }
    c.send({ type: 'welcome', id }); pushState();
    for (const [lid, L] of LOOKS) c.send({ type: 'look', id: lid, enc: L.enc, by: L.by });   // looks scanned before they joined
    return;
  }
  const p = has(st.players, id) ? st.players[id] : null; if (!p) return;
  if (m.type === 'ready') { p.ready = true; p.torch = !!m.torch; pushState(); return; }
  if (m.type === 'team' && st.phase === 'lobby') { const t = 1 - p.team; if (teamCount(t) < 4) { p.team = t; pushState(); } return; }
  if (m.type === 'shot') return hostShot(id, m.to, m.w, m.z);
  if (m.type === 'fire') return hostFire(id, m);
  if (m.type === 'look') return hostLook(id, m);
  if (m.type === 'unlook') { if (LOOKS.delete(id)) { looksV++; sendAll({ type: 'unlook', id }); } return; }
  if (m.type === 'learn') return hostLearn(id, m);
  if (m.type === 'scan' && st.phase === 'lobby' && has(st.players, m.id) && ['find', 'front', 'turn', 'back', 'ok', 'end'].includes(m.step)) { const x = { type: 'scan', by: id, id: m.id, step: m.step }; sendAll(x); clientMsg(x); return; }
  if (m.type === 'nade') return hostNade(id, m.to);
  if (m.type === 'med') { if (st.phase === 'play' && p.alive && p.meds > 0 && p.hp < 100) { p.meds--; p.hp = Math.min(100, p.hp + 50); sendEv({ k: 'heal', to: id }); pushState(); } }
}
// a scanned look for player m.id (from that player or a buddy): checked, stored, sent to everyone
function hostLook(from, m) {
  const st = S.st; if (!st || st.phase !== 'lobby' || !has(st.players, m.id)) return;
  const look = decodeLook(m.enc); if (!look) return;
  const x = { type: 'look', id: m.id, enc: m.enc, by: from }; sendAll(x); clientMsg(x);
}
// a look seen in play (body named by its flash, standing clear): joins that player's look, at most every 4 s per sender
function hostLearn(from, m) {
  const st = S.st, meta = S.meta[from] || (S.meta[from] = { last: {} }), t = now();
  if (!st || st.phase !== 'play' || typeof m.id !== 'string' || m.id === from || !has(st.players, m.id) || t - (meta.last.learn || 0) < 4000) return;
  const one = decodeLook({ v: 1, s: 100, n: 0, p: [m.p] }); if (!one) return;
  meta.last.learn = t;
  const L = LOOKS.get(m.id), look = addLive(L ? L.look : null, one.p[0]), enc = encodeLook(look);
  const x = { type: 'look', id: m.id, enc, by: from }; sendAll(x); clientMsg(x);
}
// someone pulled the trigger: everyone hears it (who it was aimed at decides how loud)
function hostFire(from, m) {
  const st = S.st, a = st && st.players[from], meta = S.meta[from] || (S.meta[from] = { last: {} }), t = now();
  if (!a || !a.alive || st.phase !== 'play' || !has(W, m.w) || !allow(meta, 'fire', 85)) return;
  sendEv({ k: 'fire', from, w: m.w, to: has(st.players, m.to) ? m.to : null });
}
function canHit(a, b, t) {
  const st = S.st;
  return st.phase === 'play' && t >= st.startAt && t <= st.endAt && a && b && a.id !== b.id && a.alive && b.alive && !(st.mode === 'team' && a.team === b.team);
}
function damage(a, b, dmg, w, t, zone = 'body') {
  if (t < b.shieldUntil) { sendEv({ k: 'block', from: a.id, to: b.id }); return false; }
  const real = Math.min(b.hp, dmg); b.hp -= dmg; a.dmg += real;
  if (b.hp <= 0) {
    b.hp = 0; b.alive = false; b.d++; a.k++;
    if (S.st.lives > 0) { b.lives--; if (b.lives <= 0) { b.out = true; S.st.elim.push(b.id); } }
    b.respawnAt = t + RESPAWN;
    sendEv({ k: 'kill', from: a.id, to: b.id, w, out: b.out, z: zone });
  } else sendEv({ k: 'hit', from: a.id, to: b.id, w, d: Math.round(real), z: zone });
  return true;
}
function hostShot(from, to, w, z) {
  const st = S.st; if (!has(st.players, from) || !has(st.players, to) || !has(W, w)) return;
  const a = st.players[from], b = st.players[to], t = now(), Wp = W[w];
  const meta = S.meta[from] || (S.meta[from] = { last: {} });
  if (!allow(meta, 'w:' + w, Wp.rate * .85)) return;          // faster than the gun can fire: ignore
  if (!canHit(a, b, t)) return;
  const zone = has(ZM, z) ? z : 'body';
  damage(a, b, Math.round(Wp.mp * ZM[zone]), w, t, zone); checkWin(); if (st.phase === 'end') pushState(); else pushSoon();
}
function hostNade(from, ids) {
  const st = S.st, a = st.players[from], t = now();
  if (!a || !a.alive || a.nades <= 0 || st.phase !== 'play') return;
  a.nades--; let n = 0;
  for (const id of [...new Set(Array.isArray(ids) ? ids : [])].slice(0, 7)) { if (!has(st.players, id)) continue; const b = st.players[id]; if (canHit(a, b, t) && damage(a, b, NADE.mp, 'nade', t)) n++; }
  sendEv({ k: 'boom', from, n }); checkWin(); if (st.phase === 'end') pushState(); else pushSoon();
}
function checkWin() {
  const st = S.st; if (st.phase !== 'play') return;
  const ps = Object.values(st.players);
  // everyone else left (disconnected past the hold): the one still here wins
  if (ps.length < 2) return end(ps[0] ? (st.mode === 'team' ? { team: ps[0].team } : { id: ps[0].id }) : null, 'Everyone else left');
  if (st.mode === 'team' && [0, 1].some(t => !ps.some(p => p.team === t))) return end({ team: ps[0].team }, 'The other team left');
  if (st.lives > 0) {
    if (st.mode === 'royale') { const left = ps.filter(p => !p.out); if (left.length <= 1) return end(left[0] ? { id: left[0].id } : null, 'Last one standing'); }
    else { const tl = [0, 1].filter(t => ps.some(p => p.team === t && !p.out)); if (tl.length <= 1) return end(tl.length ? { team: tl[0] } : null, 'Team wiped out'); }
  }
}
function end(winner, reason) { const st = S.st; st.phase = 'end'; st.winner = winner; st.reason = reason; }
function hostTick() {
  const st = S.st; if (!st) return; const t = now(); let ch = false;
  for (const id in st.players) { const p = st.players[id]; if (p.disc && t - p.disc > HOLD) removePlayer(id); }   // gone for good
  if (st.phase !== 'play') return;
  for (const p of Object.values(st.players)) if (!p.alive && !p.out && t >= p.respawnAt) { p.alive = true; p.hp = 100; p.nades = 2; p.meds = 1; p.shieldUntil = t + SHIELD; ch = true; sendEv({ k: 'spawn', to: p.id }); }
  if (t >= st.endAt) { const r = ranking(st); end(st.mode === 'team' ? teamWinner(st) : (r[0] ? { id: r[0].id } : null), 'Time up'); ch = true; }
  if (ch) pushState();
}
function score(p, st) { return st.lives > 0 ? (p.out ? -1 : p.lives * 100 + p.hp) : 0; }
export function ranking(st) {
  const ps = Object.values(st.players);
  const alive = ps.filter(p => !p.out).sort((a, b) => score(b, st) - score(a, st) || b.k - a.k || a.d - b.d || b.dmg - a.dmg);
  const out = st.elim.slice().reverse().map(id => st.players[id]).filter(Boolean);
  let r = st.lives > 0 ? [...alive, ...out] : ps.sort((a, b) => b.k - a.k || a.d - b.d || b.dmg - a.dmg);
  if (st.winner && st.winner.id) r = [st.players[st.winner.id], ...r.filter(p => p.id !== st.winner.id)].filter(Boolean);
  return r;
}
function teamWinner(st) {
  const ps = Object.values(st.players), v = [0, 1].map(t => ps.filter(p => p.team === t));
  const sc = v.map(a => st.lives > 0 ? a.reduce((s, p) => s + (p.out ? 0 : p.lives * 100 + p.hp), 0) : a.reduce((s, p) => s + p.k, 0));
  if (sc[0] === sc[1]) { const k = v.map(a => a.reduce((s, p) => s + p.k, 0)); if (k[0] === k[1]) return null; return { team: k[0] > k[1] ? 0 : 1 }; }
  return { team: sc[0] > sc[1] ? 0 : 1 };
}
// connection lost: keep the slot for HOLD ms so a Wi-Fi blip doesn't throw them out of the match
function dropPlayer(id) {
  S.conns.delete(id); const st = S.st; if (!st || !has(st.players, id)) return;
  const p = st.players[id]; if (p.disc) return;
  p.disc = now(); toast('⚠ ' + p.name + ' reconnecting…'); pushState();
}
function removePlayer(id) {
  S.conns.delete(id); const st = S.st; if (!st || !has(st.players, id)) return;
  const n = st.players[id].name; delete st.players[id]; toast('👋 ' + n);
  if (LOOKS.delete(id)) { looksV++; sendAll({ type: 'unlook', id }); }
  if (st.phase === 'play') checkWin(); pushState();
}
const randCode = () => { const A = 'ABCDEFGHJKLMNPQRSTUVWXYZ'; let s = ''; for (let i = 0; i < 4; i++) s += A[Math.floor(Math.random() * A.length)]; return s; };

export function createRoom(mode, tries = 0) {
  if (typeof Peer === 'undefined') return toast('⚠ Network library missing · check internet');
  S.isHost = true; S.code = randCode(); offset = 0;
  const peer = new Peer(PREFIX + S.code, { debug: 0 }); S.peer = peer;
  peer.on('open', id => {
    S.me = id; S.meta = {};
    S.st = { phase: 'lobby', mode, lives: 3, dur: 300, chip: settings.chip || 150, startAt: 0, endAt: 0, players: {}, elim: [], winner: null, reason: '' };
    addPlayer(id, settings.name); lastPhase = null; pushState();
    clearInterval(hostT); hostT = setInterval(hostTick, 200);
  });
  peer.on('connection', c => {
    c.on('open', () => S.conns.set(c.peer, c));
    c.on('data', m => { try { hostMsg(c.peer, m, c); } catch (e) { console.error(e); } });
    c.on('close', () => { if (S.conns.get(c.peer) === c || !S.conns.has(c.peer)) dropPlayer(c.peer); });
  });
  peer.on('disconnected', () => { try { peer.reconnect(); } catch (e) { } });
  peer.on('error', e => {
    if (e.type === 'unavailable-id' && tries < 4) { peer.destroy(); createRoom(mode, tries + 1); return; }
    if (!S.st) { netError(e.type); leave(); }
    else if (!['network', 'socket-error', 'socket-closed', 'disconnected', 'server-error'].includes(e.type)) netError(e.type);   // signalling blips: the match keeps running over the direct links
  });
  toast('Creating room…');
}
export function joinRoom(code) {
  if (typeof Peer === 'undefined') return toast('⚠ Network library missing · check internet');
  S.isHost = false; S.code = code; syncs = []; S.retry = 0; S.retryT0 = 0; clearTimeout(S.retryT); S.retryT = 0;
  const peer = new Peer({ debug: 0 }); S.peer = peer;
  clearTimeout(S.joinTo); S.joinTo = setTimeout(() => { if (!S.st && S.peer === peer) { notice('No answer from ' + code, 'Check the code, or use the same Wi-Fi / hotspot.', { kind: 'err' }); leave(); } }, 15000);
  peer.on('open', () => { if (!S.host) connectHost(code, peer); });
  peer.on('disconnected', () => { try { if (!peer.destroyed) peer.reconnect(); } catch (e) { } });
  peer.on('error', e => {
    if (S.peer !== peer) return;
    if (S.st && e.type !== 'browser-incompatible') { if (!(S.host && S.host.open)) retryHost(code); return; }   // signalling server blip with a live host link: nothing to do          // in a room already: keep trying to get back
    clearTimeout(S.joinTo);
    if (e.type === 'peer-unavailable') notice('Room ' + code + ' not found', 'Check the 4 letters. The host must keep the lobby open.', { kind: 'err' }); else netError(e.type);
    leave();
  });
  toast('Joining ' + code + '…');
}
// one data connection to the host; the same peer id is reused on reconnect, so the host gives back the same slot
function connectHost(code, peer) {
  if (S.peer !== peer || peer.destroyed) return;
  const c = peer.connect(PREFIX + code, { reliable: true, serialization: 'json' }); S.host = c;
  const back = S.retry > 0, guard = setTimeout(() => { if (S.host === c && !c.open) retryHost(code); }, 7000);
  c.on('open', () => {
    clearTimeout(guard); if (S.host !== c) return;
    S.retry = 0; S.retryT0 = 0; c.send({ type: 'hello', name: settings.name }); clearInterval(pingT); pingT = setInterval(ping, 700); ping();
    if (back) hud.notify('RECONNECTED', 'ok', 2000);
  });
  c.on('data', m => { if (S.host !== c) return; if (m.type === 'state') clearTimeout(S.joinTo); try { clientMsg(m); } catch (e) { console.error(e); } });
  c.on('close', () => { clearTimeout(guard); if (S.host !== c || !S.peer) return; clearInterval(pingT); if (S.st) retryHost(code); else { notice('Disconnected', 'Lost the host (left, or internet dropped).', { kind: 'err' }); leave(); } });
  c.on('error', () => { });
}
function retryHost(code) {
  if (!S.peer || S.retryT) return;
  S.retry = (S.retry || 0) + 1;
  if (!S.retryT0) S.retryT0 = performance.now();
  if (S.retry > 12 || performance.now() - S.retryT0 > 32000) { notice('Disconnected', 'Could not reach the host for 30 s (host left, or internet dropped).', { kind: 'err' }); leave(); return; }
  if (S.retry === 1 && S.st) hud.notify('CONNECTION LOST · RECONNECTING…', 'warn', 4000);
  const peer = S.peer;
  S.retryT = setTimeout(() => {
    S.retryT = 0; if (S.peer !== peer || peer.destroyed) return;
    if (S.host) { const h = S.host; S.host = null; try { h.close(); } catch (e) { } }
    if (peer.disconnected) { try { peer.reconnect(); } catch (e) { } }
    connectHost(code, peer);
  }, Math.min(2500, 800 + S.retry * 250));
}
function netError(type) {
  const msg = { network: 'No internet / server unreachable.', 'server-error': 'Server busy. Try again in a minute.', 'socket-error': 'Connection dropped. Check internet.', 'socket-closed': 'Connection dropped. Check internet.', 'browser-incompatible': 'Use Chrome on Android.', 'ssl-unavailable': 'Open the game over https.' }[type];
  notice('Connection problem', msg || 'Network error (' + type + '). Try the same Wi-Fi / hotspot.', { kind: 'err' });
}
function ping() { if (S.host && S.host.open) S.host.send({ type: 'ping', t0: now() }); }
function clientMsg(m) {
  if (!m || typeof m !== 'object') return;
  if (m.type === 'welcome') S.me = m.id;
  else if (m.type === 'state') onState(m.st);
  else if (m.type === 'ev') onEv(m.ev);
  else if (m.type === 'pong') { const t1 = now(), rtt = t1 - m.t0; syncs.push({ rtt, off: m.th - (m.t0 + t1) / 2 }); if (syncs.length > 20) syncs.shift(); const b = syncs.reduce((a, c) => c.rtt < a.rtt ? c : a); offset = b.off; S.rtt = b.rtt; }
  else if (m.type === 'reject') { notice('Can\'t join', m.why, { kind: 'err' }); leave(); }
  else if (m.type === 'look') { const look = decodeLook(m.enc); if (look && typeof m.id === 'string') { LOOKS.set(m.id, { look, enc: m.enc, by: m.by }); looksV++; if (S.st && S.st.phase === 'lobby') renderLobby(); } }
  else if (m.type === 'unlook') { if (LOOKS.delete(m.id)) { looksV++; if (S.st && S.st.phase === 'lobby') renderLobby(); } }
  else if (m.type === 'scan') onScanMsg(m);
}
function send(m) { if (S.isHost) hostMsg(S.me, m, { send: x => clientMsg(x) }); else if (S.host && S.host.open) S.host.send(m); }
export function leave() {
  const p = S.peer; S.peer = null; clearInterval(pingT); clearTimeout(S.retryT); S.retryT = 0; S.retry = 0; S.retryT0 = 0; clearTimeout(S.joinTo); clearTimeout(pushT); pushT = 0; clearInterval(hostT); clearInterval(hudT);
  try { p && p.destroy(); } catch (e) { }
  S.conns.clear(); S.host = null; S.st = null; S.me = null; S.isHost = false; lastPhase = null; offset = 0;
  enrol.cancel(); scanUi(null); LOOKS.clear(); looksV++; cancelAnimationFrame(drawRaf);
  track.stop(); cam.setSampling(false); cam.stop(); hud.cancelActions(); hud.stopGun(); show('home'); history.replaceState(null, '', location.pathname);
}
export const inRoom = () => !!S.peer;

/* ---------- lobby ---------- */
export const colorOf = p => S.st && S.st.mode === 'team' ? TEAMC[p.team] : COLORS[p.slot];
function onState(st) {
  S.st = st; const ph = st.phase;
  if (ph !== lastPhase) { if (ph === 'lobby') { show('lobby'); cam.setBeacon(lobbyBeacon); cam.setSampling(false); } if (ph !== 'lobby') { enrol.cancel(); scanUi(null); } if (ph === 'play') startPlay(); if (ph === 'end') endPlay(); lastPhase = ph; }
  if (ph === 'lobby') renderLobby(); if (ph === 'play') renderHud(); if (ph === 'end') renderEnd();
}
// short tags, icons first: ✓ armed, ⚠ no flash, … not armed; 👤 = look scanned
function pcard(p, st) {
  const c = colorOf(p), mine = p.id === S.me, tag = p.ready ? (p.torch ? '<em class="ok">ARMED</em>' : '<em class="warn">NO FLASH</em>') : '<em>…</em>';
  const look = LOOKS.has(p.id) ? '<s class="lk ok" title="scanned">👤✓</s>' : '<s class="lk">👤</s>';
  const btn = me() && me().ready && cam.live() && (mine || (p.ready && p.torch)) ? `<button class="scanb" data-scan="${esc(mine ? '' : p.id)}" aria-label="Scan ${esc(p.name)}">📷${mine ? ' ME' : ''}</button>` : '';
  return `<div class="pc${mine ? ' me' : ''}" data-id="${esc(p.id)}" style="--c:${c}"><i>${esc(p.name.slice(0, 1).toUpperCase())}</i><b>${esc(p.name)}${mine ? ' <small>YOU</small>' : ''}${p.id === PREFIX + S.code ? ' <small>HOST</small>' : ''}</b>${tag}${look}${btn}</div>`;
}
function renderLobby() {
  const st = S.st, ps = Object.values(st.players).sort((a, b) => a.slot - b.slot), m = me();
  $('#lCode').textContent = S.code; $('#lMode').textContent = st.mode === 'team' ? 'TEAMS' : 'ROYALE';
  $('#lCount').textContent = ps.length + ' / 8';
  const empty = n => Array.from({ length: Math.max(0, n) }, () => '<div class="pc empty"><i></i><b>+</b></div>').join('');
  if (st.mode === 'team') {
    $('#lPlayers').innerHTML = [0, 1].map(t => { const tp = ps.filter(p => p.team === t); return `<div class="tcol" style="--c:${TEAMC[t]}"><h3>${TEAMN[t]} <span>${tp.length}/4</span></h3>${tp.map(p => pcard(p, st)).join('')}${empty(4 - tp.length)}</div>`; }).join('');
    $('#lPlayers').className = 'teams';
  } else { $('#lPlayers').innerHTML = ps.map(p => pcard(p, st)).join('') + empty(Math.min(2, 8 - ps.length)); $('#lPlayers').className = 'ffa'; }
  for (const g of document.querySelectorAll('#lSet .seg')) for (const b of g.querySelectorAll('button')) { b.classList.toggle('sel', String(st[g.dataset.k]) === b.dataset.v); b.disabled = !S.isHost; }
  $('#lSetNote').textContent = S.isHost ? 'HOST' : '🔒 HOST';
  $('#bSwitch').style.display = st.mode === 'team' ? '' : 'none';
  const teamsOk = st.mode !== 'team' || [0, 1].every(t => ps.some(p => p.team === t));
  $('#bStart').style.display = S.isHost ? '' : 'none'; $('#lWait').style.display = S.isHost ? 'none' : '';
  $('#bStart').disabled = ps.length < 2 || !teamsOk;
  $('#bStart').textContent = ps.length < 2 ? '2+ PLAYERS' : !teamsOk ? '1+ PER TEAM' : '▶ START';
  $('#bReady').classList.toggle('done', !!(m && m.ready));
  $('#bReady').innerHTML = m && m.ready ? (m.torch ? '✓ ARMED' : '✓ CAMERA · ⚠ NO FLASH') : '📷 ARM';
  $('#lSync').textContent = S.isHost ? '' : (S.rtt ? Math.round(S.rtt) + ' MS' : 'SYNC…');
  const nReady = ps.filter(p => p.ready).length, nLook = ps.filter(p => LOOKS.has(p.id)).length, allReady = ps.length > 1 && nReady === ps.length, rn = $('#lReadyN'), stp = $('#lSteps');
  if (rn) { rn.textContent = '✓ ' + nReady + '/' + ps.length + '  👤 ' + nLook + '/' + ps.length; rn.className = nReady === ps.length ? 'ok' : 'warn'; }
  if (stp) { const c = stp.children; c[0].className = ps.length > 1 ? 'ok' : 'on'; c[1].className = allReady ? 'ok' : ps.length > 1 ? 'on' : ''; c[2].className = allReady ? 'on' : ''; }
  const sh = $('#lScanHint'); if (sh) sh.style.display = m && m.ready && nLook < ps.length ? '' : 'none';
}
export function lobbySet(k, v) {
  if (!S.isHost || !S.st || S.st.phase !== 'lobby') return;
  S.st[k] = k === 'mode' ? v : Number(v); if (k === 'mode' && v === 'team') balance(); pushState();
}
export function switchTeam() { send({ type: 'team' }); }
export async function arm() {
  ac(); try { if (!document.fullscreenElement) await document.documentElement.requestFullscreen({ navigationUI: 'hide' }); await screen.orientation.lock('landscape'); } catch (e) { }
  const ok = await cam.start(true); if (!ok) return;
  if (!cam.S.torchOK) toast('⚠ No flash · use Chrome on Android', 4000);
  cam.setBeacon(lobbyBeacon);
  send({ type: 'ready', torch: cam.S.torchOK });
}
export function startMatch() {
  const st = S.st, ps = Object.values(st.players), nr = ps.filter(p => !p.ready).map(p => p.name);
  if (nr.length) return toast('Not armed: ' + nr.join(', '), 3500);
  ps.forEach(p => Object.assign(p, { hp: 100, alive: true, out: false, lives: st.lives, k: 0, d: 0, dmg: 0, respawnAt: 0, shieldUntil: 0, nades: 2, meds: 1 }));
  st.elim = []; st.winner = null; st.reason = '';
  st.startAt = now() + 6000; st.endAt = st.startAt + st.dur * 1000; st.phase = 'play'; pushState();
}
export function backToLobby() { if (S.isHost && S.st) { S.st.phase = 'lobby'; pushState(); } }
export const share = async () => {
  const url = location.origin + location.pathname + '?room=' + S.code;
  try { if (navigator.share) await navigator.share({ title: 'Torch Tag', text: 'Torch Tag room ' + S.code, url }); else { await navigator.clipboard.writeText(url); toast('🔗 Copied'); } } catch (e) { }
};

/* ---------- lobby scan (who looks like what): js/enrol.js ---------- */
// Buddy: tap 📷 on a friend's card, point the camera at them; their phone blinks its code so the camera knows
// it is them, they hold still (FRONT), turn round (↻), hold still (BACK). Self: tap 📷 ME, prop the phone up,
// step back 2-3 m alone in view; beeps say when to turn. The look goes to every phone in the room.
let scanBy = null, scanMe = 0;          // scanBy: who is scanning me (their id); scanMe: until when my flash blinks for it
const SCAN_TXT = { wait: n => '⏱ ' + n, find: () => '🔍', up: () => '🔦 PHONE UP', light: () => '💡 MORE LIGHT', front: () => '🧍 FRONT', turn: () => '↻ TURN', back: () => '🧍 BACK' };
function lobbyBeacon() { const st = S.st, m = me(); if (!st || st.phase !== 'lobby' || !m || Date.now() > scanMe) return null; return { chip: st.chip, shift: SHIFT[m.slot], clock: gnow }; }
document.addEventListener('click', e => {
  const b = e.target.closest && e.target.closest('[data-scan]'); if (b && S.st && S.st.phase === 'lobby') return startScan(b.dataset.scan || null);
  if (e.target.closest && e.target.closest('#bScanX')) { enrol.cancel(); return; }
  if (e.target.closest && e.target.closest('#bNotMe')) { send({ type: 'unlook' }); scanUi(null); toast('✗ removed'); }
});
function startScan(id) {
  if (enrol.busy() || !cam.live()) return;
  const self = !id, who = id ? P()[id] : me(); if (!who) return;
  cam.setSampling(true); document.body.classList.add('scanning');
  track.start({ now: gnow, chip: S.st.chip, gfx: settings.gfx, scan: self, others: () => Object.values(P()).filter(p => p.id !== S.me).map(p => ({ id: p.id, slot: p.slot })) });
  scanUi({ name: who.name, col: colorOf(who), step: self ? 'wait' : 'find', pct: 0, n: 5 });
  if (id) send({ type: 'scan', id, step: 'find' });          // their flash starts blinking so this camera can tell it is them
  let last = '';
  enrol.scan(id, (step, pct) => {
    scanUi({ name: who.name, col: colorOf(who), step, pct, n: pct });
    if (step !== last) { if (['front', 'turn', 'back'].includes(step)) { sfx.beep(step === 'turn'); vib(40); if (id) send({ type: 'scan', id, step }); } else if (step === 'wait') sfx.beep(false); last = step; }
  }, (enc, why) => {
    track.stop(); cam.setSampling(false); document.body.classList.remove('scanning');
    if (id) send({ type: 'scan', id, step: enc ? 'ok' : 'end' });
    if (enc) { send({ type: 'look', id: id || S.me, enc }); sfx.beep(true); scanUi({ name: who.name, col: colorOf(who), step: 'ok', pct: 1 }); setTimeout(() => scanUi(null), 1200); }
    else { scanUi(null); if (why !== 'cancel') toast(why === 'nobody' ? (id ? '🔍 No flash seen · hold phone up, flash out' : '🔍 Nobody in view') : '⚠ Scan failed · try again', 3000); }
  }, self ? 5000 : 0);
}
// a buddy scans me: blink my flash, show the steps on my phone too (I can't see theirs), and let me say "not me"
function onScanMsg(m) {
  if (m.id !== S.me || m.by === S.me) return;
  const by = P()[m.by], nm = by ? by.name : '?';
  if (m.step === 'end') { scanMe = 0; scanBy = null; scanUi(null); return; }
  if (m.step === 'ok') { scanMe = 0; scanBy = null; scanUi({ name: '📷 ' + nm, col: by ? colorOf(by) : '#fff', step: 'ok', pct: 1, mine: true }); setTimeout(() => scanUi(null), 2500); sfx.beep(true); return; }
  scanBy = m.by; scanMe = Date.now() + 20000; cam.setBeacon(lobbyBeacon);
  scanUi({ name: '📷 ' + nm, col: by ? colorOf(by) : '#fff', step: m.step === 'find' ? 'up' : m.step, pct: m.step === 'back' ? .75 : m.step === 'turn' ? .5 : .2, mine: true });
  if (m.step === 'turn') { sfx.beep(true); vib([60, 60, 60]); }
}
// scan overlay: who, one big step word, progress; null hides it
function scanUi(o) {
  const ov = $('#scanOv'); if (!ov) return;
  if (!o) { ov.classList.remove('on'); return; }
  ov.classList.add('on'); ov.classList.toggle('mine', !!o.mine); ov.style.setProperty('--c', o.col || '#fff');
  $('#scanWho').textContent = o.name;
  $('#scanStep').textContent = o.step === 'ok' ? '✓' : (SCAN_TXT[o.step] || (() => ''))(o.n);
  $('#scanBar').style.width = Math.round((o.pct > 1 ? 0 : o.pct) * 100) + '%';
  $('#bNotMe').style.display = o.mine && o.step === 'ok' ? '' : 'none';
  $('#bScanX').style.display = o.mine ? 'none' : '';
}

/* ---------- match ---------- */
let lastBeep = -1, wasAlive = true, unknownTarget = false;
async function startPlay() {
  document.body.dataset.mode = 'mp'; show('play'); $('#feed').innerHTML = ''; $('#cam').style.transform = ''; music.play('calm'); lockHtml = null; ovHtml = null; ovCls = null;
  if (!cam.live()) { const ok = await cam.start(true); if (!ok) toast('⚠ Camera off · leave and rejoin'); }
  cam.sizeAim(); cam.setSampling(true);
  cam.setBeacon(() => { const st = S.st, m = me(); if (!st || st.phase !== 'play' || !m || !m.alive) return null; return { chip: st.chip, shift: SHIFT[m.slot], clock: gnow }; });
  hud.initHud({
    nades: 2, meds: 1,
    canAct: () => { const st = S.st, m = me(); return !!(st && m && m.alive && st.phase === 'play' && gnow() >= st.startAt); },
    canHeal: () => (me()?.hp ?? 100) < 100,
    onFire: w => {
      fireCheck();
      const lp = lock && P()[lock], hit = lp && !friendly(lp) && (lockSrc === 'body' || w !== 'sniper' || lockScore >= .7);
      if (hit) { send({ type: 'shot', to: lock, w, z: lockZone }); const u = track.under(innerWidth / 2, innerHeight / 2); if (u && u.t.pid === lock) mpMarks.add(u.t, innerWidth / 2, innerHeight / 2, w, u.zone); }
      else if (!lp && unknownTarget && Date.now() - unknownHintT > 3000) { unknownHintT = Date.now(); hud.feed('? · 🔦'); }
      // let the others hear it (the one aimed at hears it loud); at most ~9 a second
      const t = performance.now(); if (t - fireT > 88) { fireT = t; send({ type: 'fire', w, to: lp ? lock : null }); }
    },
    onCook: () => { nadeSet = new Set(); $('#play').classList.add('nadegrid'); },
    onNade: () => { $('#play').classList.remove('nadegrid'); scanNade(); send({ type: 'nade', to: [...nadeSet] }); sfx.boom(); vib(HAPTIC.nade); nadeSet = null; },
    onMed: () => send({ type: 'med' }),
    onScope: on => { cam.setZoom(on ? (arsenal.cur === 'sniper' ? 3 : 1.6) : 1); }
  });
  lastBeep = -1; wasAlive = true; lock = null; lastLockId = null; hud.zoneHint();
  track.start({ now: gnow, chip: S.st.chip, gfx: settings.gfx,
    others: () => Object.values(P()).filter(p => p.id !== S.me && p.alive).map(p => ({ id: p.id, slot: p.slot })),
    looks: lookList,
    onLearn: (id, F) => { const e = encodeLook({ p: [F], s: 1 }); if (e) send({ type: 'learn', id, p: e.p[0] }); } });
  mpMarks.use(track, settings.gfx);
  clearInterval(hudT); hudT = setInterval(hudLoop, 90);
  cancelAnimationFrame(drawRaf); let fr = 0;
  const draw = () => { drawRaf = requestAnimationFrame(draw); if (settings.gfx === 'saver' && (fr++ & 1)) return; drawTracks(lastU); };
  drawRaf = requestAnimationFrame(draw);
}
let lastU = null;
function endPlay() {
  mpMarks.clear();
  const st = S.st, w = st && st.winner, m = me();
  const won = !!(w && m && (w.team != null ? m.team === w.team : w.id === S.me));
  if (w) (won ? sfx.victory : sfx.defeat)(); else { music.stop(1); sfx.heartbeat(false); }   // draw: no stinger
  track.stop(); hud.stopGun(); clearInterval(hudT); cancelAnimationFrame(drawRaf); cam.setBeacon(() => null); cam.setSampling(false); hud.cancelActions(); cam.setZoom(1); setTimeout(() => show('end'), 1200); }
const friendly = p => S.st.mode === 'team' && me() && p.team === me().team;
function others() { const m = me(); return Object.values(P()).filter(p => p.id !== S.me && p.alive); }
function scanNade() {
  if (!nadeSet) return; const st = S.st, c = others().filter(p => !friendly(p)), t = gnow();
  for (let i = 0; i < 9; i++) { const r = detect(cam.H.t, cam.H.v[i], t, st.chip, others()); if (r.id && c.some(p => p.id === r.id)) nadeSet.add(r.id); }
}
// tracking: re-check the target at the moment of firing (bodies move between HUD updates; a stale lock must not hit)
function fireCheck() {
  track.poke();
  const u = track.under(innerWidth / 2, innerHeight / 2), p = u && u.t.pid && P()[u.t.pid];
  if (p && p.alive) { lock = u.t.pid; lockZone = u.zone; lockSrc = 'body'; lockScore = u.t.score; lockUntil = gnow() + 200; }
  else if (u || track.status.amb || lockSrc === 'body') { if (!(u && !u.t.pid && lockSrc === 'flash' && lock && track.flashOK(lock))) lock = null; }
}
function hudLoop() {
  const st = S.st, m = me(); if (!st || st.phase !== 'play' || !m) return; const t = gnow();
  // lock-on: check every other player (team-mates too, so their light is never mistaken for an enemy)
  const r = detect(cam.H.t, cam.H.v[4], t, st.chip, others(), { memo: track.lagMemo });
  const u = track.under(innerWidth / 2, innerHeight / 2);
  unknownTarget = !!(u && !u.t.pid);
  if (u && u.t.pid && P()[u.t.pid]?.alive) { lock = u.t.pid; lockZone = u.zone; lockSrc = 'body'; lockUntil = t + 200; lockScore = u.t.score; }
  else if (r.id && track.flashOK(r.id)) { lock = r.id; lockZone = 'body'; lockSrc = 'flash'; lockUntil = t + 300; lockScore = r.score; }
  else if (t > lockUntil) lock = null;
  lastU = u;
  if (nadeSet) scanNade();
  const lp = lock && P()[lock], fr = lp && friendly(lp);
  if (lp && lock !== lastLockId && !fr) sfx.lock(); lastLockId = lock;
  const box = $('#aimbox'); box.classList.toggle('lock', !!lp && !fr); box.classList.toggle('friend', !!fr);
  const lc = lp ? colorOf(lp) : '#fff';
  const lh = lp ? (fr ? '🤝 ' : '') + esc(lp.name) + (fr ? '' : `<span class="z ${lockZone}">${lockZone.toUpperCase()}</span><span>${Math.max(0, Math.ceil(lp.hp))} HP</span>`) : unknownTarget ? '?' : (r.sd >= 5 ? '···' : '');
  if (lh !== lockHtml || lc !== lockCol) { lockHtml = lh; lockCol = lc; const ln = $('#lockN'); ln.style.color = lc; ln.innerHTML = lh; box.style.setProperty('--c', lp ? lc : '#ffffff'); }
  $('#sigf').style.width = Math.min(100, Math.max(0, r.score) * 100) + '%';
  // timer + overlays
  $('#tTime').textContent = fmt(t < st.startAt ? st.endAt - st.startAt : st.endAt - t);
  if (t < st.startAt) { const n = Math.ceil((st.startAt - t) / 1000); if (n !== lastBeep) { lastBeep = n; sfx.tick(false); } setOv(`<div class="cd"><span>GET READY</span><b>${n}</b><small>↔ · 🔦</small></div>`, 'on'); }
  else if (m.out) { const place = ranking(st).findIndex(p => p.id === S.me) + 1; setOv(`<div class="cd dead"><span>OUT</span><b>#${place}</b><small>👁 ${aliveCount()}</small></div>`, 'on spec'); }
  else if (!m.alive) { setOv(`<div class="cd dead"><span>TAGGED</span><b>${Math.max(0, Math.ceil((m.respawnAt - now() + offset) / 1000))}</b><small>${st.lives > 0 ? '♥ ' + m.lives : '↻'}</small></div>`, 'on'); }
  else {
    if (lastBeep !== 0) { if (lastBeep > 0) { sfx.tick(true); hud.banner('FIGHT', '', 900); } lastBeep = 0; music.play('combat'); }   // also when joining mid-match
    setOv(null, '');
  }
  $('#shield').classList.toggle('on', m.alive && now() + offset < m.shieldUntil);
  $('#beac').textContent = !cam.S.torchOK ? '⚠ NO FLASH' : m.alive ? '● FLASH' : '○ FLASH';
  $('#beac').classList.toggle('bad', !cam.S.torchOK);
}
// #ov / #lockN are rewritten only when their content changes (hudLoop runs ~11 times a second)
let lockHtml = null, lockCol = null, ovHtml = null, ovCls = null;
function setOv(html, cls) {
  const ov = $('#ov');
  if (html != null && html !== ovHtml) { ovHtml = html; ov.innerHTML = html; }
  if (cls !== ovCls) { ovCls = cls; ov.className = cls; }
}
// boxes + name tags on every tracked person
let trkDrew = true;
function drawTracks(u) {
  const c = $('#trk'), dpr = Math.min(devicePixelRatio, 2); if (!c) return;
  if (c.width !== Math.round(innerWidth * dpr)) { c.width = Math.round(innerWidth * dpr); c.height = Math.round(innerHeight * dpr); }
  const now = performance.now();
  // nothing on screen now and nothing drawn last frame: leave the canvas alone (battery)
  let busy = mpMarks.count ? mpMarks.count() > 0 : true; if (!busy) for (const t of track.tracks) if (now - t.seen <= 300 && t.box) { busy = true; break; }
  if (!busy && !trkDrew) return; trkDrew = busy;
  const x = c.getContext('2d'); x.setTransform(dpr, 0, 0, dpr, 0, 0); x.clearRect(0, 0, innerWidth, innerHeight);
  for (const t of track.tracks) {
    if (now - t.seen > 300 || !t.box) continue;
    const p = t.pid && P()[t.pid], col = p ? (friendly(p) ? '#3aa0ff' : colorOf(p)) : 'rgba(255,255,255,.7)', b = track.drawBox(t, now);   // eased, display only
    const [x0, y0] = track.toScreen(b.x0, b.y0), [x1, y1] = track.toScreen(b.x1, b.y1), w = x1 - x0, h = y1 - y0, k = Math.min(w, h) * .18;
    const lw = u && u.t === t ? 3 : 2; x.beginPath();
    x.moveTo(x0, y0 + k); x.lineTo(x0, y0); x.lineTo(x0 + k, y0); x.moveTo(x1 - k, y0); x.lineTo(x1, y0); x.lineTo(x1, y0 + k);
    x.moveTo(x0, y1 - k); x.lineTo(x0, y1); x.lineTo(x0 + k, y1); x.moveTo(x1 - k, y1); x.lineTo(x1, y1); x.lineTo(x1, y1 - k);
    x.strokeStyle = 'rgba(0,0,0,.45)'; x.lineWidth = lw + 2; x.stroke();       // dark outline (cheaper than shadowBlur)
    x.strokeStyle = col; x.lineWidth = lw; x.stroke();
    if (u && u.t === t) {   // highlight the zone being aimed at
      const z = track.zones(t); x.fillStyle = u.zone === 'head' ? 'rgba(255,182,39,.28)' : u.zone === 'body' ? 'rgba(255,59,92,.18)' : 'rgba(200,210,230,.16)';
      if (u.zone === 'head') { const [hx, hy] = track.toScreen(z.head[0], z.head[1]), f = innerWidth / (video.videoWidth || 1280); x.beginPath(); x.arc(hx, hy, z.head[2] * Math.max(f, innerHeight / (video.videoHeight || 720)), 0, 7); x.fill(); }
      else { const poly = (u.zone === 'body' ? z.body : z.legs).map(([a, b]) => track.toScreen(a, b)); x.beginPath(); poly.forEach(([a, b], i) => i ? x.lineTo(a, b) : x.moveTo(a, b)); x.closePath(); x.fill(); }
    }
    x.font = '700 13px "Chakra Petch", sans-serif'; const label = p ? p.name : '?';
    const tw = x.measureText(label).width + 12; x.fillStyle = 'rgba(0,0,0,.6)'; x.fillRect(x0, y0 - 22, tw, 18); x.fillStyle = col; x.fillText(label, x0 + 6, y0 - 8);
  }
  mpMarks.draw(x, now);   // bullet burns on the people hit
}
const video = cam.video;
function aliveCount() { return Object.values(P()).filter(p => !p.out).length; }
function renderHud() {
  const st = S.st, m = me(); if (!m) return;
  document.documentElement.style.setProperty('--me', colorOf(m));
  hud.setHp(m.hp);
  $('#lives').innerHTML = st.lives > 0 ? Array.from({ length: st.lives }, (_, i) => `<i class="${i < m.lives ? '' : 'x'}"></i>`).join('') : '';
  $('#tKills').textContent = m.k;
  if (st.mode === 'team') {
    const a = [0, 1].map(t => Object.values(P()).filter(p => p.team === t && !p.out).length);
    hud.teamTag(a[0], a[1], TEAMC[0], TEAMC[1]);
  } else hud.aliveTag(aliveCount());
  if (!m.alive && wasAlive) { hud.cancelActions(); cam.setZoom(1); }
  wasAlive = m.alive;
}
const nm = id => { const p = P()[id]; return p ? `<b style="color:${colorOf(p)}">${esc(p.name)}</b>` : '?'; };
const wicon = w => w === 'nade' ? `<span class="fi">${ICON.nade}</span>` : `<span class="fi w">${ICON[w] || ''}</span>`;
// another player fired: hear it from where they stand on my screen (if I see them); aimed at me = loud + buzz
function remoteShot(ev) {
  const m = me(); if (!m || ev.from === S.me) return;
  let pan = 0, vol = ev.to === S.me ? 1 : .22;
  const t = track.tracks.find(x => x.pid === ev.from && performance.now() - x.tObs < 600);
  if (t && t.box) { const b = track.drawBox(t); pan = Math.max(-1, Math.min(1, (b.x0 + b.x1 - 1))); vol = Math.max(vol, .55); }
  sfx.remoteShot(ev.w, pan, vol);
  if (ev.to === S.me && m.alive) vib(12);
}
function onEv(ev) {
  if (!S.st) return;
  if (ev.k === 'fire') return remoteShot(ev);
  if (ev.k === 'kill') hud.feed(`${nm(ev.from)} ${wicon(ev.w)} ${nm(ev.to)}${ev.out ? ' <em>OUT</em>' : ''}`);
  if (ev.to === S.me) {
    if (ev.k === 'hit') { hud.hurt(ev.d > 30); hud.notify(P()[ev.from]?.name || '?', 'bad', 900, ev.z === 'head' ? 'head' : 'hit'); }
    if (ev.k === 'kill') { hud.hurt(true); sfx.die(); vib(500); hud.cancelActions(); }
    if (ev.k === 'spawn') { hud.refill(2, 1); sfx.reload(); hud.banner('BACK IN', '🛡 2.5s', 1200); }
    if (ev.k === 'heal') sfx.heal();
  }
  if (ev.from === S.me) {
    if (ev.k === 'hit') { hud.hitMarker(ev.z === 'head' ? 'head' : 'hit'); hud.floatText(innerWidth / 2 + 30, innerHeight / 2 - 30, ev.d, ev.z === 'head' ? 'crit' : ev.z === 'legs' ? 'low' : ''); }
    if (ev.k === 'kill') { hud.hitMarker('kill'); hud.kill(P()[ev.to]?.name || '', { head: ev.z === 'head' }); if (ev.out) hud.banner('ELIMINATED', esc(P()[ev.to]?.name || ''), 1300); }
    if (ev.k === 'block') { mpMarks.block(ev.to); sfx.block(); hud.hitMarker('shield'); hud.notify(`🛡 ${P()[ev.to]?.name || '?'}`, 'warn'); }
    if (ev.k === 'boom') hud.notify(ev.n ? `💥 ×${ev.n}` : '💥 ✗', ev.n ? 'ok' : '');
  }
}
function rows(st) {
  let h = '';
  if (st.mode === 'team') {
    const k = [0, 1].map(t => Object.values(st.players).filter(p => p.team === t).reduce((s, p) => s + p.k, 0));
    h += `<div class="tsum"><b style="color:${TEAMC[0]}">${TEAMN[0]} ${k[0]}</b><span>KILLS</span><b style="color:${TEAMC[1]}">${k[1]} ${TEAMN[1]}</b></div>`;
  }
  return h + ranking(st).map((p, i) => `<div class="rk${p.id === S.me ? ' me' : ''}${i === 0 ? ' top' : ''}" style="--c:${colorOf(p)}"><b class="n">#${i + 1}</b><i></i><span>${esc(p.name)}${p.id === S.me ? ' <small>YOU</small>' : ''}</span><em>${p.k}<small>K</small></em><em>${p.d}<small>D</small></em><em>${Math.round(p.dmg)}<small>DMG</small></em></div>`).join('');
}
export function renderBoard() { if (!S.st) return; $('#bList').innerHTML = rows(S.st); $('#pKind').textContent = S.st.mode === 'team' ? 'TEAM BATTLE' : 'BATTLE ROYALE'; $('#pTitle').textContent = 'SCOREBOARD'; $('#pSub').textContent = 'ROOM ' + S.code + ' · MATCH STILL RUNNING'; }
function renderEnd() {
  const st = S.st, w = st.winner, m = me(); let title = 'DRAW', sub = st.reason || '';
  if (w && w.team != null) { title = TEAMN[w.team] + ' TEAM WINS'; document.documentElement.style.setProperty('--win', TEAMC[w.team]); if (m && m.team === w.team) sub = 'VICTORY · ' + sub; else sub = 'DEFEAT · ' + sub; }
  else if (w && w.id) { const p = st.players[w.id]; title = w.id === S.me ? '#1 CHAMPION' : esc(p ? p.name : '?') + ' WINS'; document.documentElement.style.setProperty('--win', p ? colorOf(p) : '#ffb627'); }
  $('#eTitle').innerHTML = title; $('#eSub').textContent = sub; $('#eList').innerHTML = rows(st);
  $('#bAgain').style.display = S.isHost ? '' : 'none'; $('#eWait').style.display = S.isHost ? 'none' : '';
}
