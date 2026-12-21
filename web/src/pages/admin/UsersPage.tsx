import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { useAdminUsers, useApiMutation, usePermissionOverview } from '../../api/hooks'
import type { AdminUser, Role } from '../../api/types'
import { useAuth } from '../../auth/authContext'
import { Badge, Button, Card, ErrorMessage, Input, Spinner } from '../../components/ui'
import { fullName, roleLabel, sectionLabel } from '../../lib/labels'

// Bez role (a bez služby) člověk nic nevidí – čeká, až mu admin roli přidělí.
const assignableRoles: Role[] = ['Clen', 'Hudebnik', 'Starsi', 'Vedouci', 'Admin']

export function UsersPage() {
  const { t } = useTranslation()
  const users = useAdminUsers()
  const overview = usePermissionOverview()
  const [search, setSearch] = useState('')
  const [onlyWithAccess, setOnlyWithAccess] = useState(false)

  if (users.isLoading) return <Spinner />
  if (users.error) return <ErrorMessage error={users.error} />

  const term = search.trim().toLocaleLowerCase('cs')
  const rows = users.data!.filter(
    (u) => (!onlyWithAccess || u.hasAccess) && (!term || `${u.firstName} ${u.lastName} ${u.email ?? ''}`.toLocaleLowerCase('cs').includes(term)),
  )

  return (
    <div className="space-y-4">
      {overview.data && overview.data.activeAdminCount < 2 && (
        <p className="rounded-lg bg-amber-50 p-3 text-sm text-amber-900">
          {t('admin.oneAdmin')}
        </p>
      )}
      <Card>
        <div className="mb-3 flex flex-wrap items-center gap-3">
          <Input className="max-w-xs" placeholder={t('admin.search')} value={search} onChange={(e) => setSearch(e.target.value)} />
          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" checked={onlyWithAccess} onChange={(e) => setOnlyWithAccess(e.target.checked)} /> {t('admin.onlyWithAccess')}
          </label>
          <span className="ml-auto text-sm text-slate-500">
            {t('admin.addPeopleHint')}{' '}
            <Link to="/people" className="text-indigo-700 hover:underline">
              {t('people.title')}
            </Link>
            {t('admin.addPeopleHint2')}
          </span>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase text-slate-500">
              <tr>
                <th className="py-2">{t('admin.person')}</th>
                <th>{t('admin.access')}</th>
                <th>{t('admin.roles')}</th>
                <th>{t('admin.services')}</th>
                <th>{t('admin.sees')}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {rows.map((user) => (
                <UserRow key={user.personId} user={user} />
              ))}
            </tbody>
          </table>
        </div>
      </Card>
    </div>
  )
}

function UserRow({ user }: { user: AdminUser }) {
  const { t } = useTranslation()
  const { church: me } = useAuth()
  const invalidate = [['admin-users'], ['admin-permissions'], ['me']]
  const grant = useApiMutation((sendInvitation: boolean) => api.post(`/api/admin/users/${user.personId}/access`, { sendInvitation }), invalidate)
  const revoke = useApiMutation(() => api.delete(`/api/admin/users/${user.personId}/access`), invalidate)
  const invite = useApiMutation(() => api.post(`/api/admin/users/${user.personId}/invitation`), invalidate)
  const setRoles = useApiMutation((roles: Role[]) => api.put(`/api/admin/users/${user.personId}/roles`, { roles }), invalidate)
  const error = grant.error ?? revoke.error ?? invite.error ?? setRoles.error

  const toggleRole = (role: Role, enabled: boolean) => {
    const roles = enabled ? [...user.roles, role] : user.roles.filter((r) => r !== role)
    if (role === 'Admin' && enabled && !confirm(t('admin.promoteConfirm', { name: fullName(user) }))) return
    setRoles.mutate(roles)
  }

  return (
    <tr className={user.isArchived ? 'opacity-50' : undefined}>
      <td className="py-2 align-top">
        <div className="font-medium">
          {fullName(user)} {user.personId === me?.personId && <span className="text-xs text-slate-400">{t('admin.you')}</span>}
        </div>
        <div className="text-xs text-slate-500">{user.email ?? t('admin.noEmail')}</div>
        {error && (
          <div className="mt-1">
            <ErrorMessage error={error} />
          </div>
        )}
      </td>
      <td className="align-top">
        {user.isArchived ? (
          <Badge>{t('admin.archived')}</Badge>
        ) : user.hasAccess ? (
          <div className="space-y-1">
            <Badge color="green">{t('admin.hasAccess')}</Badge>
            {user.account && (
              <div className="text-xs text-slate-500">
                {user.account.hasGoogleLogin && 'Google '}
                {user.account.hasPassword && `${t('admin.password')} `}
                {!user.account.hasGoogleLogin && !user.account.hasPassword && `${t('admin.waitingFirstLogin')} `}
                {user.account.isLockedOut && <Badge color="rose">{t('admin.locked')}</Badge>}
              </div>
            )}
            <div className="flex gap-2 text-xs">
              <button type="button" className="text-indigo-700 hover:underline" onClick={() => invite.mutate(undefined)}>
                {invite.isSuccess ? t('admin.invitationSent') : t('admin.sendInvitation')}
              </button>
              <button
                type="button"
                className="text-rose-600 hover:underline"
                onClick={() => confirm(t('admin.revokeConfirm', { name: fullName(user) })) && revoke.mutate(undefined)}
              >
                {t('admin.revoke')}
              </button>
            </div>
          </div>
        ) : (
          <Button
            variant="secondary"
            disabled={!user.email || grant.isPending}
            title={user.email ? undefined : t('admin.fillEmailFirst')}
            onClick={() => grant.mutate(true)}
          >
            {t('admin.grantAndInvite')}
          </Button>
        )}
      </td>
      <td className="align-top">
        {user.hasAccess && (
          <div className="space-y-1">
            {assignableRoles.map((role) => {
              // Správce má všechna oprávnění – ostatní role mu jen ukážeme zaškrtnuté (neukládají se).
              const implied = role !== 'Admin' && user.roles.includes('Admin')
              return (
                <label key={role} className={implied ? 'flex items-center gap-2 text-slate-400' : 'flex items-center gap-2'} title={implied ? t('admin.impliedByAdmin') : undefined}>
                  <input
                    type="checkbox"
                    checked={implied || user.roles.includes(role)}
                    disabled={implied || setRoles.isPending}
                    onChange={(e) => toggleRole(role, e.target.checked)}
                  />
                  {roleLabel[role]}
                </label>
              )
            })}
          </div>
        )}
      </td>
      <td className="space-x-1 align-top">
        {user.services.map((s) => (
          <Badge key={s.id} color="indigo">
            {s.name}
          </Badge>
        ))}
      </td>
      <td className="align-top text-xs text-slate-500">
        {user.hasAccess ? (
          <>
            {t('admin.permissionsCount', { count: user.permissions.length })}
            {user.sections.map((s) => (
              <div key={s}>+ {sectionLabel[s] ?? s}</div>
            ))}
          </>
        ) : (
          t('admin.nothing')
        )}
      </td>
    </tr>
  )
}
