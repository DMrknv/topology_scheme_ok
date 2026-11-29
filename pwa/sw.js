// Build replaces these two markers with the content revision and the public file list.
const REVISION = '__REVISION__';
const FILES = /* __FILES__ */ [];
const PREFIX = 'remburo-atlas:' + self.registration.scope + ':';
const CACHE = PREFIX + REVISION;
const urls = new Set(FILES.map((path) => new URL(path, self.registration.scope).href));
self.addEventListener('install', (event) => {
  event.waitUntil(
    (async () => {
      const cache = await caches.open(CACHE);
      // Do not activate an incomplete offline release. Reload also bypasses stale HTTP cache.
      await cache.addAll(
        FILES.map((path) => new Request(new URL(path, self.registration.scope), { cache: 'reload' }))
      );
      // Let an update wait until old tabs close; never mix old lazy chunks and new assets.
    })()
  );
});
self.addEventListener('activate', (event) => {
  event.waitUntil(
    (async () => {
      await Promise.all(
        (await caches.keys())
          .filter((k) => k.startsWith(PREFIX) && k !== CACHE)
          .map((k) => caches.delete(k))
      );
      await self.clients.claim();
    })()
  );
});
async function ranged(response, range) {
  // Browser PDF viewers sometimes request only a part of the cached original.
  const m = /^bytes=(\d*)-(\d*)$/.exec(range);
  if (!m || (!m[1] && !m[2])) return response;
  const blob = await response.blob(),
    n = blob.size;
  const first = m[1] ? Number(m[1]) : Math.max(0, n - Number(m[2]));
  const last = m[1] && m[2] ? Math.min(n - 1, Number(m[2])) : n - 1;
  if (first > last || first >= n)
    return new Response(null, { status: 416, headers: { 'Content-Range': `bytes */${n}` } });
  return new Response(blob.slice(first, last + 1, blob.type), {
    status: 206,
    headers: {
      'Content-Type': blob.type,
      'Content-Range': `bytes ${first}-${last}/${n}`,
      'Content-Length': String(last - first + 1),
      'Accept-Ranges': 'bytes',
    },
  });
}
self.addEventListener('fetch', (event) => {
  const req = event.request,
    url = new URL(req.url);
  if (req.method !== 'GET' || !url.href.startsWith(self.registration.scope)) return;
  url.search = '';
  url.hash = '';
  const shell = new URL('index.html', self.registration.scope).href;
  const key = urls.has(url.href) ? url.href : url.href === self.registration.scope ? shell : null;
  if (!key) return;
  event.respondWith(
    (async () => {
      const hit = await (await caches.open(CACHE)).match(key);
      if (!hit) return fetch(req);
      return req.headers.has('Range') ? ranged(hit, req.headers.get('Range')) : hit;
    })()
  );
});
