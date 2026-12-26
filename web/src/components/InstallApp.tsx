import { Download, EllipsisVertical, Share, Smartphone, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Button, Card, cx } from './ui'

// Instalace jako aplikace (PWA). Android/Chrome/Edge nabídne vlastní dialog (beforeinstallprompt),
// iPhone/iPad to neumí – tam ukážeme návod „Sdílet → Přidat na plochu“.

interface BeforeInstallPromptEvent extends Event {
  prompt: () => Promise<void>
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>
}

let deferredPrompt: BeforeInstallPromptEvent | null = null
const listeners = new Set<() => void>()

window.addEventListener('beforeinstallprompt', (event) => {
  event.preventDefault()
  deferredPrompt = event as BeforeInstallPromptEvent
  listeners.forEach((l) => l())
})
window.addEventListener('appinstalled', () => {
  deferredPrompt = null
  listeners.forEach((l) => l())
})

const isStandalone = () =>
  window.matchMedia('(display-mode: standalone)').matches || (navigator as Navigator & { standalone?: boolean }).standalone === true

const isIos = () => /iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)

const dismissKey = 'chrm.install.dismissed'

export function useInstallState() {
  const [, setTick] = useState(0)
  useEffect(() => {
    const listener = () => setTick((n) => n + 1)
    listeners.add(listener)
    return () => void listeners.delete(listener)
  }, [])

  return {
    installed: isStandalone(),
    canPrompt: deferredPrompt !== null,
    ios: isIos(),
    install: async () => {
      if (!deferredPrompt) return
      await deferredPrompt.prompt()
      await deferredPrompt.userChoice.catch(() => null)
      deferredPrompt = null
      listeners.forEach((l) => l())
    },
  }
}

/** Karta „Nainstalovat appku“. Kompaktní varianta jde odkliknout a už se neukáže. */
export function InstallAppCard({ compact }: { compact?: boolean }) {
  const { t } = useTranslation()
  const { installed, canPrompt, ios, install } = useInstallState()
  const [dismissed, setDismissed] = useState(() => localStorage.getItem(dismissKey) === '1')

  if (installed) return compact ? null : <Card title={t('install.title')}><p className="text-sm text-emerald-700">{t('install.done')}</p></Card>
  if (compact && (dismissed || (!canPrompt && !ios))) return null

  const dismiss = () => {
    localStorage.setItem(dismissKey, '1')
    setDismissed(true)
  }

  return (
    <Card className={compact ? 'border-indigo-200 bg-indigo-50/60' : undefined}>
      <div className="flex items-start gap-3">
        <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-white text-indigo-600 shadow-sm">
          <Smartphone size={22} />
        </span>
        <div className="min-w-0 flex-1 space-y-2">
          <p className="font-semibold text-slate-900">{t('install.title')}</p>
          <p className="text-sm text-slate-600">{t('install.text')}</p>
          {canPrompt && (
            <Button onClick={() => void install()}>
              <Download size={16} /> {t('install.button')}
            </Button>
          )}
          {(ios || !compact) && (
            <p className="flex items-start gap-1.5 text-sm text-slate-700">
              <Share size={16} className="mt-0.5 shrink-0 text-indigo-600" />
              <span>
                <strong>{t('install.iosTitle')}:</strong> {t('install.iosSteps')}
              </span>
            </p>
          )}
          {!compact && !canPrompt && (
            <p className="text-sm text-slate-700">
              <strong>{t('install.androidTitle')}:</strong> {t('install.androidSteps')}
            </p>
          )}
        </div>
        {compact && (
          <button type="button" onClick={dismiss} className="rounded-lg p-1 text-slate-400 hover:bg-white" aria-label={t('install.later')}>
            <X size={18} />
          </button>
        )}
      </div>
    </Card>
  )
}

/** Návod: jak dostat appku do mobilu. Na počítači řekne, co v mobilu otevřít. */
export function InstallSteps() {
  const { t } = useTranslation()
  const { installed, canPrompt, ios, install } = useInstallState()
  if (installed) return <p className="font-semibold">✅ {t('install.done')}</p>

  const mobile = ios || /android/i.test(navigator.userAgent)
  const phones = [
    { key: 'android', show: !ios, icon: EllipsisVertical, steps: ['openChrome', 'androidMenu', 'androidAdd'] },
    { key: 'ios', show: ios || !mobile, icon: Share, steps: ['openSafari', 'iosShare', 'iosAdd'] },
  ].filter((p) => p.show)

  return (
    <div className="space-y-3">
      <p>{t('install.guideText')}</p>
      {!mobile && (
        <p className="rounded-2xl bg-white px-4 py-3 text-center shadow-sm">
          {t('install.onPhone')} <b className="block text-lg break-all">{location.host}</b>
        </p>
      )}
      {canPrompt && (
        <Button className="w-full" onClick={() => void install()}>
          <Download size={18} /> {t(mobile ? 'install.button' : 'install.buttonHere')}
        </Button>
      )}
      <div className={cx('grid gap-3', phones.length > 1 && 'sm:grid-cols-2')}>
        {phones.map((phone) => (
          <div key={phone.key} className="rounded-2xl bg-white/70 p-4">
            <p className="mb-2 flex items-center gap-2 font-bold">
              <Smartphone size={18} /> {t(`install.${phone.key}Title`)}
            </p>
            <ol className="list-decimal space-y-1.5 pl-5 text-sm">
              <li>{t(`install.${phone.steps[0]}`)}</li>
              <li>
                {t(`install.${phone.steps[1]}`)} <phone.icon size={18} className="inline rounded bg-white p-0.5 shadow-sm" />
              </li>
              <li>{t(`install.${phone.steps[2]}`)}</li>
            </ol>
          </div>
        ))}
      </div>
    </div>
  )
}
