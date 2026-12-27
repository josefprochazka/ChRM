import { Check, CheckCheck, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation } from '../../api/hooks'
import type { RoleRequest } from '../../api/types'
import { useAuth } from '../../auth/authContext'
import { Avatar, Button, Card, ErrorMessage, cx } from '../../components/ui'
import { nameWithNickname } from '../../lib/labels'
import { paletteFor } from '../../lib/palette'

/** Žádosti o role a štítky po lidech. Schválit jde jedna, celý člověk, nebo všechno naráz. */
export function RoleRequests({ requests }: { requests: RoleRequest[] }) {
  const { t } = useTranslation()
  const { reload } = useAuth()
  const decide = useApiMutation(
    (body: { ids: string[]; approve: boolean }) => api.post('/api/role-requests/decide', body),
    [['role-requests'], ['teams'], ['people'], ['person'], ['service-types'], ['admin-users']],
  )
  const run = async (items: RoleRequest[], approve: boolean) => {
    // Správce smí úplně všechno – ať se neschválí omylem mezi ostatními.
    const admin = approve && items.find((r) => r.code === 'Admin')
    if (admin && !confirm(t('admin.promoteConfirm', { name: nameWithNickname(admin) }))) return
    await decide.mutateAsync({ ids: items.map((r) => r.id), approve })
    await reload()
  }

  const people = [...new Set(requests.map((r) => r.personId))].map((id) => requests.filter((r) => r.personId === id))

  return (
    <Card
      title={`${t('requests.rolesTitle')} (${requests.length})`}
      actions={
        people.length > 1 && (
          <Button disabled={decide.isPending} onClick={() => confirm(t('requests.approveAllConfirm', { count: requests.length })) && void run(requests, true)}>
            <CheckCheck size={16} /> {t('requests.approveAll')}
          </Button>
        )
      }
    >
      <ErrorMessage error={decide.error} />
      <ul className="divide-y divide-slate-100">
        {people.map((items) => (
          <li key={items[0].personId} className="flex flex-wrap items-center gap-x-3 gap-y-2 py-3">
            <Avatar firstName={items[0].firstName} lastName={items[0].lastName} />
            <span className="font-medium">{nameWithNickname(items[0])}</span>
            <span className="flex flex-1 flex-wrap gap-1.5">
              {items.map((r) => (
                <span key={r.id} className={cx('inline-flex items-center gap-1 rounded-full py-0.5 pr-1 pl-3 text-sm font-medium', paletteFor(r.color).chip)}>
                  {r.name}
                  {items.length > 1 && (
                    <button type="button" disabled={decide.isPending} onClick={() => void run([r], true)} className="rounded-full p-1.5 text-emerald-700 hover:bg-white/70" aria-label={t('requests.approveOne', { name: r.name })} title={t('requests.approveOne', { name: r.name })}>
                      <Check size={15} />
                    </button>
                  )}
                  <button type="button" disabled={decide.isPending} onClick={() => void run([r], false)} className="rounded-full p-1.5 opacity-60 hover:bg-white/70 hover:opacity-100" aria-label={t('requests.rejectOne', { name: r.name })} title={t('requests.rejectOne', { name: r.name })}>
                    <X size={15} />
                  </button>
                </span>
              ))}
            </span>
            <Button className="ml-auto" disabled={decide.isPending} onClick={() => void run(items, true)}>
              <Check size={16} /> {t('requests.approveRole')}
            </Button>
          </li>
        ))}
      </ul>
    </Card>
  )
}
