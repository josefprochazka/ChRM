import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Bell, BellRing, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router'
import { useChatUnread } from '../api/hooks'
import { useAuth } from '../auth/authContext'
import { disablePush, enablePush, pushState, showUnread, syncPush, type PushState } from '../lib/push'
import { viewAs } from '../lib/viewAs'
import { Button, Card, ErrorMessage } from './ui'

function usePush() {
  const queryClient = useQueryClient()
  const state = useQuery({ queryKey: ['push'], queryFn: pushState, staleTime: Infinity }).data
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const change = async (action: () => Promise<PushState>) => {
    setBusy(true)
    setError(null)
    try {
      queryClient.setQueryData(['push'], await action())
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }
  return { state, busy, error, enable: () => change(enablePush), disable: () => change(disablePush) }
}

/** Nastavení: oznámení na tomhle zařízení. */
export function PushCard() {
  const { t } = useTranslation()
  const { state, busy, error, enable, disable } = usePush()
  if (!state || viewAs) return null
  return (
    <Card title={t('push.title')}>
      <p className="text-sm text-slate-600">{t(`push.${state}`)}</p>
      {state === 'off' && (
        <Button className="mt-3 min-h-11" disabled={busy} onClick={() => void enable()}>
          <Bell size={16} /> {t('push.enable')}
        </Button>
      )}
      {state === 'on' && (
        <Button variant="secondary" className="mt-3 min-h-11" disabled={busy} onClick={() => void disable()}>
          {t('push.disable')}
        </Button>
      )}
      <ErrorMessage error={error} />
    </Card>
  )
}

const hiddenKey = 'chrm.push.hint'

/** Nabídka v chatu. Kdo ji zavře, najde oznámení už jen v Nastavení. */
export function PushHint() {
  const { t } = useTranslation()
  const { state, busy, error, enable } = usePush()
  const [hidden, setHidden] = useState(() => localStorage.getItem(hiddenKey) === '1')
  if (hidden || viewAs || (state !== 'off' && state !== 'install')) return null
  return (
    <div className="mb-2 rounded-xl bg-indigo-50 py-1.5 pr-1 pl-3 text-sm text-indigo-950">
      <div className="flex items-center gap-2">
        <BellRing size={17} className="shrink-0 text-indigo-600" />
        <span className="min-w-0 flex-1">{t(state === 'install' ? 'push.install' : 'push.hint')}</span>
        {state === 'off' && (
          <Button className="shrink-0" disabled={busy} onClick={() => void enable()}>
            {t('push.enableShort')}
          </Button>
        )}
        <button
          type="button"
          aria-label={t('common.close')}
          onClick={() => {
            localStorage.setItem(hiddenKey, '1')
            setHidden(true)
          }}
          className="flex h-10 w-9 shrink-0 items-center justify-center text-indigo-400 hover:text-indigo-700"
        >
          <X size={17} />
        </button>
      </div>
      <ErrorMessage error={error} />
    </div>
  )
}

/** Běží s appkou na pozadí: číslo na ikoně, čerstvý počet po oznámení a přechod na chat po klepnutí na něj. */
export function PushSync() {
  const { me } = useAuth()
  const unread = useChatUnread()
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const userId = me?.userId
  const [chat, bible] = [unread?.common.count, unread?.bible.count]

  useEffect(() => {
    if (userId && !viewAs) void syncPush().catch(() => undefined)
  }, [userId])
  useEffect(() => {
    if (chat !== undefined && bible !== undefined && !viewAs) void showUnread(chat, bible).catch(() => undefined)
  }, [chat, bible])
  useEffect(() => {
    const worker = navigator.serviceWorker
    if (!worker) return
    const onMessage = (event: MessageEvent<'chat' | { open: string }>) => {
      if (event.data === 'chat') void queryClient.invalidateQueries({ queryKey: ['chat-unread'] })
      else if (event.data?.open) void navigate(event.data.open)
    }
    worker.addEventListener('message', onMessage)
    return () => worker.removeEventListener('message', onMessage)
  }, [queryClient, navigate])
  return null
}
