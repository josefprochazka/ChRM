import { Eye } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useAdminUsers, useApiMutation } from '../../api/hooks'
import type { AdminUser } from '../../api/types'
import { useAuth } from '../../auth/authContext'
import { Avatar, Button, Card, Empty, ErrorMessage, Input, Spinner } from '../../components/ui'
import { formatDateTime, nameWithNickname, roleLabel } from '../../lib/labels'
import { startViewAs } from '../../lib/viewAs'

/** Kdo se do appky opravdu přihlašuje, kdy tu byl naposledy, a pohled jeho očima. */
export function SignedInPage() {
  const { t } = useTranslation()
  const { church } = useAuth()
  const users = useAdminUsers()
  const [search, setSearch] = useState('')
  const view = useApiMutation(
    async (user: AdminUser) => startViewAs({ ticket: (await api.post<{ ticket: string }>(`/api/admin/users/${user.personId}/view-as`)).ticket, name: nameWithNickname(user) }),
    [],
  )

  if (users.isLoading) return <Spinner />
  if (users.error) return <ErrorMessage error={users.error} />

  const signedIn = users.data!.filter((u) => u.hasAccess && u.account && !u.isArchived).sort((a, b) => (b.lastSeenAt ?? '').localeCompare(a.lastSeenAt ?? ''))
  const term = search.trim().toLocaleLowerCase('cs')
  const rows = signedIn.filter((u) => `${u.firstName} ${u.lastName} ${u.nickname ?? ''} ${u.email ?? ''}`.toLocaleLowerCase('cs').includes(term))

  return (
    <Card title={t('viewAs.listTitle', { count: signedIn.length })}>
      <p className="mb-3 text-sm text-slate-600">{t('viewAs.listText')}</p>
      <Input className="mb-2 max-w-xs" placeholder={t('admin.search')} value={search} onChange={(e) => setSearch(e.target.value)} />
      <ErrorMessage error={view.error} />
      {rows.length === 0 && <Empty>{t('viewAs.nobody')}</Empty>}
      <ul className="divide-y divide-slate-100">
        {rows.map((user) => (
          <li key={user.personId} className="flex items-center gap-3 py-2.5">
            <Avatar firstName={user.firstName} lastName={user.lastName} />
            <span className="min-w-0 flex-1">
              <span className="block truncate font-medium">{nameWithNickname(user)}</span>
              <span className="block truncate text-xs text-slate-500">
                {user.lastSeenAt ? t('viewAs.lastSeen', { when: formatDateTime(user.lastSeenAt) }) : t('viewAs.notSeen')}
                {user.roles.length > 0 && ` · ${user.roles.map((r) => roleLabel[r] ?? r).join(', ')}`}
              </span>
            </span>
            {user.personId === church?.personId ? (
              <span className="text-xs text-slate-400">{t('admin.you')}</span>
            ) : (
              <Button variant="secondary" disabled={view.isPending} onClick={() => view.mutate(user)}>
                <Eye size={16} /> {t('viewAs.look')}
              </Button>
            )}
          </li>
        ))}
      </ul>
    </Card>
  )
}
