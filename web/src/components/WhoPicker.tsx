import { Check, UserPlus } from 'lucide-react'
import { useMemo, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import type { ElderPerson, ElderWho } from '../api/types'
import { useElderPeople } from '../api/elders'
import { isNobody, nobody, sameWho, whoLabel } from '../lib/elders'
import { fullName, nameWithNickname, rosterName } from '../lib/labels'
import { Button, Input, Modal, cx } from './ui'

const plain = (text: string) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase()

/** Jméno (jména) z „kdo“ podle seznamu lidí pro staršovstvo. */
export function useWhoLabel(full = false) {
  const { t } = useTranslation()
  const people = useElderPeople()
  const byId = useMemo(() => new Map((people.data ?? []).map((p) => [p.id, p])), [people.data])
  return (who: ElderWho) => whoLabel(who, byId, t('elders.everyone'), full ? fullName : rosterName)
}

/**
 * Kdo: starší a vikáři nahoře, ostatní pod nimi, případně „Všichni“ nebo jen napsané jméno (když člověk v appce není).
 * `single` = jeden ze starších, klik rovnou vybere a zavře (Zamyšlení).
 */
export function WhoPicker({ value, onChange, label, single, everyone, full, placeholder, className }: {
  value: ElderWho
  onChange: (who: ElderWho) => void
  label: string
  single?: boolean
  everyone?: boolean
  full?: boolean
  /** Co je na tlačítku, když nikdo není vybraný. */
  placeholder?: string
  className?: string
}) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)
  const text = useWhoLabel(full)(value)
  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        aria-label={text ? `${label}: ${text}` : label}
        className={cx(
          'inline-flex min-h-8 max-w-full items-center gap-1 rounded-md px-2 py-1 text-left text-sm hover:bg-indigo-50',
          text ? 'font-medium text-slate-900' : 'text-slate-400',
          className,
        )}
      >
        {text ? <span className="min-w-0 break-words">{text}</span> : <><UserPlus size={15} className="shrink-0" /> {placeholder ?? t('elders.choose')}</>}
      </button>
      {open && (
        <WhoDialog
          value={value}
          label={label}
          single={single}
          everyone={everyone}
          onClose={(next) => {
            setOpen(false)
            if (!sameWho(next, value)) onChange(next)
          }}
        />
      )}
    </>
  )
}

function WhoDialog({ value, label, single, everyone, onClose }: { value: ElderWho; label: string; single?: boolean; everyone?: boolean; onClose: (who: ElderWho) => void }) {
  const { t } = useTranslation()
  const people = useElderPeople().data ?? []
  const [who, setWho] = useState(value)
  const [search, setSearch] = useState('')

  const words = plain(search).split(/\s+/).filter(Boolean)
  const shown = people.filter(
    (p) =>
      (!single || p.isElder || who.personIds.includes(p.id)) &&
      (!p.isArchived || who.personIds.includes(p.id)) &&
      words.every((w) => plain(nameWithNickname(p)).includes(w)),
  )
  const groups = [
    { title: t('elders.eldersGroup'), items: shown.filter((p) => p.isElder) },
    { title: t('elders.othersGroup'), items: shown.filter((p) => !p.isElder) },
  ].filter((g) => g.items.length > 0)

  const toggle = (person: ElderPerson) => {
    if (single) return onClose({ everyone: false, personIds: [person.id], text: null })
    const has = who.personIds.includes(person.id)
    // Samotné jméno (třeba ze sheetu) vybraný člověk nahradí.
    const text = who.personIds.length === 0 ? null : who.text
    setWho({ text, everyone: false, personIds: has ? who.personIds.filter((id) => id !== person.id) : [...who.personIds, person.id] })
    setSearch('')
  }

  return (
    <Modal
      title={label}
      onClose={() => onClose(who)}
      footer={
        <>
          {!isNobody(who) && <Button variant="ghost" onClick={() => (single ? onClose(nobody) : setWho(nobody))}>{t('elders.clear')}</Button>}
          <Button onClick={() => onClose(who)}>{t('elders.doneButton')}</Button>
        </>
      }
    >
      <div className="space-y-3">
        {!single && <Input autoFocus value={search} onChange={(e) => setSearch(e.target.value)} placeholder={t('elders.searchPerson')} aria-label={t('elders.searchPerson')} />}
        {who.text && (
          <p className="flex items-center justify-between gap-2 rounded-lg bg-amber-50 px-3 py-2 text-sm">
            <span>{t('elders.onlyName', { name: who.text })}</span>
            <button type="button" className="text-xs font-medium text-rose-700 hover:underline" onClick={() => setWho({ ...who, text: null })}>
              {t('elders.remove')}
            </button>
          </p>
        )}
        {everyone && !search && <Choice on={who.everyone} onClick={() => setWho(who.everyone ? nobody : { everyone: true, personIds: [], text: null })}>{t('elders.everyone')}</Choice>}
        {groups.map((group) => (
          <section key={group.title}>
            <h3 className="mb-1 text-[11px] font-semibold tracking-wide text-slate-500 uppercase">{group.title}</h3>
            <div className="space-y-1">
              {group.items.map((p) => (
                <Choice key={p.id} on={who.personIds.includes(p.id)} onClick={() => toggle(p)}>
                  {nameWithNickname(p)}
                </Choice>
              ))}
            </div>
          </section>
        ))}
        {single && groups.length === 0 && <p className="text-sm text-slate-500">{t('elders.noElders')}</p>}
        {!single && search.trim() && (
          <Button
            variant="secondary"
            onClick={() => {
              setWho({ ...who, everyone: false, text: search.trim().slice(0, 200) })
              setSearch('')
            }}
          >
            {t('elders.useName', { name: search.trim() })}
          </Button>
        )}
      </div>
    </Modal>
  )
}

const Choice = ({ on, onClick, children }: { on: boolean; onClick: () => void; children: ReactNode }) => (
  <button
    type="button"
    aria-pressed={on}
    onClick={onClick}
    className={cx('flex w-full items-center justify-between rounded-lg px-3 py-2 text-left text-sm', on ? 'bg-indigo-600 font-medium text-white' : 'bg-slate-50 hover:bg-indigo-50')}
  >
    {children}
    {on && <Check size={16} />}
  </button>
)
