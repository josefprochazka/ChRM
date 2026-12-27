import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useGroup } from '../api/hooks'
import type { GroupDetail } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { useCanEditGroupMembers } from '../auth/abilityHooks'
import { PersonPicker } from '../components/PersonPicker'
import { Badge, Button, Card, Empty, ErrorMessage, PageHeader, Spinner } from '../components/ui'
import { dayLabel, fullName, membershipLabel } from '../lib/labels'
import { GroupForm } from './GroupsPage'

export function GroupDetailPage() {
  const { t } = useTranslation()
  const { id } = useParams<{ id: string }>()
  const ability = useAppAbility()
  const canManage = ability.can('manage', 'Group')
  const group = useGroup(id)
  const [editing, setEditing] = useState(false)
  const navigate = useNavigate()
  const archive = useApiMutation(() => api.delete(`/api/groups/${id}`), [['groups'], ['me']])

  if (group.isLoading) return <Spinner />
  if (group.error || !group.data) return <ErrorMessage error={group.error} />
  const g = group.data

  return (
    <>
      <PageHeader
        title={g.name}
        subtitle={`${t('groups.ledBy', { name: fullName(g.leader) })}${g.meetingDay ? ` · ${dayLabel[g.meetingDay]}` : ''}`}
        actions={
          canManage && (
            <>
              <Button variant="secondary" onClick={() => setEditing((v) => !v)}>
                {t('common.edit')}
              </Button>
              <Button
                variant="danger"
                onClick={async () => {
                  if (!confirm(t('groups.archiveConfirm'))) return
                  await archive.mutateAsync(undefined)
                  navigate('/groups')
                }}
              >
                {t('groups.archive')}
              </Button>
            </>
          )
        }
      />
      {editing && <GroupForm group={g} onDone={() => setEditing(false)} />}
      {g.description && <p className="mb-4 text-slate-600">{g.description}</p>}

      <div className="grid gap-4 lg:grid-cols-3">
        <MembersCard group={g} />
      </div>
    </>
  )
}

function MembersCard({ group }: { group: GroupDetail }) {
  const { t } = useTranslation()
  const canEdit = useCanEditGroupMembers() && !group.isArchived
  const canOpenPerson = useAppAbility().can('readDetails', 'Person')
  const invalidate = [['group', group.id], ['groups']]
  const add = useApiMutation((personId: string) => api.post(`/api/groups/${group.id}/members`, { personId }), invalidate)
  const remove = useApiMutation((personId: string) => api.delete(`/api/groups/${group.id}/members/${personId}`), invalidate)

  return (
    <Card title={t('groups.members', { count: group.members.length })}>
      {group.members.length === 0 ? (
        <Empty>{t('groups.noMembers')}</Empty>
      ) : (
        <ul className="divide-y divide-slate-100 text-sm">
          {group.members.map((m) => (
            <li key={m.personId} className="flex items-center justify-between py-2">
              <span>
                {canOpenPerson ? (
                  <Link to={`/people/${m.personId}`} className="text-indigo-700 hover:underline">
                    {fullName(m)}
                  </Link>
                ) : (
                  fullName(m)
                )}{' '}
                {m.membershipStatus && <Badge color={m.membershipStatus === 'Member' ? 'green' : 'gray'}>{membershipLabel[m.membershipStatus]}</Badge>}
              </span>
              {canEdit && (
                <button
                  type="button"
                  className="text-xs text-rose-600 hover:underline"
                  onClick={() => confirm(t('groups.removeConfirm', { name: fullName(m) })) && remove.mutate(m.personId)}
                >
                  {t('groups.removeLink')}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      {canEdit && (
        <div className="mt-3">
          <PersonPicker excludeIds={group.members.map((m) => m.personId)} placeholder={t('groups.addMember')} onSelect={(p) => add.mutate(p.id)} />
        </div>
      )}
      <ErrorMessage error={add.error ?? remove.error} />
    </Card>
  )
}
