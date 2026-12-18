// WebXR AR support check + session request (ARCore on Android Chrome). Room tracking keeps robots, bullet holes and
// the floor fixed in the real room while you walk; without it the 3D view only turns with the phone (gyro).
import { settings } from './ui.js';
let supported = false;
export const xrReady = (async () => {
  try { supported = !!(window.isSecureContext && navigator.xr && await navigator.xr.isSessionSupported('immersive-ar')); } catch (e) { supported = false; }
  return supported;
})();
export const arSupported = () => supported;
export const arWanted = () => supported && settings.track !== 'gyro';
// call straight from the tap that starts the game (before any await): the browser needs the tap for AR.
// Resolves to the session, or null (not wanted / refused / not supported) and the game uses the gyro instead.
export function requestAR() {
  if (!arWanted()) return null;
  try {
    return navigator.xr.requestSession('immersive-ar', {
      requiredFeatures: ['local', 'dom-overlay'], optionalFeatures: ['local-floor', 'hit-test'],
      domOverlay: { root: document.body }
    }).catch(e => { console.warn('AR not started:', e && e.message); return null; });
  } catch (e) { return null; }
}
