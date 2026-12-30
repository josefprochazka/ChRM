import { AlertTriangle, ArrowLeftRight, CalendarPlus, ClipboardPaste, ChevronLeft, ChevronRight, LayoutGrid, MessageCircle, Repeat, StickyNote, Table2 } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import { useSchedule, useSongs } from '../../api/hooks'
import type { Schedule, ScheduleCell, ScheduleColumn, ScheduleDay } from '../../api/types'
import { useAppAbility, useAuth } from '../../auth/authContext'
import { PlanPanel, SwapDialog } from '../../components/BandRotation'
import { Button, CopyButton, ErrorMessage, PageHeader, Spinner, Toggle, cx } from '../../components/ui'
import { addDaysIso, cellAsText, formatDayMonth, formatLongDate, formatWeekday, peopleNotInText, rosterName, todayIso } from '../../lib/labels'
import { paletteFor } from '../../lib/palette'
import { type BandPlanning, useBandPlanning } from '../../lib/useBandPlanning'
import { isSongColumn, linkSongs } from '../../lib/songLinks'
import { AddDayDialog, CellEditor, DayEditor, SongCellEditor } from './ScheduleEditors'

const WINDOW_DAYS = 7 * 16

/** Text pro WhatsApp / e-mail – jedna neděle jako přehledný seznam. */
function whatsAppText(day: ScheduleDay, columns: ScheduleColumn[]): string {
  const lines = [`*${formatLongDate(day.date)}*${day.title ? ` – ${day.title}` : ''}`]
  for (const column of columns) {
    const cell = day.cells.find((c) => c.columnId === column.id)
    if (!cell) continue
    const value = cellAsText({ ...cell, people: cell.people.filter((p) => !p.declined) })
    if (value) lines.push(`${column.name}: ${value}`)
  }
  if (day.note) lines.push('', day.note)
  return lines.join('\n')
}

interface Selection {
  day: ScheduleDay
  column: ScheduleColumn
}

