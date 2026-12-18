import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router'
import { z } from 'zod'
import { api } from '../api/client'
import { useAdminUsers, useApiMutation, useGroups } from '../api/hooks'
import type { DayOfWeek, GroupDetail, GroupInput } from '../api/types'
import { useAppAbility, useAuth } from '../auth/authContext'
import { Badge, Button, Card, Empty, ErrorMessage, Field, Input, PageHeader, Select, Spinner, Textarea } from '../components/ui'
import { dayLabel, days, fullName } from '../lib/labels'

export function GroupsPage() {
  const { church: me } = useAuth()
  const ability = useAppAbility()
  const canManage = ability.can('manage', 'Group')
  const [search, setSearch] = useState('')
  const [leaderId, setLeaderId] = useState('')
  const [showCreate, setShowCreate] = useState(false)
  const allGroups = useGroups()
  const groups = useGroups({ search, leaderPersonId: leaderId || undefined })

  // Seznam vedoucích pro filtr „kdo vede jakou skupinku“.
  const leaders = [...new Map((allGroups.data ?? []).map((g) => [g.leader.id, g.leader])).values()]

  return (
    <>
      <PageHeader
        title="Skupinky"
        actions={canManage && <Button onClick={() => setShowCreate((v) => !v)}>{showCreate ? 'Zavřít' : 'Nová skupinka'}</Button>}
      />
      {showCreate && <GroupForm onDone={() => setShowCreate(false)} />}

      <Card className="mb-4">
        <div className="grid gap-3 sm:grid-cols-2">
          <Input placeholder="Hledat skupinku nebo vedoucího…" value={search} onChange={(e) => setSearch(e.target.value)} />
          <Select value={leaderId} onChange={(e) => setLeaderId(e.target.value)}>
            <option value="">Všichni vedoucí</option>
            {leaders.map((l) => (
              <option key={l.id} value={l.id}>
                {fullName(l)}
              </option>
            ))}
          </Select>
        </div>
      </Card>

      <Card>
        {groups.isLoading ? (
          <Spinner />
        ) : (groups.data ?? []).length === 0 ? (
          <Empty>Žádné skupinky.</Empty>
        ) : (
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase text-slate-500">
              <tr>
                <th className="py-2">Skupinka</th>
                <th>Vedoucí</th>
                <th>Schází se</th>
                <th className="text-right">Členů</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {groups.data!.map((group) => {
                const isMine = me?.ledGroupIds.includes(group.id) || me?.memberGroupIds.includes(group.id)
                return (
                  <tr key={group.id}>
                    <td className="py-2 font-medium">
                      {/* Detail vidí jen vedoucí, admin a členové skupinky. */}
                      {isMine || canManage ? (
                        <Link to={`/groups/${group.id}`} className="text-indigo-700 hover:underline">
                          {group.name}
                        </Link>
                      ) : (
                        group.name
                      )}{' '}
                      {me?.ledGroupIds.includes(group.id) && <Badge color="indigo">vedu</Badge>}
                    </td>
                    <td>{fullName(group.leader)}</td>
                    <td className="text-slate-600">{group.meetingDay ? dayLabel[group.meetingDay] : '—'}</td>
                    <td className="text-right">{group.memberCount}</td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        )}
      </Card>
    </>
  )
}

const groupSchema = z.object({
  name: z.string().trim().min(1, 'Povinné').max(100),
  description: z.string().max(1000),
  meetingDay: z.string(),
  leaderPersonId: z.string().min(1, 'Vyberte vedoucího'),
})

type GroupFormValues = z.infer<typeof groupSchema>

const toGroupInput = (v: GroupFormValues): GroupInput => ({
  name: v.name,
  description: v.description || null,
  meetingDay: (v.meetingDay || null) as DayOfWeek | null,
  leaderPersonId: v.leaderPersonId,
})

/** Formulář pro založení i úpravu skupinky (jen admin). Vedoucí = člověk s rolí Vedoucí nebo Admin. */
export function GroupForm({ group, onDone }: { group?: GroupDetail; onDone: () => void }) {
  const navigate = useNavigate()
  const users = useAdminUsers()
  const candidates = (users.data ?? []).filter((u) => u.hasAccess && (u.roles.includes('Vedouci') || u.roles.includes('Admin')))
  const form = useForm<GroupFormValues>({
    resolver: zodResolver(groupSchema),
    defaultValues: {
      name: group?.name ?? '',
      description: group?.description ?? '',
      meetingDay: group?.meetingDay ?? '',
      leaderPersonId: group?.leader.id ?? '',
    },
  })
  const save = useApiMutation(
    (values: GroupFormValues) =>
      group ? api.put<GroupDetail>(`/api/groups/${group.id}`, toGroupInput(values)) : api.post<GroupDetail>('/api/groups', toGroupInput(values)),
    [['groups'], ['group', group?.id], ['me']],
  )
  const errors = form.formState.errors

  return (
    <Card title={group ? 'Upravit skupinku' : 'Nová skupinka'} className="mb-4">
      <form
        className="grid gap-3 sm:grid-cols-2"
        noValidate
        onSubmit={form.handleSubmit(async (values) => {
          const saved = await save.mutateAsync(values)
          onDone()
          if (!group) navigate(`/groups/${saved.id}`)
        })}
      >
        <Field label="Název" error={errors.name?.message}>
          <Input {...form.register('name')} />
        </Field>
        <Field label="Vedoucí" error={errors.leaderPersonId?.message}>
          <Select {...form.register('leaderPersonId')}>
            <option value="">Vyberte…</option>
            {candidates.map((u) => (
              <option key={u.personId} value={u.personId}>
                {fullName(u)}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Den setkávání">
          <Select {...form.register('meetingDay')}>
            <option value="">—</option>
            {days.map((d) => (
              <option key={d} value={d}>
                {dayLabel[d]}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Popis">
          <Textarea rows={2} {...form.register('description')} />
        </Field>
        <div className="sm:col-span-2">
          <ErrorMessage error={save.error} />
        </div>
        <div className="flex gap-2 sm:col-span-2">
          <Button type="submit" disabled={save.isPending}>
            Uložit
          </Button>
          <Button variant="secondary" onClick={onDone}>
            Zrušit
          </Button>
        </div>
      </form>
    </Card>
  )
}
