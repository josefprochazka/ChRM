import { Check, Clock, Send } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, useRoleOptions } from '../api/hooks'
import type { RoleOption } from '../api/types'
import { Button, Card, ErrorMessage, PageHeader, Spinner, cx } from '../components/ui'
import { paletteFor } from '../lib/palette'

/** Nahoře moje role a služby, pod nimi žádost o další: naťukat, poslat a správce to jen schválí. */
export function AskRolePage() {
  const { t } = useTranslation()
  const options = useRoleOptions()
  const [picked, setPicked] = useState<string[]>([])
  const refresh = [['role-options'], ['role-requests'], ['me']]
  const send = useApiMutation(() => api.post('/api/role-requests/my', { codes: picked }), refresh)
  const cancel = useApiMutation((code: string) => api.delete(`/api/role-requests/my/${code}`), refresh)

  // Hudebník a Starší jsou role i štítky – lidé je čekají u rolí.
  const isRole = (o: RoleOption) => o.kind === 'Role' || o.code === 'hudebnik' || o.code === 'starsi'
  const owned = (options.data ?? []).filter((o) => o.state === 'Owned')
  const all = (options.data ?? []).filter((o) => o.state !== 'Owned')
  const groups = [
    { title: t('ask.roles'), items: all.filter(isRole) },
    { title: t('ask.services'), items: all.filter((o) => o.kind === 'Service' && !isRole(o)) },
    { title: t('ask.leadership'), items: all.filter((o) => o.kind === 'Leadership') },
  ]
  const waiting = all.some((o) => o.state === 'Pending')

  const click = (o: RoleOption) => {
    if (o.state === 'Pending') {
      if (confirm(t('ask.cancelConfirm', { name: o.name }))) cancel.mutate(o.code)
      return
    }
    setPicked((now) => (now.includes(o.code) ? now.filter((c) => c !== o.code) : [...now, o.code]))
  }

  return (
    <div className="mx-auto max-w-2xl">
      <PageHeader title={t('ask.title')} subtitle={t('ask.subtitle')} />
      {options.isLoading && <Spinner />}
      <ErrorMessage error={options.error ?? send.error ?? cancel.error} />
      {options.data && (
        <>
        <Card title={t('ask.mine')} className="mb-4">
          {owned.length === 0 ? (
            <p className="text-sm text-slate-600">{t('ask.mineNone')}</p>
          ) : (
            <ul className="flex flex-wrap gap-2">
              {owned.map((o) => (
                <li key={o.code} className={cx('inline-flex min-h-11 items-center gap-2 rounded-full px-4 text-sm font-medium', paletteFor(o.color).chip)}>
                  <Check size={16} /> {o.name}
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card title={t('ask.more')}>
          <p className="mb-4 text-sm text-slate-600">{t('ask.moreText')}</p>
          <div className="space-y-5">
            {groups
              .filter((g) => g.items.length > 0)
              .map((group) => (
                <section key={group.title}>
                  <h2 className="mb-2 text-xs font-semibold tracking-wide text-slate-500 uppercase">{group.title}</h2>
                  <div className="flex flex-wrap gap-2">
                    {group.items.map((o) => {
                      const on = picked.includes(o.code)
                      return (
                        <button
                          key={o.code}
                          type="button"
                          aria-pressed={on}
                          disabled={cancel.isPending}
                          onClick={() => click(o)}
                          className={cx(
                            'inline-flex min-h-11 items-center gap-2 rounded-full border px-4 text-sm font-medium transition',
                            o.state === 'Pending' && 'border-dashed border-amber-400 bg-amber-50 text-amber-900',
                            o.state === 'Free' && (on ? 'border-indigo-600 bg-indigo-600 text-white' : 'border-slate-300 bg-white text-slate-800 hover:bg-slate-50'),
                          )}
                        >
                          {on ? <Check size={16} /> : o.state === 'Pending' ? <Clock size={16} /> : <span className={cx('h-2.5 w-2.5 rounded-full', paletteFor(o.color).dot)} />}
                          {o.name}
                          {o.state !== 'Free' && <span className="text-xs font-normal opacity-75">{t(`ask.${o.state}`)}</span>}
                        </button>
                      )
                    })}
                  </div>
                </section>
              ))}
          </div>
          <div className="mt-6 flex flex-wrap items-center gap-3 border-t border-slate-100 pt-4">
            <Button
              disabled={picked.length === 0 || send.isPending}
              onClick={async () => {
                await send.mutateAsync(undefined)
                setPicked([])
              }}
            >
              <Send size={16} /> {picked.length ? t('ask.sendCount', { count: picked.length }) : t('ask.send')}
            </Button>
            {waiting && picked.length === 0 && <p className="text-sm text-amber-800">{t('ask.waiting')}</p>}
          </div>
        </Card>
        </>
      )}
    </div>
  )
}
