import { ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useAuth } from '../auth/authContext'
import { Button } from './ui'

/**
 * Jemná informace (GDPR) – co o člověku kostel vede a proč. Ukáže se jednou po vstupu do kostela,
 * neblokuje práci, stačí „Rozumím“.
 */
export function PrivacyNotice() {
  const { t } = useTranslation()
  const { church, reload } = useAuth()
  const [busy, setBusy] = useState(false)
  if (!church) return null

  const acknowledge = async () => {
    setBusy(true)
    try {
      await api.post('/api/me/privacy-notice')
      await reload()
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="fixed inset-x-3 bottom-20 z-40 mx-auto max-w-lg rounded-2xl border border-indigo-100 bg-white p-4 shadow-xl lg:bottom-6">
      <div className="flex gap-3">
        <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-indigo-50 text-indigo-600">
          <ShieldCheck size={22} />
        </span>
        <div className="space-y-2 text-sm text-slate-700">
          <p className="font-semibold text-slate-900">{t('privacy.title', { church: church.churchName })}</p>
          <p>{t('privacy.what')}</p>
          <p>{t('privacy.who')}</p>
          <p className="text-slate-500">{t('privacy.rights')}</p>
          <div className="flex justify-end pt-1">
            <Button onClick={acknowledge} disabled={busy}>
              {t('privacy.ok')}
            </Button>
          </div>
        </div>
      </div>
    </div>
  )
}
