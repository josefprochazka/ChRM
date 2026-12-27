import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useCaregivers, useMyPeople, useNotes, usePerson, useServiceTypes } from '../api/hooks'
import type { PersonDetail } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { InviteButton } from '../components/InviteButton'
import { PersonPicker } from '../components/PersonPicker'
import { Tag } from '../components/Tag'
import { Badge, Button, Card, Empty, ErrorMessage, Field, Input, PageHeader, Select, Spinner, Textarea } from '../components/ui'
import { formatDate, formatDateTime, fullName, membershipLabel } from '../lib/labels'
import { personSchema, toPersonInput, type PersonFormValues } from '../lib/personForm'
import { PersonFields } from './PeoplePage'

export function PersonDetailPage() {
  const { t } = useTranslation()
  const { id } = useParams<{ id: string }>()
  const ability = useAppAbility()
  const canSeeDetails = ability.can('readDetails', 'Person')
  const person = usePerson(id, canSeeDetails)
  const myPeople = useMyPeople()

  // Člen bez role Vedouci vidí jen lidi, kterým se věnuje – a u nich jen poznámky.
  if (!canSeeDetails) {
    const mine = myPeople.data?.find((p) => p.id === id)
    if (myPeople.isLoading) return <Spinner />
    if (!mine) return <p className="text-slate-600">{t('people.notVisible')}</p>
    return (
      <>
        <PageHeader title={fullName(mine)} subtitle={t('people.youCareFor')} />
        <NotesCard personId={id!} />
      </>
    )
  }

  if (person.isLoading) return <Spinner />
  if (person.error || !person.data) return <ErrorMessage error={person.error} />
  const p = person.data

  return (
    <>
      <PageHeader
        title={fullName(p)}
        subtitle={p.isArchived ? t('people.archivedPerson') : undefined}
        actions={
          <>
            <Badge color={p.membershipStatus === 'Member' ? 'green' : 'gray'}>{membershipLabel[p.membershipStatus]}</Badge>
            {p.hasAccess && <Badge color="indigo">{t('people.appAccess')}</Badge>}
          </>
        }
      />
      <div className="grid gap-4 lg:grid-cols-3">
        <div className="space-y-4 lg:col-span-1">
          <InfoCard person={p} />
          <ServicesCard person={p} />
          <Card title={t('people.groups')}>
            {p.groups.length === 0 ? (
              <Empty>{t('people.noGroups')}</Empty>
            ) : (
              <ul className="space-y-1 text-sm">
                {p.groups.map((g) => (
                  <li key={g.groupId}>
                    <Link to={`/groups/${g.groupId}`} className="text-indigo-700 hover:underline">
                      {g.name}
                    </Link>{' '}
                    {g.isLeader && <Badge color="indigo">{t('people.leader')}</Badge>}
                  </li>
                ))}
              </ul>
            )}
          </Card>
          <CaregiversCard personId={p.id} />
        </div>
        <div className="lg:col-span-2">
          <NotesCard personId={p.id} />
        </div>
      </div>
    </>
  )
}

