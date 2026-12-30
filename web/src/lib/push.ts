import { api } from '../api/client'

export type PushState = 'unsupported' | 'install' | 'denied' | 'off' | 'on'

const isIos = () => /iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)
const isStandalone = () => window.matchMedia('(display-mode: standalone)').matches || (navigator as Navigator & { standalone?: boolean }).standalone === true

const isSupported = () => 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window

const bytes = (base64url: string) => Uint8Array.from(atob(base64url.replaceAll('-', '+').replaceAll('_', '/')), (c) => c.charCodeAt(0))
const sameKey = (a: ArrayBuffer | null, b: Uint8Array) => !!a && a.byteLength === b.length && new Uint8Array(a).every((x, i) => x === b[i])

async function subscription() {
  const registration = await navigator.serviceWorker.getRegistration()
  return (await registration?.pushManager.getSubscription()) ?? null
}

/** Jak je na tom tohle zařízení. iPhone umí oznámení jen v appce přidané na plochu. */
export async function pushState(): Promise<PushState> {
  if (isIos() && !isStandalone()) return 'install'
  if (!isSupported()) return 'unsupported'
  if (Notification.permission === 'denied') return 'denied'
  return Notification.permission === 'granted' && (await subscription()) ? 'on' : 'off'
}

async function register() {
  const key = bytes((await api.get<{ publicKey: string }>('/api/push/key')).publicKey)
  const registration = await navigator.serviceWorker.ready
  let current = await registration.pushManager.getSubscription()
  // Server má nový klíč (třeba po obnově ze zálohy) – starý odběr by už nic nedostal.
  if (current && !sameKey(current.options.applicationServerKey, key)) {
    await current.unsubscribe()
    current = null
  }
  current ??= await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: key })
  const { endpoint, keys } = current.toJSON()
  await api.post('/api/push/subscribe', { endpoint, p256dh: keys?.p256dh, auth: keys?.auth })
}

/** Volat jen po klepnutí – jinak se prohlížeč nezeptá. */
export async function enablePush(): Promise<PushState> {
  if ((await Notification.requestPermission()) === 'granted') await register()
  return pushState()
}

export async function disablePush(): Promise<PushState> {
  const current = await subscription()
  if (current) {
    await api.post('/api/push/unsubscribe', { endpoint: current.endpoint })
    await current.unsubscribe()
  }
  return pushState()
}

/** Po otevření appky: odběr připsat tomu, kdo je teď přihlášený. */
export async function syncPush() {
  if ((await pushState()) === 'on') await register()
}

/** Číslo na ikoně appky; při nule zmizí i oznámení, která už člověk viděl v chatu. */
export async function showUnread(chat: number, bible: number) {
  const total = chat + bible
  if ('setAppBadge' in navigator) await (total > 0 ? navigator.setAppBadge(total) : navigator.clearAppBadge()).catch(() => undefined)
  const registration = await navigator.serviceWorker?.getRegistration()
  const read = [chat === 0 && 'chat', bible === 0 && 'bible'].filter(Boolean)
  for (const note of (await registration?.getNotifications?.()) ?? []) if (read.includes(note.tag)) note.close()
}