export function SchedulePage() {
  const { t } = useTranslation()
  const { church } = useAuth()
  const ability = useAppAbility()
  // Období je v adrese – po návratu z písně je člověk tam, kde byl.
  const [params, setParams] = useSearchParams()
  const from = /^\d{4}-\d{2}-\d{2}$/.exec(params.get('from') ?? '')?.[0]
  const setFrom = (date: string | undefined) => setParams(date ? { from: date } : {}, { replace: true })
  const to = from ? addDaysIso(from, WINDOW_DAYS) : undefined
  const schedule = useSchedule(from, to)
  const [view, setView] = useState<'table' | 'cards' | null>(() => (localStorage.getItem('chrm.scheduleView') as 'table' | 'cards' | null) ?? null)
  /** Tlačítka „Prohodit“ a „Pořadí“ u kapel – normálně schovaná, ať je rozpis čistý. */
  const [editBands, setEditBands] = useState(false)
  const [onlyMine, setOnlyMine] = useState(false)
  const [selected, setSelected] = useState<Selection | null>(null)
  const [dayEdit, setDayEdit] = useState<ScheduleDay | null>(null)
  const [adding, setAdding] = useState(false)
  const [swapping, setSwapping] = useState<string | null>(null)
  const [planStart, setPlanStart] = useState<string | null>(null)
  const planning = useBandPlanning(planStart)

  const changeView = (next: 'table' | 'cards') => {
    setView(next)
    localStorage.setItem('chrm.scheduleView', next)
  }

  const data = schedule.data
  const today = todayIso()
  const myId = church?.personId

  const days = useMemo(() => {
    if (!data) return []
    // Minulé neděle schované (kromě poslední), ať je hned vidět, co přijde.
    const lastPast = [...data.days].reverse().find((d) => d.date < today)
    return data.days.filter((d) => {
      if (!from && d.date < today && d !== lastPast) return false
      if (onlyMine) return d.cells.some((c) => servesIn(c, data, myId))
      return true
    })
  }, [data, onlyMine, from, today, myId])

  // Tady plánování kapel nabízíme: první neděle, kde ještě žádná není.
  const firstWithoutBand = data?.canSwapBands
    ? data.days.find((d) => d.date >= today && isSunday(d.date) && !d.cells.some((c) => c.columnId === data.bandColumnId && (c.text || c.people.length)))?.date
    : undefined

  // Ať je začátek plánu i neděle před ním v rozpisu vidět nad panelem.
  useEffect(() => {
    if (!planStart) return
    const row = [...document.querySelectorAll<HTMLElement>(`[data-day="${planStart}"]`)].find((el) => el.offsetParent)
    row?.scrollIntoView({ block: 'center', behavior: 'smooth' })
  }, [planStart])

  const shift = (weeks: number) => setFrom(addDaysIso(from ?? data?.from ?? today, weeks * 7))

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('schedule.title')}
        subtitle={t('schedule.subtitle')}
        actions={
          <>
            {/* Dočasně, dokud se rozpis vede i ve starém sheetu. */}
            {ability.can('manage', 'Access') && (
              <Link to="/church/week">
                <Button variant="secondary">
                  <ClipboardPaste size={16} /> {t('week.title')}
                </Button>
              </Link>
            )}
            {data?.canEdit && (
              <Button variant="secondary" onClick={() => setAdding(true)}>
                <CalendarPlus size={16} /> {t('schedule.addDay')}
              </Button>
            )}
            <div className="hidden rounded-lg border border-slate-300 bg-white p-0.5 sm:flex">
              <button type="button" onClick={() => changeView('table')} className={cx('rounded-md p-1.5', view !== 'cards' ? 'bg-indigo-50 text-indigo-700' : 'text-slate-500')} title={t('schedule.tableView')}>
                <Table2 size={18} />
              </button>
              <button type="button" onClick={() => changeView('cards')} className={cx('rounded-md p-1.5', view === 'cards' ? 'bg-indigo-50 text-indigo-700' : 'text-slate-500')} title={t('schedule.cardView')}>
                <LayoutGrid size={18} />
              </button>
            </div>
          </>
        }
      />

      <div className="flex flex-wrap items-center gap-x-6 gap-y-2 rounded-2xl border border-slate-200 bg-white px-3 py-2">
        <div className="flex items-center gap-1">
          <Button variant="ghost" onClick={() => shift(-8)} className="px-2">
            <ChevronLeft size={18} /> {t('schedule.earlier')}
          </Button>
          {from && (
            <Button variant="ghost" onClick={() => setFrom(undefined)} className="px-2">
              {t('schedule.now')}
            </Button>
          )}
          <Button variant="ghost" onClick={() => shift(8)} className="px-2">
            {t('schedule.later')} <ChevronRight size={18} />
          </Button>
        </div>
        <Toggle checked={onlyMine} onChange={setOnlyMine} label={t('schedule.onlyMine')} />
        {data?.canSwapBands && data.bandColumnId && <Toggle checked={editBands} onChange={setEditBands} label={t('rotation.edit')} />}
      </div>

      {schedule.isLoading && <Spinner />}
      <ErrorMessage error={schedule.error} />

      {data && days.length === 0 && <p className="py-10 text-center text-slate-500">{onlyMine ? t('schedule.noneMine') : t('schedule.empty')}</p>}

      {data && days.length > 0 && (
        <>
          <div className={cx(view === 'cards' ? 'hidden' : 'hidden sm:block')}>
            <ScheduleTable data={data} days={days} myId={myId} onCell={setSelected} onDay={setDayEdit} onSwap={setSwapping} onPlan={setPlanStart} planning={planning} firstWithoutBand={firstWithoutBand} editBands={editBands} />
          </div>
          <div className={cx(view === 'cards' ? 'block' : 'sm:hidden')}>
            <ScheduleCards data={data} days={from ? days : days.filter((d) => d.date >= today)} myId={myId} onCell={setSelected} onDay={setDayEdit} onSwap={setSwapping} onPlan={setPlanStart} planning={planning} firstWithoutBand={firstWithoutBand} editBands={editBands} />
          </div>
        </>
      )}

      {planning && <PlanPanel planning={planning} onClose={() => setPlanStart(null)} />}

      {data?.canEdit && data.columns.length > 0 && (
        <p className="text-center text-xs text-slate-400">{t('schedule.editHint')}</p>
      )}

      {selected &&
        data &&
        (selected.column.songSlot ? (
          <SongCellEditor data={data} day={selected.day} column={selected.column} onClose={() => setSelected(null)} />
        ) : (
          <CellEditor schedule={data} day={selected.day} column={selected.column} onClose={() => setSelected(null)} />
        ))}
      {dayEdit && <DayEditor day={dayEdit} onClose={() => setDayEdit(null)} />}
      {adding && <AddDayDialog onClose={() => setAdding(false)} />}
      {swapping && <SwapDialog date={swapping} onClose={() => setSwapping(null)} />}
    </div>
  )
}

