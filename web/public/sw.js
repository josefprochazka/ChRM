// Service worker jen kvůli instalaci appky (PWA). Nic necachuje – data jsou vždy čerstvá ze serveru,
// takže po nasazení nové verze nikdo neuvízne ve staré.
self.addEventListener('install', () => self.skipWaiting())
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()))
self.addEventListener('fetch', () => {})
