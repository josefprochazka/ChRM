import { AlertTriangle, Check, Plus, Search, Trash2, X } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation, useScheduleCandidates, useScheduleSongs } from '../../api/hooks'
import type { Schedule, ScheduleColumn, ScheduleDay, ScheduleSong } from '../../api/types'
import { useAppAbility } from '../../auth/authContext'
import { Avatar, Badge, Button, ErrorMessage, Field, Input, Modal, Spinner, Textarea, cx } from '../../components/ui'
import { formatLongDate, fullName, nameWithNickname } from '../../lib/labels'
import { paletteFor } from '../../lib/palette'
import { linkSongs } from '../../lib/songLinks'

const normalize = (value: string) =>
  value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()

/**
 * Editor buňky: lidé se štítkem sloupce (u Kázání jde přidat i někdo jiný) + text. Upozorní, když člověk ten den
 * nemůže nebo už slouží jinde – rozhodnutí ale nechá na plánovači.
 */
export function CellEditor({ schedule, day, column, onClose }: { schedule: Schedule; day: ScheduleDay; column: ScheduleColumn; onClose: () => void }) {
  const { t } = useTranslation()
  const cell = day.cells.find((c) => c.columnId === column.id)
  // Kapela ze střídání není zapsaná, začíná se s prázdnou buňkou.
  const [people, setPeople] = useState<string[]>(cell?.bandId ? [] : (cell?.people.map((p) => p.id) ?? []))
  const [text, setText] = useState(cell?.bandId ? '' : (cell?.text ?? ''))
  const [showOthers, setShowOthers] = useState(false)
  const tags = [column.serviceTypeId, column.secondServiceTypeId].filter((id) => id !== null)
  const tagNames = [column.serviceTypeName, column.secondServiceTypeName].filter(Boolean).join(', ')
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
    const list = (candidates.data ?? []).filter((c) => !term || normalize(nameWithNickname(c)).includes(term))
    // Sloupec bez štítku: nahoře jsou ti, kdo v něm v zobrazeném rozpisu už jsou.
    const servedHere = new Set(schedule.days.flatMap((d) => d.cells.filter((c) => c.columnId === column.id).flatMap((c) => c.people.map((p) => p.id))))
    const withService = list.filter((c) => 
      column.serviceTypeId ? c.serviceTypeIds.some((id) => id === column.serviceTypeId || id === column.secondServiceTypeId) : servedHere.has(c.id),
    )
    const others = !column.serviceTypeId || showOthers ? list.filter((c) => !withService.includes(c)) : []
    return { withService, others }
  }, [candidates.data, search, column, schedule, showOthers])

  const toggle = (id: string) => setPeople((current) => (current.includes(id) ? current.filter((p) => p !== id) : [...current, id]))

  const submit = async () => {
    await save.mutateAsync(undefined)
    onClose()
  }

  const renderCandidate = (c: { id: string; firstName: string; lastName: string; nickname: string | null }) => {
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
            <span className="block truncate text-sm font-medium">{nameWithNickname(c)}</span>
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
        {cell?.bandId && <p className="rounded-lg bg-indigo-50 px-3 py-2 text-sm text-indigo-900">{t('editor.byRotation', { band: cell.text })}</p>}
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
                  <p className="px-2 pb-1 text-xs font-semibold text-slate-500">{column.serviceTypeId ? tagNames : t('editor.servedHere')}</p>
                  <ul>{filtered.withService.map(renderCandidate)}</ul>
                </div>
              )}
              {filtered.others.length > 0 && (
                <div>
                  {filtered.withService.length > 0 && <p className="px-2 pb-1 text-xs font-semibold text-slate-500">{t('editor.others')}</p>}
                  <ul>{filtered.others.map(renderCandidate)}</ul>
                </div>
              )}
              {candidates.data && tags.length > 0 && filtered.withService.length === 0 && !showOthers && (
                <p className="px-2 text-sm text-slate-500">{search.trim() ? t('editor.notFound') : t('editor.noneWithTag', { tags: tagNames })}</p>
              )}
            </div>
            {column.allowOthers && !showOthers && (
              <Button variant="secondary" onClick={() => setShowOthers(true)}>
                <Plus size={16} /> {t('editor.addOther')}
              </Button>
            )}
          </>
        )}
        <Field label={column.kind === 'People' ? t(column.allowOthers ? 'editor.orText' : 'editor.noteLabel') : t('editor.textLabel')}>
          {column.kind === 'People' ? (
            <Input value={text} onChange={(e) => setText(e.target.value)} placeholder={column.allowOthers ? undefined : t('editor.notePlaceholder')} />
          ) : (
            <Textarea rows={4} autoFocus value={text} onChange={(e) => setText(e.target.value)} placeholder={column.hint ?? ''} />
          )}
        </Field>
        <ErrorMessage error={save.error} />
      </div>
    </Modal>
  )
}

/**
 * Editor buňky s písněmi: vybírá se jen ze zpěvníku (chybějící píseň jde rovnou založit). První a druhá píseň
 * jsou po jedné, po kázání jich může být víc. Ukládá se do zápisu písní, takže se hned ukážou i v Písních.
 */
