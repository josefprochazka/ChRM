import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { useAdminUsers, useApiMutation, usePermissionOverview } from '../../api/hooks'
import type { AdminUser, Role } from '../../api/types'
import { useAppAbility, useAuth } from '../../auth/authContext'
import { InviteButton } from '../../components/InviteButton'
import { PersonEditModal } from '../../components/PersonEditForm'
import { Tag } from '../../components/Tag'
import { Badge, Card, ErrorMessage, Input, Spinner } from '../../components/ui'
import { nameWithNickname, roleLabel, sectionLabel } from '../../lib/labels'
import { builtInRoles } from '../../lib/roles'

const shownRoles: Role[] = builtInRoles.map((r) => r.role)

export function UsersPage() {
  const { t } = useTranslation()
  const users = useAdminUsers()
  const [search, setSearch] = useState('')
  const [onlyWithAccess, setOnlyWithAccess] = useState(false)

  if (users.isLoading) return <Spinner />
  if (users.error) return <ErrorMessage error={users.error} />

  const term = search.trim().toLocaleLowerCase('cs')
  const rows = users.data!.filter(
    (u) => (!onlyWithAccess || u.hasAccess) && (!term || `${u.firstName} ${u.lastName} ${u.email ?? ''} ${u.nickname ?? ''}`.toLocaleLowerCase('cs').includes(term)),
  )

  return (
    <div className="space-y-4">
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
  // Plynou samy: nečlen nemá žádnou jinou roli, služebník je každý, kdo má nějakou službu (bez ní ho jde přidělit ručně).
  const derivedRoles: Role[] = user.services.some((s) => s.kind === 'Service') ? ['Neclen', 'Sluzba'] : ['Neclen']
  const canEdit = useAppAbility().can('manage', 'Person') && !user.isArchived
  const [editing, setEditing] = useState(false)
  const ownRoles = (usePermissionOverview().data?.roles ?? []).filter((r) => r.name)
  const ownName = (role: Role) => ownRoles.find((r) => r.role === role)?.name
  const invalidate = [['admin-users'], ['admin-permissions'], ['teams'], ['people'], ['me']]
  const revoke = useApiMutation(() => api.delete(`/api/admin/users/${user.personId}/access`), invalidate)
  const invite = useApiMutation(() => api.post(`/api/admin/users/${user.personId}/invitation`), invalidate)
  const setRoles = useApiMutation((roles: Role[]) => api.put(`/api/admin/users/${user.personId}/roles`, { roles }), invalidate)
  const error = revoke.error ?? invite.error ?? setRoles.error

  const toggleRole = (role: Role, enabled: boolean) => {
    const own = user.roles.filter((r) => !derivedRoles.includes(r))
    const roles = enabled ? [...own, role] : own.filter((r) => r !== role)
    if (role === 'Admin' && enabled && !confirm(t('admin.promoteConfirm', { name: nameWithNickname(user) }))) return
    setRoles.mutate(roles)
  }

  return (
    <tr className={user.isArchived ? 'opacity-50' : undefined}>
      <td className="py-2 align-top">
        <div className="font-medium">
          {canEdit ? (
            <button type="button" className="text-left text-indigo-700 hover:underline" onClick={() => setEditing(true)}>
              {nameWithNickname(user)}
            </button>
          ) : (
            nameWithNickname(user)
          )}{' '}
          {user.personId === me?.personId && <span className="text-xs text-slate-400">{t('admin.you')}</span>}
        </div>
        <div className="text-xs text-slate-500">{user.email ?? t('admin.noEmail')}</div>
        {editing && <PersonEditModal personId={user.personId} onClose={() => setEditing(false)} />}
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
            {user.account ? <Badge color="green">{t('admin.hasAccess')}</Badge> : <Badge color="amber">{t('admin.invited')}</Badge>}
            {user.account && (
              <div className="text-xs text-slate-500">
                {user.account.hasGoogleLogin && 'Google '}
                {user.account.hasPassword && `${t('admin.password')} `}
                {user.account.isLockedOut && <Badge color="rose">{t('admin.locked')}</Badge>}
              </div>
            )}
            <div className="flex gap-2 text-xs">
              {!user.account && user.email && (
                <button type="button" className="text-indigo-700 hover:underline disabled:opacity-60" disabled={invite.isPending || invite.isSuccess} onClick={() => invite.mutate(undefined)}>
                  {invite.isSuccess ? t('admin.invitationSent') : t('admin.resendInvitation')}
                </button>
              )}
              <button
                type="button"
                className="text-rose-600 hover:underline"
                onClick={() => confirm(t('admin.revokeConfirm', { name: nameWithNickname(user) })) && revoke.mutate(undefined)}
              >
                {t('admin.revoke')}
              </button>
            </div>
          </div>
        ) : null}
        {!user.isArchived && <InviteButton person={{ ...user, id: user.personId }} />}
      </td>
      <td className="align-top">
        {user.hasAccess && (
          <div className="space-y-1">
            {[...shownRoles, ...ownRoles.map((r) => r.role)].map((role) => {
              if (derivedRoles.includes(role) && !user.roles.includes(role)) return null
              // Správce má všechna oprávnění – ostatní role mu jen ukážeme zaškrtnuté (neukládají se).
              const implied = role !== 'Admin' && user.roles.includes('Admin')
              // Vedoucí kapely je vždy i Hudebník.
              const fixed = implied || derivedRoles.includes(role) || (role === 'Hudebnik' && user.roles.includes('VedouciKapely'))
              return (
                <label key={role} className={fixed ? 'flex items-center gap-2 text-slate-400' : 'flex items-center gap-2'} title={implied ? t('admin.impliedByAdmin') : ownName(role) ? t('admin.roleHintOwn') : t(`admin.roleHint.${role}`)}>
                  <input
                    type="checkbox"
                    checked={implied || user.roles.includes(role)}
                    disabled={fixed || setRoles.isPending}
                    onChange={(e) => toggleRole(role, e.target.checked)}
                  />
                  {ownName(role) ?? roleLabel[role]}
                </label>
              )
            })}
          </div>
        )}
      </td>
      <td className="space-x-1 align-top">
        {user.services.filter((s) => s.kind !== 'Role').map((s) => (
          <Tag key={s.id} name={s.name} color={s.color} />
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