function InfoCard({ person }: { person: PersonDetail }) {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const canManage = ability.can('manage', 'Person')
  const [editing, setEditing] = useState(false)
  const form = useForm<PersonFormValues>({
    resolver: zodResolver(personSchema),
    values: {
      firstName: person.firstName,
      lastName: person.lastName ?? '',
      phone: person.phone ?? '',
      email: person.email ?? '',
      membershipStatus: person.membershipStatus,
      firstVisitOn: person.firstVisitOn ?? '',
      nickname: person.nickname ?? '',
    },
  })
  const invalidate = [['person', person.id], ['people']]
  const save = useApiMutation(
    (values: PersonFormValues) => api.put(`/api/people/${person.id}`, { ...toPersonInput(values), nickname: values.nickname || null, version: person.version }),
    [...invalidate, ['schedule']],
  )
  const archive = useApiMutation(() => api.delete(`/api/people/${person.id}`), invalidate)
  const restore = useApiMutation(() => api.post(`/api/people/${person.id}/restore`), invalidate)

  if (editing) {
    return (
      <Card title={t('people.editTitle')}>
        <form
          className="space-y-3"
          noValidate
          onSubmit={form.handleSubmit(async (values) => {
            await save.mutateAsync(values)
            setEditing(false)
          })}
        >
          <PersonFields form={form} />
          <Field label={t('people.nickname')}>
            <Input {...form.register('nickname')} placeholder={t('people.nicknameHint')} />
          </Field>
          <ErrorMessage error={save.error} />
          <div className="flex gap-2">
            <Button type="submit" disabled={save.isPending}>
              {t('common.save')}
            </Button>
            <Button variant="secondary" onClick={() => setEditing(false)}>
              {t('common.cancel')}
            </Button>
          </div>
        </form>
      </Card>
    )
  }

  return (
    <Card
      title={t('people.info')}
      actions={canManage && !person.isArchived && <Button variant="ghost" onClick={() => setEditing(true)}>{t('common.edit')}</Button>}
    >
      <dl className="space-y-1 text-sm">
        {person.nickname && (
          <div className="flex justify-between">
            <dt className="text-slate-500">{t('people.nickname')}</dt>
            <dd>{person.nickname}</dd>
          </div>
        )}
        <div className="flex justify-between">
          <dt className="text-slate-500">{t('people.email')}</dt>
          <dd>{person.email ?? '—'}</dd>
        </div>
        <div className="flex justify-between">
          <dt className="text-slate-500">{t('people.phone')}</dt>
          <dd>{person.phone ? <a href={`tel:${person.phone}`} className="text-indigo-700">{person.phone}</a> : "—"}</dd>
        </div>
        <div className="flex justify-between">
          <dt className="text-slate-500">{t('people.firstVisit')}</dt>
          <dd>{formatDate(person.firstVisitOn)}</dd>
        </div>
        <div className="flex justify-between">
          <dt className="text-slate-500">{t('people.listedSince')}</dt>
          <dd>{formatDate(person.createdAt)}</dd>
        </div>
      </dl>
      {ability.can('manage', 'Access') && !person.isArchived && (
        <div className="mt-4">
          <InviteButton person={person} />
        </div>
      )}
      {canManage && (
        <div className="mt-4 border-t border-slate-100 pt-3">
          <ErrorMessage error={archive.error ?? restore.error} />
          {person.isArchived ? (
            <Button variant="secondary" onClick={() => restore.mutate()}>
              {t('people.restore')}
            </Button>
          ) : (
            <Button
              variant="danger"
              onClick={() => confirm(t('people.archiveConfirm', { name: fullName(person) })) && archive.mutate()}
            >
              {t('people.archive')}
            </Button>
          )}
        </div>
      )}
    </Card>
  )
}