export function SongCellEditor({ data, day, column, onClose }: { data: Schedule; day: ScheduleDay; column: ScheduleColumn; onClose: () => void }) {
  const { t } = useTranslation()
  const canCreate = useAppAbility().can('edit', 'Song')
  const songs = useScheduleSongs()
  const many = column.songSlot === 'Rest'
  const cell = day.cells.find((c) => c.columnId === column.id)
  const [picked, setPicked] = useState<ScheduleSong[] | null>(cell?.fromSongs ? cell.songs : null)
  const [search, setSearch] = useState('')

  // Buňka přenesená z tabulky je text – předvybrat písně, které v ní poznáme.
  const planned = useMemo(() => {
    if (!cell?.text || cell.fromSongs) return []
    const ids = new Set(linkSongs(cell.text, songs.data ?? []).flatMap((part) => part.songId ?? []))
    return (songs.data ?? []).filter((s) => ids.has(s.id)).slice(0, many ? undefined : 1)
  }, [cell, songs.data, many])
  const selected = picked ?? planned

  const elsewhere = useMemo(() => {
    const map = new Map<string, string>()
    for (const other of day.cells) {
      if (other.columnId === column.id) continue
      const name = data.columns.find((c) => c.id === other.columnId)?.name
      for (const song of other.songs) if (name) map.set(song.id, name)
    }
    return map
  }, [data, day, column])

  const save = useApiMutation(
    () => api.put('/api/schedule/songs', { date: day.date, columnId: column.id, songIds: selected.map((s) => s.id) }),
    [['schedule'], ['songs'], ['song']],
  )
  const create = useApiMutation((name: string) => api.post<{ id: string }>('/api/songs', { name }), [['schedule-songs'], ['songs']])

  const banned = new Set((songs.data ?? []).filter((s) => s.isBanned).map((s) => s.id))
  const term = normalize(search.trim())
  const matches = (songs.data ?? []).filter((s) => normalize(s.name).includes(term))
  const exact = matches.some((s) => normalize(s.name) === term)
  const firstSong = column.songSlot === 'First' ? 1 : column.songSlot === 'Second' ? 2 : 3

  const pick = (song: ScheduleSong) => {
    if (selected.some((s) => s.id === song.id)) setPicked(selected.filter((s) => s.id !== song.id))
    else {
      if (banned.has(song.id) && !confirm(t('editor.bannedConfirm', { name: song.name }))) return
      setPicked(many ? [...selected, song] : [song])
    }
    setSearch('')
  }
  const createAndPick = async () => {
    const name = search.trim()
    const { id } = await create.mutateAsync(name)
    pick({ id, name })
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
          {selected.length > 0 && (
            <Button variant="ghost" className="mr-auto text-rose-700 hover:bg-rose-50" onClick={() => setPicked([])}>
              <Trash2 size={16} /> {t('editor.clear')}
            </Button>
          )}
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={save.isPending || songs.isLoading}
            onClick={async () => {
              await save.mutateAsync(undefined)
              onClose()
            }}
          >
            {t('common.save')}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        {selected.length === 0 ? (
          <p className="text-sm text-slate-400">{t('editor.noSong')}</p>
        ) : (
          <ol className="space-y-1.5">
            {selected.map((song, index) => (
              <li key={song.id} className="flex items-center gap-2 rounded-lg bg-indigo-50 px-3 py-2 text-sm">
                <span className="w-5 text-indigo-400 tabular-nums">{firstSong + index}.</span>
                <span className="flex-1 font-medium text-indigo-900">{song.name} {banned.has(song.id) && <Badge color="red">{t('songs.banned')}</Badge>}</span>
                <button type="button" onClick={() => pick(song)} className="rounded p-1 text-indigo-400 hover:bg-white hover:text-rose-600" aria-label={t('common.remove')}>
                  <X size={16} />
                </button>
              </li>
            ))}
          </ol>
        )}
        {cell?.text && !cell.fromSongs && <p className="text-xs text-slate-500">{t('editor.plannedText', { text: cell.text })}</p>}
        <div className="relative">
          <Search size={16} className="absolute top-2.5 left-3 text-slate-400" />
          <Input
            autoFocus
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => {
              const first = matches.find((s) => !elsewhere.has(s.id) && !selected.some((x) => x.id === s.id))
              if (e.key !== 'Enter' || !term || !first) return
              e.preventDefault()
              pick(first)
            }}
            placeholder={t(many ? 'editor.searchSongs' : 'editor.searchSong')}
            className="pl-9"
          />
        </div>
        {songs.isLoading && <Spinner />}
        <ul className="max-h-72 overflow-y-auto">
          {matches.map((song) => {
            const chosen = selected.some((s) => s.id === song.id)
            const other = elsewhere.get(song.id)
            return (
              <li key={song.id}>
                <button
                  type="button"
                  disabled={!!other}
                  onClick={() => pick(song)}
                  className={cx('flex w-full items-center gap-3 rounded-lg px-3 py-2 text-left text-sm', chosen ? 'bg-indigo-50' : 'hover:bg-slate-50', other && 'opacity-50')}
                >
                  <span className="min-w-0 flex-1">
                    {song.name} {song.isBanned && <Badge color="red">{t('songs.banned')}</Badge>}
                    {other && <span className="block text-xs text-slate-500">{t('editor.alsoServes', { column: other })}</span>}
                  </span>
                  {chosen && <Check size={18} className="text-indigo-600" />}
                </button>
              </li>
            )
          })}
          {term && !exact && canCreate && (
            <li>
              <button type="button" disabled={create.isPending} onClick={createAndPick} className="flex w-full items-center gap-2 rounded-lg px-3 py-2 text-left text-sm text-emerald-700 hover:bg-emerald-50">
                <Plus size={15} /> {t('songs.createAndAdd', { name: search.trim() })}
              </button>
            </li>
          )}
          {term && matches.length === 0 && !canCreate && <li className="px-3 py-2 text-sm text-slate-500">{t('songs.none')}</li>}
        </ul>
        <ErrorMessage error={save.error ?? create.error ?? songs.error} />
      </div>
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
