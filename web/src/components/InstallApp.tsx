import { Download, Share, Smartphone, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Button, Card } from './ui'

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