interface ViewProps {
  data: Schedule
  days: ScheduleDay[]
  myId: string | undefined
  onCell: (selection: Selection) => void
  onDay: (day: ScheduleDay) => void
  onSwap: (date: string) => void
  onPlan: (date: string) => void
  planning: BandPlanning | null
  firstWithoutBand: string | undefined
  editBands: boolean
}

const isSunday = (iso: string) => new Date(`${iso}T12:00:00Z`).getUTCDay() === 0

const bandButton = 'inline-flex items-center gap-1 rounded-md bg-white/80 px-1.5 py-1 text-xs text-indigo-700 ring-1 ring-indigo-200 hover:bg-indigo-50'

function useUnavailable(data: Schedule) {
  return useMemo(() => new Set(data.unavailability.map((u) => `${u.personId}|${u.date}`)), [data])
}

/** Text buňky; ve sloupcích s písněmi jde na název písně kliknout (kdo písně smí vidět). */
function CellText({ text, column }: { text: string; column: ScheduleColumn }) {
  const canRead = useAppAbility().can('read', 'Song')
  const linkable = canRead && (!!column.songSlot || isSongColumn(column.name))
  const songs = useSongs(linkable)
  const parts = useMemo(() => (linkable ? linkSongs(text, songs.data ?? []) : [{ text }]), [linkable, text, songs.data])
  return (
    <span className="text-[13px] leading-snug text-slate-900">
      {parts.map((part, i) =>
        part.songId ? (
          <Link key={i} to={`/songs/${part.songId}`} state={{ back: 'schedule' }} onClick={(e) => e.stopPropagation()} className="font-medium text-indigo-700 underline decoration-indigo-300 underline-offset-2 hover:decoration-indigo-700">
            {part.text}
          </Link>
        ) : (
          part.text
        ),
      )}
    </span>
  )
}

