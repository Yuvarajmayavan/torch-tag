// Torch Tag service worker. Bump VERSION on every release so phones drop old caches.
// HTML/JS/CSS/manifest: network first (revalidated, never stale while online), cache only as an offline fallback.
// Models, sounds, art: cache first (big, rarely change; a new VERSION clears them).
const VERSION = 'tt-v6.0.2';
const CORE = ['./', 'index.html', 'manifest.webmanifest', 'icon.svg'];
self.addEventListener('install', e => { self.skipWaiting(); e.waitUntil(caches.open(VERSION).then(c => c.addAll(CORE)).catch(() => { })); });
self.addEventListener('activate', e => e.waitUntil((async () => {
  for (const k of await caches.keys()) if (k !== VERSION) await caches.delete(k);
  await self.clients.claim();
})()));
self.addEventListener('fetch', e => {
  const r = e.request, u = new URL(r.url);
  if (r.method !== 'GET' || u.origin !== location.origin) return;         // CDNs (three.js, fonts, PeerJS, MediaPipe) go straight to the network
  if (u.pathname.includes('/assets/')) {
    e.respondWith(caches.match(r).then(hit => hit || fetch(r).then(res => { if (res.ok && res.status === 200) { const c = res.clone(); caches.open(VERSION).then(x => x.put(r, c)); } return res; })));
    return;
  }
  e.respondWith(fetch(r, { cache: 'no-cache' }).then(res => {
    if (res.ok) { const c = res.clone(); caches.open(VERSION).then(x => x.put(r, c)); }
    return res;
  }).catch(() => caches.match(r, { ignoreSearch: true }).then(hit => hit || caches.match('index.html'))));
});
