import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useGroups, usePeople, useServiceTypes } from '../api/hooks'
import type { PersonDetail, PersonFilter } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { PeopleTabs } from '../components/PeopleTabs'
import { Tag } from '../components/Tag'
import { Badge, Button, Card, Empty, ErrorMessage, Field, Input, PageHeader, Select, Spinner } from '../components/ui'
import { formatDate, membershipLabel } from '../lib/labels'
import { personSchema, toPersonInput, type PersonFormValues } from '../lib/personForm'

export function PeoplePage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const canSeeDetails = ability.can('readDetails', 'Person')
  const canManage = ability.can('manage', 'Person')
  const [filter, setFilter] = useState<PersonFilter>({ page: 1, pageSize: 50 })
  const [showCreate, setShowCreate] = useState(false)
  const people = usePeople(filter)
  const serviceTypes = useServiceTypes()
  const canSeeGroups = ability.can('read', 'Group')
  const groups = useGroups({}, canSeeGroups)

  const update = (patch: Partial<PersonFilter>) => setFilter((f) => ({ ...f, ...patch, page: 1 }))

  return (
    <>
      <PageHeader
        title={t('people.title')}
        subtitle={people.data ? t('people.count', { count: people.data.totalCount }) : undefined}
        actions={canManage && <Button onClick={() => setShowCreate((v) => !v)}>{showCreate ? t('common.close') : t('people.add')}</Button>}
      />

      <PeopleTabs />

      {showCreate && <CreatePersonForm onDone={() => setShowCreate(false)} />}

      <Card className="mb-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Input placeholder={t('people.search')} value={filter.search ?? ''} onChange={(e) => update({ search: e.target.value })} />
          <Select value={filter.membership ?? ''} onChange={(e) => update({ membership: e.target.value as PersonFilter['membership'] })}>
            <option value="">{t('people.anyMembership')}</option>
            <option value="Member">{t('people.members')}</option>
            <option value="NonMember">{t('people.nonMembers')}</option>
          </Select>
          <Select value={filter.serviceTypeId ?? ''} onChange={(e) => update({ serviceTypeId: e.target.value || undefined })}>
            <option value="">{t('people.anyService')}</option>
            {serviceTypes.data?.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </Select>
          {/* Pokročilé filtry jen pro vedoucí a adminy – server je ostatním stejně odmítne. */}
          {canSeeDetails && canSeeGroups && (
            <Select value={filter.groupId ?? ''} onChange={(e) => update({ groupId: e.target.value || undefined })}>
              <option value="">{t('people.anyGroup')}</option>
              {groups.data?.map((g) => (
                <option key={g.id} value={g.id}>
                  {g.name}
                </option>
              ))}
            </Select>
          )}
          {canSeeDetails && (
            <Field label={t('people.newSince')}>
              <Input type="date" value={filter.firstVisitFrom ?? ''} onChange={(e) => update({ firstVisitFrom: e.target.value || undefined })} />
            </Field>
          )}
          {canSeeDetails && (
            <Field label={t('people.access')}>
              <Select
                value={filter.hasAccess === undefined || filter.hasAccess === '' ? '' : String(filter.hasAccess)}
                onChange={(e) => update({ hasAccess: e.target.value === '' ? undefined : e.target.value === 'true' })}
              >
                <option value="">{t('people.all')}</option>
                <option value="true">{t('people.hasAccess')}</option>
                <option value="false">{t('people.noAccess')}</option>
              </Select>
            </Field>
          )}
          {canManage && (
            <label className="flex items-center gap-2 self-end text-sm text-slate-700">
              <input type="checkbox" checked={filter.includeArchived ?? false} onChange={(e) => update({ includeArchived: e.target.checked })} />
              {t('people.includeArchived')}
            </label>
          )}
        </div>
      </Card>

      <Card>
        {people.isLoading ? (
          <Spinner />
        ) : people.error ? (
          <ErrorMessage error={people.error} />
        ) : people.data!.items.length === 0 ? (
          <Empty>{t('people.noMatch')}</Empty>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="text-xs uppercase text-slate-500">
                <tr>
                  <th className="py-2">{t('people.name')}</th>
                  <th>{t('people.label')}</th>
                  <th>{t('people.services')}</th>
                  {canSeeDetails && <th>{t('people.email')}</th>}
                  {canSeeDetails && <th>{t('people.firstVisit')}</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {people.data!.items.map((person) => (
                  <tr key={person.id} className={person.isArchived ? 'opacity-50' : undefined}>
                    <td className="py-2 font-medium">
                      {canSeeDetails ? (
                        <Link to={`/people/${person.id}`} className="text-indigo-700 hover:underline">
                          {person.lastName} {person.firstName}
                        </Link>
                      ) : (
                        `${person.lastName} ${person.firstName}`
                      )}
                      {person.nickname && <span className="font-normal text-slate-500"> ({person.nickname})</span>}
                      {person.isArchived && <span className="ml-2 text-xs text-slate-500">{t('people.archived')}</span>}
                    </td>
                    <td>
                      <Badge color={person.membershipStatus === 'Member' ? 'green' : 'gray'}>{membershipLabel[person.membershipStatus]}</Badge>
                    </td>
                    <td className="space-x-1">
                      {person.services.map((s) => (
                        <Tag key={s.id} name={s.name} color={s.color} />
                      ))}
                    </td>
                    {canSeeDetails && <td className="text-slate-600">{person.email ?? '—'}</td>}
                    {canSeeDetails && <td className="text-slate-600">{formatDate(person.firstVisitOn)}</td>}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {people.data && people.data.totalPages > 1 && (
          <div className="mt-4 flex items-center justify-end gap-2 text-sm">
            <Button variant="secondary" disabled={filter.page === 1} onClick={() => setFilter((f) => ({ ...f, page: (f.page ?? 1) - 1 }))}>
              {t('people.previous')}
            </Button>
            <span>
              {people.data.page} / {people.data.totalPages}
            </span>
            <Button
              variant="secondary"
              disabled={people.data.page >= people.data.totalPages}
              onClick={() => setFilter((f) => ({ ...f, page: (f.page ?? 1) + 1 }))}
            >
              {t('people.next')}
            </Button>
          </div>
        )}
      </Card>
    </>
  )
}




function CreatePersonForm({ onDone }: { onDone: () => void }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const form = useForm<PersonFormValues>({
    resolver: zodResolver(personSchema),
    defaultValues: { firstName: '', lastName: '', email: '', phone: '', membershipStatus: 'Member', firstVisitOn: '' },
  })
  const create = useApiMutation((values: PersonFormValues) => api.post<PersonDetail>('/api/people', toPersonInput(values)), [['people']])

  const onSubmit = form.handleSubmit(async (values) => {
    const person = await create.mutateAsync(values)
    onDone()
    navigate(`/people/${person.id}`)
  })

  return (
    <Card title={t('people.newPerson')} className="mb-4">
      <form onSubmit={onSubmit} className="grid gap-3 sm:grid-cols-2" noValidate>
        <PersonFields form={form} />
        <div className="sm:col-span-2">
          <ErrorMessage error={create.error} />
        </div>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={create.isPending}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Card>
  )
}

export function PersonFields({ form }: { form: ReturnType<typeof useForm<PersonFormValues>> }) {
  const { t } = useTranslation()
  const errors = form.formState.errors
  return (
    <>
      <Field label={t('fields.firstName')} error={errors.firstName?.message}>
        <Input {...form.register('firstName')} />
      </Field>
      <Field label={t('fields.lastName')} error={errors.lastName?.message}>
        <Input {...form.register('lastName')} />
      </Field>
      <Field label={t('people.emailHint')} error={errors.email?.message}>
        <Input type="email" {...form.register('email')} />
      </Field>
      <Field label={t('people.phone')} error={errors.phone?.message}>
        <Input type="tel" {...form.register('phone')} />
      </Field>
      <Field label={t('people.label')}>
        <Select {...form.register('membershipStatus')}>
          <option value="Member">{membershipLabel.Member}</option>
          <option value="NonMember">{membershipLabel.NonMember}</option>
        </Select>
      </Field>
      <Field label={t('people.firstVisit')}>
        <Input type="date" {...form.register('firstVisitOn')} />
      </Field>
    </>
  )
}