function CellContent({
  data,
  day,
  column,
  myId,
  unavailable,
  onSwap,
  onPlan,
  planning,
  firstWithoutBand,
  editBands,
}: {
  data: Schedule
  day: ScheduleDay
  column: ScheduleColumn
  myId?: string
  unavailable: Set<string>
} & Pick<ViewProps, 'onSwap' | 'onPlan' | 'planning' | 'firstWithoutBand' | 'editBands'>) {
  const { t } = useTranslation()
  const cell = day.cells.find((c) => c.columnId === column.id)
  const empty = !cell || (!cell.people.length && !cell.text)
  // Rozdělaný plán kapel: bledě, uloží se až potvrzením. Ruční zápis zůstává, jak je.
  if (planning && column.id === data.bandColumnId && day.date >= planning.start && isSunday(day.date) && (empty || cell?.bandId)) {
    return <span className="text-[13px] text-indigo-500 italic">{planning.bandOn(day.date) ?? '–'}</span>
  }
  if (empty) {
    if (column.id === data.bandColumnId && day.date === firstWithoutBand && !planning) {
      return (
        <button
          type="button"
          onClick={(e) => {
            e.stopPropagation()
            onPlan(day.date)
          }}
          className={bandButton}
        >
          <Repeat size={12} /> {t('rotation.plan')}
        </button>
      )
    }
    return <span className="text-slate-300">{data.canEdit ? '+' : '–'}</span>
  }
  const unnamed = cell.bandId ? cell.people : peopleNotInText(cell.people, cell.text)
  return (
    <span className="flex flex-wrap items-center gap-1">
      {cell.people.map((person) => {
        const mine = person.id === myId
        const myBand = !mine && isMyBand(person.id, cell, data)
        const conflict = unavailable.has(`${person.id}|${day.date}`)
        if (!mine && !myBand && !conflict && !person.declined && !unnamed.includes(person)) return null
        return (
          <span
            key={person.id}
            title={myBand ? t('schedule.myBand') : person.declined ? t('schedule.declined') : conflict ? t('schedule.unavailableWarning') : undefined}
            className={cx(
              'inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 text-[13px] leading-tight whitespace-nowrap',
              mine ? 'bg-indigo-600 font-semibold text-white' : myBand ? 'bg-indigo-100 font-semibold text-indigo-900 ring-1 ring-indigo-400' : 'bg-white/80 text-slate-800 ring-1 ring-slate-900/5',
              person.declined && 'bg-rose-50 text-rose-700 line-through ring-rose-200',
            )}
          >
            {conflict && !person.declined && <AlertTriangle size={12} className="text-amber-500" />}
            {rosterName(person)}
          </span>
        )
      })}
      {cell.text && <CellText text={cell.bandId && cell.people.length ? `(${cell.text})` : cell.text} column={column} />}
      {cell.bandId && editBands && data.canSwapBands && !planning && day.date >= todayIso() && (
        <span className="flex gap-1">
          <button
            type="button"
            onClick={(e) => {
              e.stopPropagation()
              onSwap(day.date)
            }}
            className={bandButton}
          >
            <ArrowLeftRight size={12} /> {t('rotation.swap')}
          </button>
          <button
            type="button"
            title={t('rotation.replan')}
            onClick={(e) => {
              e.stopPropagation()
              onPlan(day.date)
            }}
            className={bandButton}
          >
            <Repeat size={12} /> {t('rotation.orderShort')}
          </button>
        </span>
      )}
    </span>
  )
}

/** V buňce je zapsaný vedoucí kapely, ve které hraju – sloužím tedy taky. */
const isMyBand = (personId: string, cell: ScheduleCell, data: Schedule) =>
  data.myBands.columnIds.includes(cell.columnId) && data.myBands.leaderIds.includes(personId)

const servesIn = (cell: ScheduleCell, data: Schedule, myId?: string) =>
  (cell.bandId !== null && data.myBands.bandIds.includes(cell.bandId)) ||
  cell.people.some((p) => p.id === myId || (!p.declined && isMyBand(p.id, cell, data)))

/** Kam ještě jde tabulku posunout do stran a kde končí přilepený sloupec s datem. */
function useSideScroll() {
  const ref = useRef<HTMLDivElement>(null)
  const [side, setSide] = useState({ left: false, right: false, dateWidth: 0 })
  useEffect(() => {
    const el = ref.current
    if (!el) return
    const update = () => {
      const next = {
        left: el.scrollLeft > 1,
        right: el.scrollLeft + el.clientWidth < el.scrollWidth - 1,
        dateWidth: el.querySelector('th')?.offsetWidth ?? 0,
      }
      setSide((now) => (now.left === next.left && now.right === next.right && now.dateWidth === next.dateWidth ? now : next))
    }
    update()
    el.addEventListener('scroll', update, { passive: true })
    const observer = new ResizeObserver(update)
    observer.observe(el)
    if (el.firstElementChild) observer.observe(el.firstElementChild)
    return () => {
      el.removeEventListener('scroll', update)
      observer.disconnect()
    }
  }, [])
  const move = (direction: 1 | -1) => {
    const el = ref.current
    el?.scrollBy({ left: direction * (el.clientWidth - side.dateWidth) * 0.8, behavior: 'smooth' })
  }
  return { ref, side, move }
}

