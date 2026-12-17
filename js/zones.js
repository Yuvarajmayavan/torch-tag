// Half-screen touch controls: during play a touch anywhere on the FIRE half fires (hold = keep firing, drag = turn
// the view in solo), a tap anywhere on the AIM half toggles aim (drag there also turns the view). Left-handed play
// swaps the halves. Touches that start on a button or a panel (reload, weapon, grenade, medkit, pause, menus) are
// left to that button and never fire or aim. Each pointer is tracked on its own, so both thumbs work together.
// Pure logic (no DOM): tested in node by tests/zones.mjs; hud.js feeds it pointer events.

// anything matching this (or inside it) is a control of its own, not part of a zone
export const UI_SEL = 'button,input,select,label,a,textarea,.hud-btn,.ctl,[data-nozone],#pause,#layEd,#dlg,#sheet';
export const TAP_MS = 300, TAP_PX = 14;

// which half a screen x falls in: 'fire' or 'aim' (right half fires for right-handed players)
export function zoneAt(x, width, lefty) {
  const right = x >= width / 2;
  return right !== !!lefty ? 'fire' : 'aim';
}
// zone for a touch that starts on `target`, or null when it starts on a control
export function classify(target, x, width, lefty) {
  if (target && typeof target.closest === 'function' && target.closest(UI_SEL)) return null;
  return zoneAt(x, width, lefty);
}
export const isTap = (ms, dist) => ms < TAP_MS && dist < TAP_PX;

// h: { fireDown(id), fireUp(id), pan(dx, dy, zone), aimTap(id) }  (all optional)
export function createZones(h = {}) {
  const P = [];                     // pooled pointer records: no allocation while moving
  let fires = 0;
  const find = id => { for (let i = 0; i < P.length; i++) if (P[i].on && P[i].id === id) return P[i]; return null; };
  const free = () => { for (let i = 0; i < P.length; i++) if (!P[i].on) return P[i]; const r = { on: false, id: 0, z: '', x: 0, y: 0, t0: 0, d: 0 }; P.push(r); return r; };
  const api = {
    // returns the zone taken ('fire' | 'aim') or null when the touch is not ours
    down(id, target, x, y, t, width, lefty) {
      if (find(id)) return null;
      const z = classify(target, x, width, lefty); if (!z) return null;
      const r = free(); r.on = true; r.id = id; r.z = z; r.x = x; r.y = y; r.t0 = t; r.d = 0;
      if (z === 'fire') { fires++; h.fireDown && h.fireDown(id); }
      return z;
    },
    move(id, x, y) {
      const r = find(id); if (!r) return false;
      const dx = x - r.x, dy = y - r.y; if (!dx && !dy) return true;
      r.x = x; r.y = y; r.d += Math.abs(dx) + Math.abs(dy);
      h.pan && h.pan(dx, dy, r.z);
      return true;
    },
    // cancel = the touch was taken away (pointercancel): never counts as a tap
    up(id, t, cancel) {
      const r = find(id); if (!r) return null;
      r.on = false; const z = r.z;
      if (z === 'fire') { fires = Math.max(0, fires - 1); h.fireUp && h.fireUp(id); }
      else if (!cancel && isTap(t - r.t0, r.d)) h.aimTap && h.aimTap(id);
      return z;
    },
    reset() { for (let i = 0; i < P.length; i++) P[i].on = false; fires = 0; },
    firing: () => fires > 0,
    active: () => { let n = 0; for (let i = 0; i < P.length; i++) if (P[i].on) n++; return n; }
  };
  return api;
}
