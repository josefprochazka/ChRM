import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useAttendanceOverview, useGroup, useWeekAttendance } from '../api/hooks'
import type { GroupDetail, WeekAttendance } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { useCanEditGroupMembers, useCanLeadGroup } from '../auth/abilityHooks'
import { PersonPicker } from '../components/PersonPicker'
import { Badge, Button, Card, Empty, ErrorMessage, Input, PageHeader, Spinner } from '../components/ui'
import { addDaysIso, dayLabel, formatDate, fullName, membershipLabel, todayIso, weekStartIso } from '../lib/labels'
import { GroupForm } from './GroupsPage'

export function GroupDetailPage() {
  const { t } = useTranslation()
  const { id } = useParams<{ id: string }>()
  const ability = useAppAbility()
  const canLead = useCanLeadGroup(id)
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
        {/* Docházku vidí a zadává jen vedoucí této skupinky (a admin) – kontroluje i server. */}
        {canLead && (
          <div className="space-y-4 lg:col-span-2">
            <WeekAttendanceCard groupId={g.id} />
            <AttendanceOverviewCard groupId={g.id} />
          </div>
        )}
      </div>
    </>
  )
}

function MembersCard({ group }: { group: GroupDetail }) {
  const { t } = useTranslation()
  const canEdit = useCanEditGroupMembers() && !group.isArchived
  const canOpenPerson = useAppAbility().can('readDetails', 'Person')
  const invalidate = [['group', group.id], ['groups'], ['attendance-week', group.id], ['attendance-overview', group.id]]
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

function WeekAttendanceCard({ groupId }: { groupId: string }) {
  const { t } = useTranslation()
  const currentWeek = weekStartIso(todayIso())
  const [week, setWeek] = useState(currentWeek)
  const attendance = useWeekAttendance(groupId, week, true)

  return (
    <Card
      title={t('groups.attendance')}
      actions={
        <div className="flex items-center gap-2 text-sm">
          <Button variant="ghost" onClick={() => setWeek(addDaysIso(week, -7))}>
            ←
          </Button>
          <span>{t('groups.weekOf', { date: formatDate(week) })}</span>
          <Button variant="ghost" disabled={week >= currentWeek} onClick={() => setWeek(addDaysIso(week, 7))}>
            →
          </Button>
        </div>
      }
    >
      {attendance.isLoading ? (
        <Spinner />
      ) : !attendance.data || attendance.data.rows.length === 0 ? (
        <Empty>{t('groups.empty')}</Empty>
      ) : (
        // Klíč = týden + čas načtení → po změně dat se editor založí znovu s uloženými hodnotami.
        <WeekAttendanceEditor key={`${week}-${attendance.dataUpdatedAt}`} groupId={groupId} data={attendance.data} />
      )}
    </Card>
  )
}

function WeekAttendanceEditor({ groupId, data }: { groupId: string; data: WeekAttendance }) {
  const { t } = useTranslation()
  // Nezapsaní = nebyl; vedoucí jen zaškrtne přítomné.
  const [marks, setMarks] = useState<Record<string, boolean>>(() =>
    Object.fromEntries(data.rows.map((r) => [r.personId, r.present ?? false])),
  )
  const save = useApiMutation(
    () =>
      api.put(`/api/groups/${groupId}/attendance/week`, {
        week: data.weekStart,
        entries: Object.entries(marks).map(([personId, present]) => ({ personId, present })),
      }),
    [['attendance-week', groupId], ['attendance-overview', groupId]],
  )

  return (
    <>
      <ul className="grid gap-2 sm:grid-cols-2">
        {data.rows.map((row) => (
          <li key={row.personId}>
            <label className="flex cursor-pointer items-center gap-2 rounded-lg border border-slate-200 px-3 py-2 text-sm hover:bg-slate-50">
              <input
                type="checkbox"
                checked={marks[row.personId] ?? false}
                onChange={(e) => setMarks((m) => ({ ...m, [row.personId]: e.target.checked }))}
              />
              {fullName(row)}
              {row.present === null && <span className="ml-auto text-xs text-slate-400">{t('groups.notRecorded')}</span>}
            </label>
          </li>
        ))}
      </ul>
      <div className="mt-3 flex items-center gap-3">
        <Button onClick={() => save.mutate(undefined)} disabled={save.isPending}>
          {t('groups.saveAttendance')}
        </Button>
        {save.isSuccess && <span className="text-sm text-emerald-700">{t('common.saved')}</span>}
      </div>
      <ErrorMessage error={save.error} />
    </>
  )
}

function AttendanceOverviewCard({ groupId }: { groupId: string }) {
  const { t } = useTranslation()
  const [to, setTo] = useState(todayIso())
  const [from, setFrom] = useState(addDaysIso(todayIso(), -7 * 11))
  const overview = useAttendanceOverview(groupId, from, to, true)

  return (
    <Card
      title={t('groups.overview')}
      actions={
        <div className="flex items-center gap-2 text-sm">
          <Input type="date" value={from} onChange={(e) => setFrom(e.target.value)} className="w-auto" />
          –
          <Input type="date" value={to} onChange={(e) => setTo(e.target.value)} className="w-auto" />
        </div>
      }
    >
      <ErrorMessage error={overview.error} />
      {overview.data && (
        <div className="overflow-x-auto">
          <table className="text-sm">
            <thead>
              <tr className="text-xs text-slate-500">
                <th className="py-1 pr-3 text-left">{t('groups.name2')}</th>
                {overview.data.weeks.map((w) => (
                  <th key={w} className="px-1 font-normal" title={t('groups.weekOf', { date: formatDate(w) })}>
                    {formatDate(w).replace(/ \d{4}$/, '')}
                  </th>
                ))}
                <th className="pl-3 text-right">{t('groups.total')}</th>
              </tr>
            </thead>
            <tbody>
              {overview.data.people.map((row) => (
                <tr key={row.personId} className="border-t border-slate-100">
                  <td className="whitespace-nowrap py-1 pr-3">{fullName(row)}</td>
                  {row.weeks.map((present, i) => (
                    <td key={overview.data.weeks[i]} className="px-1 text-center">
                      <span
                        className={`inline-block h-4 w-4 rounded ${present === true ? 'bg-emerald-500' : present === false ? 'bg-rose-200' : 'bg-slate-100'}`}
                        title={present === true ? t('groups.present') : present === false ? t('groups.absent') : t('groups.notRecorded')}
                      />
                    </td>
                  ))}
                  <td className="pl-3 text-right font-medium">
                    {row.presentCount}/{overview.data.weeks.length}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  )
}
