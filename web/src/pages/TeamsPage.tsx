import { ChevronDown, Pencil, Plus, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useTeams } from '../api/hooks'
import type { PersonRef, Team } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { PeopleTabs } from '../components/PeopleTabs'
import { PersonPicker } from '../components/PersonPicker'
import { TagForm } from '../components/TagForm'
import { Button, ErrorMessage, PageHeader, Spinner, cx } from '../components/ui'
import { fullName } from '../lib/labels'
import { paletteFor } from '../lib/palette'
import { builtInRoles, tagComesFromRole, tagGivesRole } from '../lib/roles'

/** Skupina role má jako kód štítek, ze kterého role plyne, jinak název role. */
const roleOrder: string[] = builtInRoles.map((r) => r.tag ?? r.role)

/** „Role a štítky“: role a štítky. Klik rozbalí lidi. Přidat nebo odebrat jde jen v režimu úprav, ať se někdo neodebere omylem. */
export function TeamsPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const teams = useTeams()
  const [open, setOpen] = useState<string | null>(null)
  const [adding, setAdding] = useState(false)
  const [editing, setEditing] = useState(false)
  const canAddTag = ability.can('manage', 'ServiceType')
  const canEdit = canAddTag || ability.can('manage', 'Person')
  const all = teams.data ?? []
  // Role stejně a ve stejném pořadí jako v „Co kdo smí“; Hudebník, Starší a Vikář jsou role, i když jsou uložené jako štítky.
  const order = (team: Team) => (roleOrder.includes(team.code) ? roleOrder.indexOf(team.code) : roleOrder.length)
  const sections = [
    { title: t('teams.Role'), items: all.filter(tagGivesRole).sort((a, b) => order(a) - order(b)) },
    { title: t('admin.tabServices'), items: all.filter((team) => !tagGivesRole(team)) },
  ].filter((s) => s.items.length > 0)

  return (
    <RequireAbility allowed={ability.can('read', 'Team')}>
      <PageHeader
        title={t('people.title')}
        subtitle={t('teams.subtitle')}
        actions={
          canEdit && (
            <>
              {editing && canAddTag && (
                <Button variant="secondary" onClick={() => setAdding(true)}>
                  <Plus size={16} /> {t('tags.newTag')}
                </Button>
              )}
              <Button variant={editing ? 'primary' : 'secondary'} onClick={() => setEditing(!editing)}>
                <Pencil size={16} /> {t(editing ? 'schedule.editOff' : 'schedule.editOn')}
              </Button>
            </>
          )
        }
      />
      <PeopleTabs />
      {teams.isLoading && <Spinner />}
      <ErrorMessage error={teams.error} />
      <div className="grid items-start gap-6 lg:grid-cols-2">
        {sections.map((section) => (
          <section key={section.title}>
            <h2 className="mb-2 text-xs font-semibold tracking-wide text-slate-500 uppercase">{section.title}</h2>
            <div className="space-y-2">
              {section.items.map((team) => (
                <TeamRow key={team.code} team={team} editing={editing} open={open === team.code} onToggle={() => setOpen(open === team.code ? null : team.code)} />
              ))}
            </div>
          </section>
        ))}
      </div>
      {adding && (
        <TagForm
          onClose={(created) => {
            setAdding(false)
            if (created) setOpen(created.code)
          }}
        />
      )}
    </RequireAbility>
  )
}

function TeamRow({ team, editing, open, onToggle }: { team: Team; editing: boolean; open: boolean; onToggle: () => void }) {
  const { t } = useTranslation()
  const ability = useAppAbility()
  // Starší, vikář a vlastní role dávají práva, proto je určuje jen správce.
  const canManage = editing && team.id !== null && ability.can('manage', 'Person') && (!tagComesFromRole(team) || ability.can('manage', 'Access'))
  const invalidate = [['teams'], ['people'], ['person'], ['service-types'], ['admin-users'], ['me']]
  const add = useApiMutation((personId: string) => api.post(`/api/people/${personId}/services`, { serviceTypeId: team.id }), invalidate)
  const remove = useApiMutation((personId: string) => api.delete(`/api/people/${personId}/services/${team.id}`), invalidate)
  const colors = paletteFor(team.color)

  const removePerson = (person: PersonRef) =>
    confirm(t(tagGivesRole(team) ? 'teams.removeRoleConfirm' : 'teams.removeConfirm', { name: fullName(person), team: team.name })) && remove.mutate(person.id)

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
              {tagGivesRole(team) && <p className="text-xs text-slate-500">{t('teams.roleNote')}</p>}
            </>
          )}
          {team.id === null && ability.can('manage', 'Access') && (
            <p className="text-xs text-slate-500">
              {t(`teams.auto.${team.code}`)}{' '}
              {(team.code === 'Clen' || team.code === 'Admin') && (
                <Link to="/admin" className="text-indigo-700 hover:underline">
                  {t('nav.access')}
                </Link>
              )}
            </p>
          )}
          <ErrorMessage error={add.error ?? remove.error} />
        </div>
      )}
    </div>
  )
}
