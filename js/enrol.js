// Lobby scan: a player's look (js/appear.js) from a few seconds of camera, front then back.
// Buddy scan: a team-mate points their camera at the player, whose phone blinks its flash code, so the camera
// knows exactly which body is that player (no mix-ups) and keeps that name while they turn around.
// Self scan: the phone is propped up facing the player, who stands alone in view; beeps tell them when to turn.
import * as track from './track.js';
import { buildLook, encode } from './appear.js';

const FRONT_MS = 2200, BACK_MS = 2200, TURN_MS = 1500, FIND_MS = 15000, NEED = 8, MAXS = 28, STEP = 110;
let job = null;

// who: player id to scan by their flash (buddy), or null = the only body in view (self / propped)
// onStep(step, pct): step = 'wait' (countdown, pct = seconds left) | 'find' | 'front' | 'turn' | 'back' | 'light'
// done(enc | null, why): enc = encoded look for the room; why = 'nobody' | 'lost' | 'cancel' | 'few'
export function scan(who, onStep, done, delay = 0) {
  cancel();
  const j = job = { who, onStep, done, S: [], phase: delay ? 'wait' : 'find', t0: performance.now(), tp: performance.now(), seen: 0, timer: 0, front: 0, back: 0, last: '' };
  const step = (s, p) => { if (s + p !== j.last) { j.last = s + p; onStep(s, p); } };
  const end = why => {
    clearInterval(j.timer); if (job === j) job = null;
    const look = j.S.length >= 6 ? buildLook(j.S) : null;
    done(look ? encode(look) : null, look ? (why || '') : (why || 'few'));
  };
  j.timer = setInterval(() => {
    const now = performance.now(), dt = now - j.tp;
    if (j.phase === 'wait') { const left = Math.ceil((delay - dt) / 1000); if (left <= 0) { j.phase = 'find'; j.tp = now; } else step('wait', left); return; }
    let g = track.scanGrab(who);
    // turning round can make the pose model lose the body for a moment (and with it the flash name):
    // then take the only body in view, if it stands where the scanned one stood and is as big
    if (!g && who && j.phase === 'back' && j.lastG) { const o = track.scanGrab(null); if (o && Math.abs(o.cx - j.lastG.cx) < .12 && Math.abs(o.size / j.lastG.size - 1) < .2) g = o; }
    if (g) { j.seen = now; j.lastG = g; }
    if (j.phase === 'find') {
      if (g && g.trust < .5) { step('light', 0); return; }
      if (g) { j.phase = 'front'; j.tp = now; return; }
      if (dt > FIND_MS) return end('nobody');
      step('find', 0); return;
    }
    if (j.phase === 'front') {
      if (g && g.view >= 0 && j.S.length < MAXS) { j.S.push(g.F); j.front++; }
      step('front', Math.min(1, dt / FRONT_MS) * .5);
      if (dt >= FRONT_MS && j.front >= NEED) { j.phase = 'turn'; j.tp = now; }
      else if (now - j.seen > 4000) return end('lost');
      return;
    }
    if (j.phase === 'turn') { step('turn', .5); if (dt >= TURN_MS) { j.phase = 'back'; j.tp = now; } return; }
    if (j.phase === 'back') {
      // the name stays on the body while they turn (no flash needed); a body that faces front again is skipped
      if (g && g.view <= 0 && j.S.length < MAXS + 14) { j.S.push(g.F); j.back++; }
      step('back', .5 + Math.min(1, dt / BACK_MS) * .5);
      if ((dt >= BACK_MS && j.back >= NEED) || dt > BACK_MS * 3) return end('');
      if (now - j.seen > 2500) return end(j.back >= 3 ? '' : 'lost');     // front only is still a usable look
    }
  }, STEP);
}
export function cancel() { if (!job) return; const j = job; job = null; clearInterval(j.timer); j.done(null, 'cancel'); }
export const busy = () => !!job;
