import { ChevronDown, Plus, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, useTeams } from '../api/hooks'
import type { PersonRef, Team } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { PersonPicker } from '../components/PersonPicker'
import { TagForm } from '../components/TagForm'
import { Button, ErrorMessage, PageHeader, Spinner, cx } from '../components/ui'
import { fullName } from '../lib/labels'
import { paletteFor } from '../lib/palette'

/** Skupiny, ze kterých plyne role (viz Roles.ServiceCodeOf na serveru). */
const givesRole = (team: Team) => team.kind === 'Role' || ['starsi', 'hudebnik'].includes(team.code)

/** „Kdo je kdo“: starší, vedoucí a služby. Klik rozbalí lidi, správce tu může někoho přidat nebo odebrat. */
export function TeamsPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const teams = useTeams()
  const [open, setOpen] = useState<string | null>(null)
  const [adding, setAdding] = useState(false)
  const kinds = (['Leadership', 'Service', 'Role'] as const).filter((kind) => teams.data?.some((team) => team.kind === kind))

  return (
    <RequireAbility allowed={ability.can('read', 'Team')}>
      <PageHeader
        title={t('teams.title')} subtitle={t('teams.subtitle')}
        actions={
          ability.can('manage', 'ServiceType') && (
            <Button onClick={() => setAdding(true)}>
              <Plus size={16} /> {t('tags.newTag')}
            </Button>
          )
        }
      />
      {teams.isLoading && <Spinner />}
      <ErrorMessage error={teams.error} />
      <div className="grid items-start gap-6 lg:grid-cols-2">
        {kinds.map((kind) => (
          <section key={kind}>
            <h2 className="mb-2 text-xs font-semibold tracking-wide text-slate-500 uppercase">{t(`teams.${kind}`)}</h2>
            <div className="space-y-2">
              {teams.data
                ?.filter((team) => team.kind === kind)
                .map((team) => <TeamRow key={team.id} team={team} open={open === team.id} onToggle={() => setOpen(open === team.id ? null : team.id)} />)}
            </div>
          </section>
        ))}
      </div>
      {adding && (
        <TagForm
          onClose={(created) => {
            setAdding(false)
            if (created) setOpen(created.id)
          }}
        />
      )}
    </RequireAbility>
  )
}

function TeamRow({ team, open, onToggle }: { team: Team; open: boolean; onToggle: () => void }) {
  const { t } = useTranslation()
  const ability = useAppAbility()
  // Starší a vlastní role dávají práva, proto je určuje jen správce.
  const canManage = ability.can('manage', 'Person') && ((team.code !== 'starsi' && team.kind !== 'Role') || ability.can('manage', 'Access'))
  const invalidate = [['teams'], ['people'], ['person'], ['service-types'], ['admin-users'], ['me']]
  const add = useApiMutation((personId: string) => api.post(`/api/people/${personId}/services`, { serviceTypeId: team.id }), invalidate)
  const remove = useApiMutation((personId: string) => api.delete(`/api/people/${personId}/services/${team.id}`), invalidate)
  const colors = paletteFor(team.color)

  const removePerson = (person: PersonRef) =>
    confirm(t(givesRole(team) ? 'teams.removeRoleConfirm' : 'teams.removeConfirm', { name: fullName(person), team: team.name })) && remove.mutate(person.id)

  return (
    <div className="rounded-2xl border border-slate-200 bg-white shadow-sm">
      <button type="button" onClick={onToggle} aria-expanded={open} className="flex w-full items-center gap-3 rounded-2xl px-4 py-2.5 text-left hover:bg-slate-50">
        <span className={cx('h-3 w-3 shrink-0 rounded-full', colors.dot)} />
        <span className="flex-1 font-medium">{team.name}</span>
        <span className={cx('min-w-7 rounded-full px-2 py-0.5 text-center text-xs font-semibold', colors.chip)}>{team.people.length}</span>
        <ChevronDown size={17} className={cx('text-slate-400 transition', open && 'rotate-180')} />
      </button>
      {open && (
        <div className="space-y-3 border-t border-slate-100 px-4 py-3">
          {team.people.length === 0 ? (
            <p className="text-sm text-slate-500">{t('teams.nobody')}</p>
          ) : (
            <ul className="flex flex-wrap gap-1.5">
              {team.people.map((person) => (
                <li key={person.id} className={cx('inline-flex items-center gap-1 rounded-full py-1 pl-3 text-sm', canManage ? 'pr-1' : 'pr-3', colors.chip)}>
                  {fullName(person)}
                  {canManage && (
                    <button
                      type="button"
                      disabled={remove.isPending}
                      onClick={() => removePerson(person)}
                      className="rounded-full p-1 opacity-60 hover:bg-white/60 hover:opacity-100"
                      aria-label={t('teams.remove', { name: fullName(person) })}
                    >
                      <X size={14} />
                    </button>
                  )}
                </li>
              ))}
            </ul>
          )}
          {canManage && (
            <>
              <PersonPicker excludeIds={team.people.map((p) => p.id)} onSelect={(person) => add.mutate(person.id)} placeholder={t('teams.add')} />
              {givesRole(team) && <p className="text-xs text-slate-500">{t('teams.roleNote')}</p>}
            </>
          )}
          <ErrorMessage error={add.error ?? remove.error} />
        </div>
      )}
    </div>
  )
}