const sideButton = 'absolute top-3 z-20 flex h-9 w-9 items-center justify-center rounded-full border border-slate-200 bg-white text-indigo-700 shadow-md transition hover:bg-indigo-50'

function ScheduleTable({ data, days, myId, onCell, onDay, ...band }: ViewProps) {
  const { t } = useTranslation()
  const unavailable = useUnavailable(data)
  const today = todayIso()
  const nextDay = days.find((d) => d.date >= today)?.date
  const { ref, side, move } = useSideScroll()

  return (
    <div className="relative">
    {side.left && (
      <button type="button" onClick={() => move(-1)} className={sideButton} style={{ left: side.dateWidth + 8 }} aria-label={t('schedule.columnsLeft')} title={t('schedule.columnsLeft')}>
        <ChevronLeft size={20} />
      </button>
    )}
    {side.right && (
      <button type="button" onClick={() => move(1)} className={cx(sideButton, 'right-6')} aria-label={t('schedule.columnsRight')} title={t('schedule.columnsRight')}>
        <ChevronRight size={20} />
      </button>
    )}
    <div ref={ref} className="overflow-auto rounded-2xl border border-slate-200 bg-white shadow-sm" style={{ maxHeight: band.planning ? '45vh' : 'calc(100vh - 13rem)' }}>
      <table className="border-separate border-spacing-0 text-sm">
        <thead>
          <tr>
            <th className="sticky top-0 left-0 z-20 min-w-28 border-r border-b border-slate-200 bg-slate-50 px-3 py-2 text-left text-xs font-semibold text-slate-500">
              {t('schedule.date')}
            </th>
            {data.columns.map((column) => (
              <th
                key={column.id}
                className={cx('sticky top-0 z-10 min-w-36 border-r border-b border-white px-3 py-2 text-left align-top', paletteFor(column.color).header)}
              >
                <span className="block text-[13px] font-semibold">{column.name}</span>
                {column.hint && <span className="block text-[11px] font-normal opacity-70">{column.hint}</span>}
              </th>
            ))}
            <th className="sticky top-0 z-10 border-b border-slate-200 bg-slate-50 px-2" />
          </tr>
        </thead>
        <tbody>
          {days.map((day) => {
            const isNext = day.date === nextDay
            return (
              <tr key={day.date} data-day={day.date} className="group">
                <th
                  scope="row"
                  onClick={() => data.canEdit && onDay(day)}
                  className={cx(
                    'sticky left-0 z-[5] border-r border-b border-slate-200 px-3 py-2 text-left align-top font-normal',
                    isNext ? 'border-y-2 border-y-indigo-500 bg-indigo-100 shadow-[inset_4px_0_0_var(--color-indigo-600)]' : 'bg-white',
                    data.canEdit && (isNext ? 'cursor-pointer' : 'cursor-pointer hover:bg-slate-50'),
                  )}
                >
                  <span className={cx('block font-semibold', isNext && 'text-indigo-700')}>
                    <span className="mr-1 text-xs font-normal text-slate-500 uppercase">{formatWeekday(day.date)}</span>
                    {formatDayMonth(day.date)}
                  </span>
                  {isNext && (
                    <span className="mt-0.5 inline-block rounded-full bg-indigo-600 px-2 py-0.5 text-[11px] font-semibold whitespace-nowrap text-white">
                      {t(day.date <= addDaysIso(today, 6) ? 'schedule.thisWeek' : 'schedule.next')}
                    </span>
                  )}
                  {day.title && <span className="block max-w-32 text-xs leading-tight text-emerald-700">{day.title}</span>}
                  {day.note && (
                    <span className="mt-0.5 flex items-center gap-1 text-[11px] text-slate-500" title={day.note}>
                      <StickyNote size={11} /> {t('schedule.note')}
                    </span>
                  )}
                </th>
                {data.columns.map((column) => (
                  <td
                    key={column.id}
                    onClick={() => data.canEdit && onCell({ day, column })}
                    className={cx(
                      'border-r border-b border-slate-100 px-2 py-1.5 align-top',
                      paletteFor(column.color).cell,
                      isNext && 'border-y-2 border-y-indigo-500',
                      data.canEdit && 'cursor-pointer hover:outline-2 hover:-outline-offset-2 hover:outline-indigo-300',
                    )}
                  >
                    <CellContent data={data} day={day} column={column} myId={myId} unavailable={unavailable} {...band} />
                  </td>
                ))}
                <td className="border-b border-slate-100 px-1 align-middle">
                  <span className="opacity-0 transition group-hover:opacity-100">
                    <CopyButton text={whatsAppText(day, data.columns)} label="" variant="ghost" className="px-2" />
                  </span>
                </td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
    </div>
  )
}

function ScheduleCards({ data, days, myId, onCell, onDay, ...band }: ViewProps) {
  const { t } = useTranslation()
  const unavailable = useUnavailable(data)
  const today = todayIso()
  const nextDay = days.find((d) => d.date >= today)?.date

  return (
    <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
      {days.map((day) => {
        const isNext = day.date === nextDay
        const mine = day.cells.some((c) => servesIn(c, data, myId))
        return (
          <article
            key={day.date}
            data-day={day.date}
            className={cx(
              'overflow-hidden rounded-2xl border bg-white shadow-sm',
              isNext ? 'border-indigo-300 ring-2 ring-indigo-100' : 'border-slate-200',
            )}
          >
            <header className={cx('flex items-center justify-between gap-2 px-4 py-3', isNext ? 'bg-indigo-50' : 'bg-slate-50')}>
              <button type="button" className="min-w-0 text-left" onClick={() => data.canEdit && onDay(day)}>
                <p className="font-semibold first-letter:uppercase">{formatLongDate(day.date)}</p>
                {day.title && <p className="truncate text-sm text-emerald-700">{day.title}</p>}
                {isNext && <p className="text-xs font-medium text-indigo-600">{t(day.date <= addDaysIso(today, 6) ? 'schedule.thisWeek' : 'schedule.next')}</p>}
              </button>
              <div className="flex items-center gap-1">
                {mine && <span className="rounded-full bg-indigo-600 px-2 py-0.5 text-[11px] font-semibold text-white">{t('schedule.youServe')}</span>}
                <CopyButton text={whatsAppText(day, data.columns)} label="" variant="ghost" className="px-2" />
              </div>
            </header>
            {day.note && <p className="flex gap-1.5 border-b border-slate-100 px-4 py-2 text-sm text-slate-600"><MessageCircle size={15} className="mt-0.5 shrink-0" />{day.note}</p>}
            <ul className="divide-y divide-slate-100">
              {data.columns.map((column) => (
                <li key={column.id}>
                  {/* Ne <button>: uvnitř může být odkaz na píseň, ten by v (vypnutém) tlačítku nefungoval. */}
                  <div
                    role={data.canEdit ? 'button' : undefined}
                    tabIndex={data.canEdit ? 0 : undefined}
                    onClick={() => data.canEdit && onCell({ day, column })}
                    onKeyDown={(e) => {
                      if (!data.canEdit || e.target !== e.currentTarget || (e.key !== 'Enter' && e.key !== ' ')) return
                      e.preventDefault()
                      onCell({ day, column })
                    }}
                    className={cx('flex w-full items-start gap-3 px-4 py-2 text-left', data.canEdit && 'cursor-pointer hover:bg-slate-50')}
                  >
                    <span className={cx('mt-1.5 h-2.5 w-2.5 shrink-0 rounded-full', paletteFor(column.color).dot)} />
                    <span className="w-28 shrink-0 text-sm text-slate-500">{column.name}</span>
                    <span className="min-w-0 flex-1">
                      <CellContent data={data} day={day} column={column} myId={myId} unavailable={unavailable} {...band} />
                    </span>
                  </div>
                </li>
              ))}
            </ul>
          </article>
        )
      })}
    </div>
  )
}
