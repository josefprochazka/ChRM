// Service worker kvůli instalaci appky (PWA) a oznámením. Nic necachuje – data jsou vždy čerstvá ze serveru,
// takže po nasazení nové verze nikdo neuvízne ve staré.
self.addEventListener('install', () => self.skipWaiting())
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()))
self.addEventListener('fetch', () => {})

const windows = () => self.clients.matchAll({ type: 'window', includeUncontrolled: true })

// Nová zpráva v chatu: oznámení a číslo na ikoně. Oznámení z jednoho chatu se nahrazují, ať jich není plná lišta.
self.addEventListener('push', (event) => {
  const note = event.data ? event.data.json() : null
  if (!note) return
  event.waitUntil(
    Promise.all([
      self.registration.showNotification(note.title, {
        body: note.body,
        tag: note.tag,
        renotify: true,
        icon: '/icons/icon-192.png',
        data: { url: note.url },
      }),
      self.navigator.setAppBadge ? self.navigator.setAppBadge(note.unread).catch(() => undefined) : undefined,
      windows().then((open) => open.forEach((w) => w.postMessage('chat'))),
    ]),
  )
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  const url = event.notification.data?.url ?? '/'
  event.waitUntil(
    windows().then(async (open) => {
      if (open.length === 0) return self.clients.openWindow(url)
      const target = await open[0].focus()
      // Appka přejde na chat sama, bez nového načtení.
      target.postMessage({ open: url })
    }),
  )
})
