import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, usePerson } from '../api/hooks'
import type { PersonDetail } from '../api/types'
import { personSchema, toPersonInput, type PersonFormValues } from '../lib/personForm'
import { PersonFields } from '../pages/PeoplePage'
import { Button, ErrorMessage, Field, Input, Modal, Spinner } from './ui'

/** Úprava údajů člověka – v jeho detailu i v okně v Lidé a oprávnění. */
export function PersonEditForm({ person, onDone }: { person: PersonDetail; onDone: () => void }) {
  const { t } = useTranslation()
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
  const save = useApiMutation(
    (values: PersonFormValues) => api.put(`/api/people/${person.id}`, { ...toPersonInput(values), nickname: values.nickname || null, version: person.version }),
    [['person', person.id], ['people'], ['schedule'], ['admin-users']],
  )

  return (
    <form
      className="space-y-3"
      noValidate
      onSubmit={form.handleSubmit(async (values) => {
        await save.mutateAsync(values)
        onDone()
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
        <Button variant="secondary" onClick={onDone}>
          {t('common.cancel')}
        </Button>
      </div>
    </form>
  )
}

/** Totéž v okně, když je po ruce jen id člověka. */
export function PersonEditModal({ personId, onClose }: { personId: string; onClose: () => void }) {
  const { t } = useTranslation()
  const person = usePerson(personId)
  return (
    <Modal title={t('people.editTitle')} onClose={onClose}>
      {person.error ? <ErrorMessage error={person.error} /> : person.data ? <PersonEditForm person={person.data} onDone={onClose} /> : <Spinner />}
    </Modal>
  )
}
