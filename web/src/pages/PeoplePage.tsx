import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useGroups, usePeople, useServiceTypes } from '../api/hooks'
import type { PersonDetail, PersonFilter } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { Badge, Button, Card, Empty, ErrorMessage, Field, Input, PageHeader, Select, Spinner } from '../components/ui'
import { formatDate, membershipLabel } from '../lib/labels'
import { personSchema, toPersonInput, type PersonFormValues } from '../lib/personForm'

export function PeoplePage() {
  const ability = useAppAbility()
  const canSeeDetails = ability.can('readDetails', 'Person')
  const canManage = ability.can('manage', 'Person')
  const [filter, setFilter] = useState<PersonFilter>({ page: 1, pageSize: 50 })
  const [showCreate, setShowCreate] = useState(false)
  const people = usePeople(filter)
  const serviceTypes = useServiceTypes()
  const groups = useGroups()

  const update = (patch: Partial<PersonFilter>) => setFilter((f) => ({ ...f, ...patch, page: 1 }))

  return (
    <>
      <PageHeader
        title="Lidé"
        subtitle={people.data ? `${people.data.totalCount} lidí` : undefined}
        actions={canManage && <Button onClick={() => setShowCreate((v) => !v)}>{showCreate ? 'Zavřít' : 'Přidat člověka'}</Button>}
      />

      {showCreate && <CreatePersonForm onDone={() => setShowCreate(false)} />}

      <Card className="mb-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Input placeholder="Hledat jméno…" value={filter.search ?? ''} onChange={(e) => update({ search: e.target.value })} />
          <Select value={filter.membership ?? ''} onChange={(e) => update({ membership: e.target.value as PersonFilter['membership'] })}>
            <option value="">Člen i nečlen</option>
            <option value="Member">Členové</option>
            <option value="NonMember">Nečlenové</option>
          </Select>
          <Select value={filter.serviceTypeId ?? ''} onChange={(e) => update({ serviceTypeId: e.target.value || undefined })}>
            <option value="">Jakákoliv služba</option>
            {serviceTypes.data?.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </Select>
          {/* Pokročilé filtry jen pro vedoucí a adminy – server je ostatním stejně odmítne. */}
          {canSeeDetails && (
            <Select value={filter.groupId ?? ''} onChange={(e) => update({ groupId: e.target.value || undefined })}>
              <option value="">Jakákoliv skupinka</option>
              {groups.data?.map((g) => (
                <option key={g.id} value={g.id}>
                  {g.name}
                </option>
              ))}
            </Select>
          )}
          {canSeeDetails && (
            <Field label="Noví od">
              <Input type="date" value={filter.firstVisitFrom ?? ''} onChange={(e) => update({ firstVisitFrom: e.target.value || undefined })} />
            </Field>
          )}
          {canSeeDetails && (
            <Field label="Přístup do aplikace">
              <Select
                value={filter.hasAccess === undefined || filter.hasAccess === '' ? '' : String(filter.hasAccess)}
                onChange={(e) => update({ hasAccess: e.target.value === '' ? undefined : e.target.value === 'true' })}
              >
                <option value="">Všichni</option>
                <option value="true">Má přístup</option>
                <option value="false">Nemá přístup</option>
              </Select>
            </Field>
          )}
          {canManage && (
            <label className="flex items-center gap-2 self-end text-sm text-slate-700">
              <input type="checkbox" checked={filter.includeArchived ?? false} onChange={(e) => update({ includeArchived: e.target.checked })} />
              Včetně odebraných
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
          <Empty>Nikdo neodpovídá filtru.</Empty>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="text-xs uppercase text-slate-500">
                <tr>
                  <th className="py-2">Jméno</th>
                  <th>Štítek</th>
                  <th>Služby</th>
                  {canSeeDetails && <th>E-mail</th>}
                  {canSeeDetails && <th>První návštěva</th>}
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
                      {person.isArchived && <span className="ml-2 text-xs text-slate-500">(odebraný)</span>}
                    </td>
                    <td>
                      <Badge color={person.membershipStatus === 'Member' ? 'green' : 'gray'}>{membershipLabel[person.membershipStatus]}</Badge>
                    </td>
                    <td className="space-x-1">
                      {person.services.map((s) => (
                        <Badge key={s.id} color="indigo">
                          {s.name}
                        </Badge>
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
              Předchozí
            </Button>
            <span>
              {people.data.page} / {people.data.totalPages}
            </span>
            <Button
              variant="secondary"
              disabled={people.data.page >= people.data.totalPages}
              onClick={() => setFilter((f) => ({ ...f, page: (f.page ?? 1) + 1 }))}
            >
              Další
            </Button>
          </div>
        )}
      </Card>
    </>
  )
}




function CreatePersonForm({ onDone }: { onDone: () => void }) {
  const navigate = useNavigate()
  const form = useForm<PersonFormValues>({
    resolver: zodResolver(personSchema),
    defaultValues: { firstName: '', lastName: '', email: '', phone: '', membershipStatus: 'NonMember', firstVisitOn: '' },
  })
  const create = useApiMutation((values: PersonFormValues) => api.post<PersonDetail>('/api/people', toPersonInput(values)), [['people']])

  const onSubmit = form.handleSubmit(async (values) => {
    const person = await create.mutateAsync(values)
    onDone()
    navigate(`/people/${person.id}`)
  })

  return (
    <Card title="Nový člověk" className="mb-4">
      <form onSubmit={onSubmit} className="grid gap-3 sm:grid-cols-2" noValidate>
        <PersonFields form={form} />
        <div className="sm:col-span-2">
          <ErrorMessage error={create.error} />
        </div>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={create.isPending}>
            Uložit
          </Button>
        </div>
      </form>
    </Card>
  )
}

export function PersonFields({ form }: { form: ReturnType<typeof useForm<PersonFormValues>> }) {
  const errors = form.formState.errors
  return (
    <>
      <Field label="Jméno" error={errors.firstName?.message}>
        <Input {...form.register('firstName')} />
      </Field>
      <Field label="Příjmení" error={errors.lastName?.message}>
        <Input {...form.register('lastName')} />
      </Field>
      <Field label="E-mail (nutný pro přístup do aplikace)" error={errors.email?.message}>
        <Input type="email" {...form.register('email')} />
      </Field>
      <Field label="Telefon" error={errors.phone?.message}>
        <Input type="tel" {...form.register('phone')} />
      </Field>
      <Field label="Štítek">
        <Select {...form.register('membershipStatus')}>
          <option value="NonMember">Nečlen</option>
          <option value="Member">Člen</option>
        </Select>
      </Field>
      <Field label="První návštěva">
        <Input type="date" {...form.register('firstVisitOn')} />
      </Field>
    </>
  )
}
