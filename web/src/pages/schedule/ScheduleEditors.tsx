import { AlertTriangle, Check, Search, Trash2, X } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { useApiMutation, useScheduleCandidates } from '../../api/hooks'
import type { Schedule, ScheduleColumn, ScheduleDay } from '../../api/types'
import { useAppAbility } from '../../auth/authContext'
import { Avatar, Button, ErrorMessage, Field, Input, Modal, Spinner, Textarea, cx } from '../../components/ui'
import { formatLongDate, fullName } from '../../lib/labels'
import { paletteFor } from '../../lib/palette'

const normalize = (value: string) =>
  value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()

/**
 * Editor buňky: lidé (nejdřív ti, kdo mají službu sloupce) + text. Upozorní, když člověk ten den
 * nemůže nebo už slouží jinde – rozhodnutí ale nechá na plánovači.
 */
export function CellEditor({ schedule, day, column, onClose }: { schedule: Schedule; day: ScheduleDay; column: ScheduleColumn; onClose: () => void }) {
  const { t } = useTranslation()
  const cell = day.cells.find((c) => c.columnId === column.id)
  const [people, setPeople] = useState<string[]>(cell?.people.map((p) => p.id) ?? [])
  const [text, setText] = useState(cell?.text ?? '')
  const [search, setSearch] = useState('')
  const candidates = useScheduleCandidates(column.kind === 'People')
  const save = useApiMutation(
    () => api.put('/api/schedule/cells', { date: day.date, columnId: column.id, personIds: people, text: text.trim() || null }),
    [['schedule'], ['my-schedule']],
  )

  const unavailable = useMemo(
    () => new Map(schedule.unavailability.filter((u) => u.date === day.date).map((u) => [u.personId, u.note])),
    [schedule, day],
  )
  const busyElsewhere = useMemo(() => {
    const map = new Map<string, string>()
    for (const other of day.cells) {
      if (other.columnId === column.id) continue
      const name = schedule.columns.find((c) => c.id === other.columnId)?.name
      for (const p of other.people) if (name) map.set(p.id, name)
    }
    return map
  }, [schedule, day, column])

  const byId = useMemo(() => new Map((candidates.data ?? []).map((c) => [c.id, c])), [candidates.data])
  const declined = new Set(cell?.people.filter((p) => p.declined).map((p) => p.id))

  const filtered = useMemo(() => {
    const term = normalize(search.trim())
    const list = (candidates.data ?? []).filter((c) => !term || normalize(fullName(c)).includes(term))
    const withService = column.serviceTypeId ? list.filter((c) => c.serviceTypeIds.includes(column.serviceTypeId!)) : []
    const others = list.filter((c) => !withService.includes(c))
    return { withService, others }
  }, [candidates.data, search, column])

  const toggle = (id: string) => setPeople((current) => (current.includes(id) ? current.filter((p) => p !== id) : [...current, id]))

  const submit = async () => {
    await save.mutateAsync(undefined)
    onClose()
  }

  const renderCandidate = (c: { id: string; firstName: string; lastName: string }) => {
    const chosen = people.includes(c.id)
    const away = unavailable.has(c.id)
    const elsewhere = busyElsewhere.get(c.id)
    return (
      <li key={c.id}>
        <button
          type="button"
          onClick={() => toggle(c.id)}
          className={cx('flex w-full items-center gap-3 rounded-xl px-2 py-1.5 text-left hover:bg-slate-50', chosen && 'bg-indigo-50 hover:bg-indigo-50')}
        >
          <Avatar firstName={c.firstName} lastName={c.lastName} size="sm" />
          <span className="min-w-0 flex-1">
            <span className="block truncate text-sm font-medium">{fullName(c)}</span>
            {away && (
              <span className="flex items-center gap-1 text-xs text-amber-700">
                <AlertTriangle size={12} /> {t('editor.unavailable')}
                {unavailable.get(c.id) ? ` – ${unavailable.get(c.id)}` : ''}
              </span>
            )}
            {!away && elsewhere && <span className="block text-xs text-slate-500">{t('editor.alsoServes', { column: elsewhere })}</span>}
          </span>
          {chosen && <Check size={18} className="text-indigo-600" />}
        </button>
      </li>
    )
  }

  return (
    <Modal
      title={
        <span className="flex items-center gap-2">
          <span className={cx('h-3 w-3 rounded-full', paletteFor(column.color).dot)} />
          <span>
            {column.name}
            <span className="block text-sm font-normal text-slate-500 first-letter:uppercase">{formatLongDate(day.date)}</span>
          </span>
        </span>
      }
      onClose={onClose}
      footer={
        <>
          {(people.length > 0 || text) && (
            <Button
              variant="ghost"
              className="mr-auto text-rose-700 hover:bg-rose-50"
              onClick={() => {
                setPeople([])
                setText('')
              }}
            >
              <Trash2 size={16} /> {t('editor.clear')}
            </Button>
          )}
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button onClick={submit} disabled={save.isPending}>
            {t('common.save')}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        {column.kind === 'People' && (
          <>
            <div className="flex min-h-9 flex-wrap gap-1.5">
              {people.length === 0 && <span className="text-sm text-slate-400">{t('editor.nobody')}</span>}
              {people.map((id) => {
                const person = byId.get(id) ?? cell?.people.find((p) => p.id === id)
                if (!person) return null
                return (
                  <span
                    key={id}
                    className={cx(
                      'inline-flex items-center gap-1 rounded-full py-1 pr-1 pl-2.5 text-sm font-medium',
                      declined.has(id) ? 'bg-rose-100 text-rose-800 line-through' : paletteFor(column.color).chip,
                    )}
                  >
                    {fullName(person)}
                    <button type="button" onClick={() => toggle(id)} className="rounded-full p-0.5 hover:bg-black/10" aria-label={t('common.remove')}>
                      <X size={14} />
                    </button>
                  </span>
                )
              })}
            </div>
            <div className="relative">
              <Search size={16} className="absolute top-2.5 left-3 text-slate-400" />
              <Input autoFocus value={search} onChange={(e) => setSearch(e.target.value)} placeholder={t('editor.search')} className="pl-9" />
            </div>
            {candidates.isLoading && <Spinner />}
            <div className="max-h-72 space-y-3 overflow-y-auto">
              {filtered.withService.length > 0 && (
                <div>
                  <p className="px-2 pb-1 text-xs font-semibold text-slate-500">{t('editor.withService', { service: column.serviceTypeName })}</p>
                  <ul>{filtered.withService.map(renderCandidate)}</ul>
                </div>
              )}
              {filtered.others.length > 0 && (
                <div>
                  {filtered.withService.length > 0 && <p className="px-2 pb-1 text-xs font-semibold text-slate-500">{t('editor.others')}</p>}
                  <ul>{filtered.others.map(renderCandidate)}</ul>
                </div>
              )}
            </div>
          </>
        )}
        <Field label={column.kind === 'People' ? t('editor.noteLabel') : t('editor.textLabel')}>
          {column.kind === 'People' ? (
            <Input value={text} onChange={(e) => setText(e.target.value)} placeholder={t('editor.notePlaceholder')} />
          ) : (
            <Textarea rows={4} autoFocus value={text} onChange={(e) => setText(e.target.value)} placeholder={column.hint ?? ''} />
          )}
        </Field>
        <ErrorMessage error={save.error} />
      </div>
    </Modal>
  )
}

/** Písně dne jsou zapsané v Písních a rozpis je jen ukazuje – místo úpravy tam člověka pošle. */
export function SongCellInfo({ day, column, onClose }: { day: ScheduleDay; column: ScheduleColumn; onClose: () => void }) {
  const { t } = useTranslation()
  const canEditSongs = useAppAbility().can('edit', 'Song')
  const text = day.cells.find((c) => c.columnId === column.id)?.text
  return (
    <Modal
      title={
        <span>
          {column.name}
          <span className="block text-sm font-normal text-slate-500 first-letter:uppercase">{formatLongDate(day.date)}</span>
        </span>
      }
      onClose={onClose}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          {canEditSongs && (
            <Link to={`/songs?tab=record&date=${day.date}`}>
              <Button>{t('editor.editSongs')}</Button>
            </Link>
          )}
        </>
      }
    >
      <p className="font-medium">{text ?? '–'}</p>
      <p className="mt-2 text-sm text-slate-500">{t('editor.fromSongs')}</p>
    </Modal>
  )
}