function ServicesCard({ person }: { person: PersonDetail }) {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const canManage = ability.can('manage', 'Person') && !person.isArchived
  const serviceTypes = useServiceTypes()
  const [selected, setSelected] = useState('')
  const invalidate = [['person', person.id], ['people'], ['teams'], ['admin-users'], ['me']]
  const assign = useApiMutation((serviceTypeId: string) => api.post(`/api/people/${person.id}/services`, { serviceTypeId }), invalidate)
  const remove = useApiMutation((serviceTypeId: string) => api.delete(`/api/people/${person.id}/services/${serviceTypeId}`), invalidate)
  const available = (serviceTypes.data ?? []).filter((s) => (s.kind !== 'Role' || ability.can('manage', 'Access')) && !person.services.some((ps) => ps.serviceTypeId === s.id))

  return (
    <Card title={t('people.services')}>
      {person.services.length === 0 ? (
        <Empty>{t('people.noServices')}</Empty>
      ) : (
        <ul className="space-y-1 text-sm">
          {person.services.map((s) => (
            <li key={s.serviceTypeId} className="flex items-center justify-between">
              <span>
                <Tag name={s.name} color={s.color} /> <span className="text-xs text-slate-500">{t('people.since', { date: formatDate(s.assignedOn) })}</span>
              </span>
              {canManage && (
                <button type="button" className="text-xs text-rose-600 hover:underline" onClick={() => remove.mutate(s.serviceTypeId)}>
                  {t('people.removeLink')}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      {canManage && available.length > 0 && (
        <div className="mt-3 flex gap-2">
          <Select value={selected} onChange={(e) => setSelected(e.target.value)}>
            <option value="">{t('people.addService')}</option>
            {available.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </Select>
          <Button
            disabled={!selected || assign.isPending}
            onClick={async () => {
              await assign.mutateAsync(selected)
              setSelected('')
            }}
          >
            {t('common.add')}
          </Button>
        </div>
      )}
      <ErrorMessage error={assign.error ?? remove.error} />
    </Card>
  )
}

function CaregiversCard({ personId }: { personId: string }) {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const canManage = ability.can('manage', 'Care')
  const caregivers = useCaregivers(personId)
  const invalidate = [['caregivers', personId], ['person', personId], ['my-people']]
  const assign = useApiMutation((caregiverPersonId: string) => api.post(`/api/people/${personId}/caregivers`, { caregiverPersonId }), invalidate)
  const end = useApiMutation((assignmentId: string) => api.delete(`/api/people/${personId}/caregivers/${assignmentId}`), invalidate)
  const active = (caregivers.data ?? []).filter((c) => !c.endedOn)

  return (
    <Card title={t('people.caregivers')}>
      {active.length === 0 ? (
        <Empty>{t('people.nobody')}</Empty>
      ) : (
        <ul className="space-y-1 text-sm">
          {active.map((c) => (
            <li key={c.id} className="flex items-center justify-between">
              <span>
                {fullName(c.caregiver)} <span className="text-xs text-slate-500">{t('people.since', { date: formatDate(c.assignedOn) })}</span>
              </span>
              {canManage && (
                <button type="button" className="text-xs text-rose-600 hover:underline" onClick={() => end.mutate(c.id)}>
                  {t('people.endLink')}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      {canManage && (
        <div className="mt-3">
          <PersonPicker
            onlyWithAccess
            excludeIds={[personId, ...active.map((c) => c.caregiver.id)]}
            placeholder={t('people.assignCaregiver')}
            onSelect={(p) => assign.mutate(p.id)}
          />
        </div>
      )}
      <ErrorMessage error={assign.error ?? end.error} />
    </Card>
  )
}

function NotesCard({ personId }: { personId: string }) {
  const { t } = useTranslation()
  const notes = useNotes(personId)
  const [text, setText] = useState('')
  const [editingId, setEditingId] = useState<string | null>(null)
  const [editText, setEditText] = useState('')
  const invalidate = [['notes', personId]]
  const create = useApiMutation((value: string) => api.post(`/api/people/${personId}/notes`, { text: value }), invalidate)
  const update = useApiMutation(({ id, value }: { id: string; value: string }) => api.put(`/api/people/${personId}/notes/${id}`, { text: value }), invalidate)
  const remove = useApiMutation((id: string) => api.delete(`/api/people/${personId}/notes/${id}`), invalidate)

  return (
    <Card title={t('people.notes')}>
      <form
        className="mb-4 space-y-2"
        onSubmit={async (e) => {
          e.preventDefault()
          if (!text.trim()) return
          await create.mutateAsync(text)
          setText('')
        }}
      >
        <Textarea rows={3} value={text} onChange={(e) => setText(e.target.value)} placeholder={t('people.newNote')} maxLength={4000} />
        <Button type="submit" disabled={!text.trim() || create.isPending}>
          {t('people.addNote')}
        </Button>
      </form>
      <ErrorMessage error={notes.error ?? create.error ?? update.error ?? remove.error} />
      {notes.isLoading ? (
        <Spinner />
      ) : (notes.data ?? []).length === 0 ? (
        <Empty>{t('people.noNotes')}</Empty>
      ) : (
        <ul className="space-y-3">
          {notes.data!.map((note) => (
            <li key={note.id} className="rounded-lg bg-slate-50 p-3">
              <div className="mb-1 flex items-center justify-between text-xs text-slate-500">
                <span>
                  {fullName(note.author)} · {formatDateTime(note.createdAt)}
                  {note.updatedAt && t('people.edited')}
                </span>
                {note.canEdit && editingId !== note.id && (
                  <span className="space-x-2">
                    <button
                      type="button"
                      className="hover:underline"
                      onClick={() => {
                        setEditingId(note.id)
                        setEditText(note.text)
                      }}
                    >
                      {t('people.editLink')}
                    </button>
                    <button type="button" className="text-rose-600 hover:underline" onClick={() => confirm(t('people.deleteNoteConfirm')) && remove.mutate(note.id)}>
                      {t('people.deleteLink')}
                    </button>
                  </span>
                )}
              </div>
              {editingId === note.id ? (
                <div className="space-y-2">
                  <Textarea rows={3} value={editText} onChange={(e) => setEditText(e.target.value)} maxLength={4000} />
                  <div className="flex gap-2">
                    <Button
                      onClick={async () => {
                        await update.mutateAsync({ id: note.id, value: editText })
                        setEditingId(null)
                      }}
                    >
                      {t('common.save')}
                    </Button>
                    <Button variant="secondary" onClick={() => setEditingId(null)}>
                      {t('common.cancel')}
                    </Button>
                  </div>
                </div>
              ) : (
                <p className="whitespace-pre-wrap text-sm text-slate-800">{note.text}</p>
              )}
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}
