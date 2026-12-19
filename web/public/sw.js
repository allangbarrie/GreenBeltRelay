// The service worker: a script the browser keeps running for this site, between the page and the network.
// It keeps a copy of the app itself (the page, scripts, styles, fonts and logos) so the site still opens with no
// signal. It does NOT cache results from the API: the app saves the last results it showed (src/api/persist.ts),
// with the time they were fetched, so it can say how old they are.
//
// Only registered in production builds (src/pwa.ts). The API serves this file with "no-cache", so a changed
// version is picked up on the next visit.

const VERSION = 1
const SHELL = `gbr-shell-v${VERSION}` // index.html, the manifest and icons
const ASSETS = `gbr-assets-v${VERSION}` // /assets/*: Vite's hashed scripts, styles and fonts

self.addEventListener('install', (event) => {
  event.waitUntil(
    (async () => {
      const shell = await caches.open(SHELL)
      await shell.addAll(['/manifest.webmanifest', '/brand/logo-landscape-reverse.webp', '/brand/logo-compact-colour.webp', '/brand/logo-compact-reverse.webp', '/brand/icon-192.png'])
      // The first visit fetched the page's scripts before this worker existed, so fetch them again into the cache.
      await saveIndex(await fetch('/', { cache: 'no-cache' }))
    })(),
  )
  self.skipWaiting() // take over from an older version straight away
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    (async () => {
      for (const name of await caches.keys()) {
        if (name !== SHELL && name !== ASSETS) await caches.delete(name) // an older version's caches
      }
      await self.clients.claim() // control pages already open, not just the next ones
    })(),
  )
})

self.addEventListener('fetch', (event) => {
  const request = event.request
  const url = new URL(request.url)
  // Leave the API, live updates and other sites to the network as normal.
  if (request.method !== 'GET' || url.origin !== self.location.origin) return
  if (url.pathname.startsWith('/api/') || url.pathname.startsWith('/hubs/')) return

  if (request.mode === 'navigate') {
    event.respondWith(page(request))
  } else if (url.pathname.startsWith('/assets/')) {
    event.respondWith(cacheFirst(request, ASSETS))
  } else {
    event.respondWith(staleWhileRevalidate(request, SHELL))
  }
})

/** Pages: the network first, so a new version shows at once; the saved index.html when there's no signal. */
async function page(request) {
  try {
    const response = await fetch(request)
    if (response.ok && response.headers.get('content-type')?.includes('text/html')) await saveIndex(response.clone())
    return response
  } catch {
    // Every page is the same index.html: React Router picks the page from the address.
    return (await caches.match('/', { cacheName: SHELL })) ?? Response.error()
  }
}

/** Keeps index.html and the scripts and styles it names, and drops those of older builds. */
async function saveIndex(response) {
  if (!response.ok) return
  const html = await response.clone().text()
  await (await caches.open(SHELL)).put('/', response)
  const wanted = [...html.matchAll(/(?:src|href)="(\/assets\/[^"]+)"/g)].map((m) => m[1])
  const assets = await caches.open(ASSETS)
  await Promise.all(wanted.map(async (path) => (await assets.match(path)) || assets.add(path)))
  // Scripts and styles not named by this build are old; fonts are kept (the stylesheet names them, not the page).
  for (const key of await assets.keys()) {
    const path = new URL(key.url).pathname
    if (/\.(js|css)$/.test(path) && !wanted.includes(path)) await assets.delete(key)
  }
}

/** Hashed files never change, so a saved copy is always right. */
async function cacheFirst(request, cacheName) {
  const cached = await caches.match(request, { cacheName })
  if (cached) return cached
  const response = await fetch(request)
  if (response.ok) await (await caches.open(cacheName)).put(request, response.clone())
  return response
}

/** Logos and icons: the saved copy at once, refreshed in the background for next time. */
async function staleWhileRevalidate(request, cacheName) {
  const cache = await caches.open(cacheName)
  const cached = await cache.match(request)
  const fresh = fetch(request)
    .then((response) => {
      if (response.ok) void cache.put(request, response.clone())
      return response
    })
    .catch(() => undefined)
  return cached ?? (await fresh) ?? Response.error()
}