export function DayEditor({ day, onClose }: { day: ScheduleDay; onClose: () => void }) {
  const { t } = useTranslation()
  const [title, setTitle] = useState(day.title ?? '')
  const [note, setNote] = useState(day.note ?? '')
  const save = useApiMutation(() => api.put('/api/schedule/days', { date: day.date, title: title || null, note: note || null }), [['schedule']])
  const remove = useApiMutation(() => api.delete(`/api/schedule/days/${day.date}`), [['schedule'], ['my-schedule']])

  return (
    <Modal
      title={<span className="block first-letter:uppercase">{formatLongDate(day.date)}</span>}
      onClose={onClose}
      footer={
        <>
          {day.isExtra && (
            <Button
              variant="ghost"
              className="mr-auto text-rose-700 hover:bg-rose-50"
              onClick={async () => {
                if (!confirm(t('editor.removeDayConfirm'))) return
                await remove.mutateAsync(undefined)
                onClose()
              }}
            >
              <Trash2 size={16} /> {t('editor.removeDay')}
            </Button>
          )}
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            onClick={async () => {
              await save.mutateAsync(undefined)
              onClose()
            }}
            disabled={save.isPending}
          >
            {t('common.save')}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <Field label={t('editor.dayTitle')}>
          <Input value={title} onChange={(e) => setTitle(e.target.value)} placeholder={t('editor.dayTitlePlaceholder')} />
        </Field>
        <Field label={t('editor.dayNote')}>
          <Textarea rows={3} value={note} onChange={(e) => setNote(e.target.value)} placeholder={t('editor.dayNotePlaceholder')} />
        </Field>
        <ErrorMessage error={save.error ?? remove.error} />
      </div>
    </Modal>
  )
}

export function AddDayDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation()
  const [date, setDate] = useState('')
  const [title, setTitle] = useState('')
  const add = useApiMutation(() => api.post('/api/schedule/days', { date, title: title || null }), [['schedule']])

  return (
    <Modal
      title={t('editor.addDayTitle')}
      onClose={onClose}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={!date || add.isPending}
            onClick={async () => {
              await add.mutateAsync(undefined)
              onClose()
            }}
          >
            {t('common.add')}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <p className="text-sm text-slate-600">{t('editor.addDayText')}</p>
        <Field label={t('schedule.date')}>
          <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </Field>
        <Field label={t('editor.dayTitle')}>
          <Input value={title} onChange={(e) => setTitle(e.target.value)} placeholder={t('editor.extraPlaceholder')} />
        </Field>
        <ErrorMessage error={add.error} />
      </div>
    </Modal>
  )
}
