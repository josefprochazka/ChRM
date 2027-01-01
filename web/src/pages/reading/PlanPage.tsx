import { BookOpen, Check, CheckCheck, ChevronDown, ChevronLeft, ChevronRight, MessageSquareQuote, Undo2, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import { Button, Card, ErrorMessage, Select, Spinner, Toggle, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { chapterPath, passageLabel } from '../../lib/bible'
import { formatDayMonth, formatWeekday, todayIso } from '../../lib/labels'
import { unreadBefore } from '../../lib/planRead'
import { yearChoices } from '../../lib/planYear'
import { translations, useBookmark, useBooks, useMarkRead, useMoveBookmark, usePlan, usePlanYear, useRemembered, useTranslationChoice } from './bibleApi'
import { CommentFlow } from './CommentFlow'
import { PlanJump } from './PlanJump'

/** Hlavní je odškrtávání: klepnutí kamkoli na kapitolu ji odškrtne nebo vrátí. Číst se jde ikonou vpravo. */
function ChapterRow({ label, chapter, read, onToggle }: { label: string; chapter: string; read: boolean; onToggle: () => void }) {
  const { t } = useTranslation()
  return (
    <li className={cx('flex items-stretch rounded-xl border transition', read ? 'border-emerald-200 bg-emerald-50' : 'border-slate-200 bg-white')}>
      <button type="button" role="checkbox" aria-checked={read} aria-label={t('bible.markRead', { chapter: label })} onClick={onToggle} className="flex min-h-14 min-w-0 flex-1 items-center gap-2.5 py-1.5 pl-3 text-left">
        <span className={cx('flex h-7 w-7 shrink-0 items-center justify-center rounded-full border-2', read ? 'border-emerald-600 bg-emerald-600 text-white' : 'border-slate-300 bg-white')}>
          {read && <Check size={17} strokeWidth={3} />}
        </span>
        <span className={cx('min-w-0 text-sm font-medium break-words sm:text-base', read && 'text-emerald-900')}>{label}</span>
      </button>
      <Link to={chapterPath(chapter)} aria-label={t('bible.open', { chapter: label })} title={t('bible.open', { chapter: label })} className="flex w-11 shrink-0 items-center justify-center text-slate-400 hover:text-indigo-700">
        <BookOpen size={18} />
      </Link>
    </li>
  )
}

export function PlanPage() {
  const { t } = useTranslation()
  const [params, setParams] = useSearchParams()
  const [translation, setTranslation] = useTranslationChoice()
  const today = todayIso()
  const [planYear, setPlanYear] = usePlanYear()
  const plan = usePlan(planYear, translation)
  const books = useBooks(translation)
  const mark = useMarkRead(plan.data?.year, translation)
  const bookmark = useBookmark().data
  const last = bookmark?.lastChapter
  const byWeek = bookmark?.byWeek ?? false
  const { mutate: moveBookmark } = useMoveBookmark()
  const [commenting, setCommenting] = useState(false)
  const [jumping, setJumping] = useState(false)
  // Co přesně poslední hromadné odškrtnutí změnilo – „Vrátit zpět“ nesáhne na nic, co bylo odškrtnuté už předtím.
  const [undo, setUndo] = useState<{ chapters: string[]; read: boolean; before?: boolean } | null>(null)
  const [fill, setFill] = useRemembered('chrm.bible.fill', 'on', ['on', 'off'])
  // Doplněné předchozí kapitoly jsou běžná věc: hláška zmizí sama, nic se nepotvrzuje.
  useEffect(() => {
    if (!undo?.before) return
    const timer = setTimeout(() => setUndo(null), 5000)
    return () => clearTimeout(timer)
  }, [undo])

  if (plan.error ?? books.error) return <ErrorMessage error={plan.error ?? books.error} />
  // Po přepnutí Bible počkat na její plán, ať se neodškrtává podle čísel té předchozí.
  if (!plan.data || !books.data || plan.data.translation !== translation) return <Spinner />

  const { year, currentYear, weeks } = plan.data
  const read = new Set(plan.data.read)
  // Den i týden se čtou úplně stejně, jen je díl jinak dlouhý.
  const kind = byWeek ? 'byWeek' : 'byDay'
  const parts = weeks.flatMap((w) =>
    byWeek
      ? [{ week: w, from: w.from, to: w.to, newTestament: w.days.flatMap((d) => d.newTestament), oldTestament: w.days.flatMap((d) => d.oldTestament) }]
      : w.days.map((d) => ({ week: w, from: d.date, to: d.date, newTestament: d.newTestament, oldTestament: d.oldTestament })),
  )
  const chaptersOf = (part: (typeof parts)[number]) => [...part.newTestament, ...part.oldTestament]
  const current = parts.findIndex((p) => p.from <= today && today <= p.to) + 1
  // Letos aktuální díl, v jiném roce začátek (loni konec).
  const defaultNumber = current || (year < currentYear ? parts.length : 1)
  const param = byWeek ? 'week' : 'day'
  const number = Math.min(Math.max(Number(params.get(param)) || defaultNumber, 1), parts.length)
  const part = parts[number - 1]
  const go = (next: number | null, nextYear = year) => {
    if (nextYear !== year) setPlanYear(nextYear)
    setParams(next && next !== defaultNumber ? { [param]: String(next) } : {}, { replace: true })
  }
  const readBy = (week: boolean) => {
    setUndo(null)
    go(null)
    moveBookmark({ translation, byWeek: week })
  }

  const label = (c: string) => passageLabel(c, books.data, currentLanguage())
  const chapters = chaptersOf(part)
  const upToHere = parts.slice(0, number).flatMap(chaptersOf)
  const total = parts.reduce((sum, p) => sum + chaptersOf(p).length, 0)
  const percent = Math.floor((read.size / total) * 100)
  const done = chapters.every((c) => read.has(c))
  const firstUnread = parts.findIndex((p) => chaptersOf(p).some((c) => !read.has(c))) + 1
  const showCatchUp = current > 0 && read.size > 0 && firstUnread > 0 && firstUnread < current && firstUnread !== number
  const catchUpFrom = firstUnread > 0 ? parts[firstUnread - 1] : null

  const markAll = (which: string[], nowRead: boolean) => {
    const changed = which.filter((c) => read.has(c) !== nowRead)
    mark.mutate({ chapters: changed, read: nowRead })
    setUndo({ chapters: changed, read: nowRead })
  }

  // Odškrtnutí vezme i neoznačené kapitoly před ní, ať se nemusí klepat na každou (jde vypnout dole na stránce).
  const toggle = (chapter: string, track: string[]) => {
    const before = fill === 'off' || read.has(chapter) ? [] : unreadBefore(track, chapter, read)
    mark.mutate({ chapters: [...before, chapter], read: !read.has(chapter) })
    setUndo(before.length > 0 ? { chapters: before, read: true, before: true } : null)
  }

  return (
    <div className={cx('space-y-4', undo && 'pb-20')}>
      <div className="flex items-center gap-3">
        <div className="h-2.5 flex-1 overflow-hidden rounded-full bg-slate-200" role="progressbar" aria-valuenow={percent} aria-valuemin={0} aria-valuemax={100}>
          <div className="h-full rounded-full bg-emerald-500 transition-all" style={{ width: `${percent}%` }} />
        </div>
        <span className="text-sm whitespace-nowrap text-slate-600">{t('bible.progress', { read: read.size, total })}</span>
      </div>

      <Card>
        <div className="mb-4 flex items-center justify-between gap-2">
          <Button variant="ghost" className="min-h-11 min-w-11" disabled={number === 1} onClick={() => go(number - 1)} aria-label={t(`bible.${kind}.previous`)}>
            <ChevronLeft size={20} />
          </Button>
          <button type="button" onClick={() => setJumping(true)} title={t(`bible.${kind}.jump`)} className="min-w-0 flex-1 rounded-xl border border-slate-200 px-2 py-1.5 text-center hover:border-indigo-300 hover:bg-slate-50 sm:max-w-72">
            <span className="flex items-center justify-center gap-1.5 text-lg font-semibold">
              {byWeek ? t('bible.week', { number, total: weeks.length }) : `${formatWeekday(part.from)} ${formatDayMonth(part.from)}`}
              <ChevronDown size={18} className="shrink-0 text-indigo-600" />
            </span>
            <span className="block text-sm text-slate-500">
              {byWeek ? `${formatDayMonth(part.from)} – ${formatDayMonth(part.to)}` : t('bible.week', { number: part.week.number, total: weeks.length })}
              {number === current && <span className="ml-1.5 font-medium text-indigo-700">{t(`bible.${kind}.current`)}</span>}
            </span>
          </button>
          <Button variant="ghost" className="min-h-11 min-w-11" disabled={number === parts.length} onClick={() => go(number + 1)} aria-label={t(`bible.${kind}.next`)}>
            <ChevronRight size={20} />
          </Button>
        </div>

        {/* Je tu pořád na stejném místě, i v plánu na jiný rok. */}
        <div className="mb-3 text-center">
          <Button variant="secondary" className="min-h-11" disabled={number === current} onClick={() => go(null, currentYear)}>
            <Undo2 size={16} /> {t(`bible.${kind}.toCurrent`)}
          </Button>
        </div>
        {showCatchUp && catchUpFrom && (
          <button type="button" onClick={() => go(firstUnread)} className="mb-3 w-full rounded-xl bg-amber-50 px-3 py-2.5 text-left text-sm text-amber-900 hover:bg-amber-100">
            {t(`bible.${kind}.catchUp`, { week: catchUpFrom.week.number, date: formatDayMonth(catchUpFrom.from) })}
          </button>
        )}

        <ErrorMessage error={mark.error} />
        <div className="grid gap-5 md:grid-cols-2">
          {[
            { title: t('bible.newTestament'), items: part.newTestament, track: parts.flatMap((p) => p.newTestament) },
            { title: t('bible.oldTestament'), items: part.oldTestament, track: parts.flatMap((p) => p.oldTestament) },
          ].filter(({ items }) => items.length > 0).map(({ title, items, track }) => (
            <section key={title}>
              <h3 className="mb-2 flex justify-between text-sm font-semibold text-slate-700">
                {title}
                <span className="font-normal text-slate-500">
                  {items.filter((c) => read.has(c)).length}/{items.length}
                </span>
              </h3>
              <ul className="grid grid-cols-2 gap-2 md:grid-cols-1 xl:grid-cols-2">
                {items.map((c) => (
                  <ChapterRow key={c} chapter={c} label={label(c)} read={read.has(c)} onToggle={() => toggle(c, track)} />
                ))}
              </ul>
            </section>
          ))}
        </div>

        <div className="mt-5 flex flex-wrap gap-2 border-t border-slate-100 pt-4">
          <Button className="min-h-11" variant={done ? 'secondary' : 'primary'} onClick={() => markAll(chapters, !done)}>
            {done ? <Undo2 size={16} /> : <Check size={16} />} {t(done ? `bible.${kind}.unmark` : `bible.${kind}.mark`)}
          </Button>
          <Button className="min-h-11" variant="secondary" onClick={() => setCommenting(true)}>
            <MessageSquareQuote size={16} /> {t(`bible.${kind}.comment`)}
          </Button>
          {number > 1 && upToHere.some((c) => !read.has(c)) && (
            <Button className="min-h-11" variant="ghost" onClick={() => confirm(t(`bible.${kind}.upToHereConfirm`, { week: number, date: formatDayMonth(part.to) })) && markAll(upToHere, true)}>
              <CheckCheck size={16} /> {t('bible.upToHere')}
            </Button>
          )}
        </div>
        <button type="button" onClick={() => readBy(!byWeek)} className="mt-3 min-h-11 text-left text-sm text-slate-500">
          {t(`bible.${kind}.other`)} <span className="font-medium text-indigo-700 underline underline-offset-2">{t('bible.switch')}</span>
        </button>
      </Card>

      {last && (
        <Link to={chapterPath(last)} className="flex min-h-12 items-center gap-3 rounded-2xl border border-slate-200 bg-white px-4 py-2 shadow-sm hover:border-indigo-300">
          <BookOpen size={19} className="shrink-0 text-indigo-600" />
          <span className="min-w-0 flex-1 text-sm">
            {t('bible.resume')} <span className="font-semibold">{label(last)}</span>
          </span>
          <ChevronRight size={18} className="shrink-0 text-slate-400" />
        </Link>
      )}

      <Card>
        <h2 className="font-semibold">{t('bible.planTitle', { year })}</h2>
        <p className="mt-1 text-sm text-slate-600">{t('bible.planText')}</p>
        <p className="mt-1 text-sm text-slate-600">{t('bible.planOther')}</p>
        <div className="mt-4 grid grid-cols-2 gap-1 rounded-xl bg-slate-100 p-1" role="group" aria-label={t('bible.howToRead')}>
          {[false, true].map((week) => (
            <button
              key={String(week)}
              type="button"
              aria-pressed={byWeek === week}
              onClick={() => byWeek !== week && readBy(week)}
              className={cx('min-h-11 rounded-lg text-sm font-medium', byWeek === week ? 'bg-white text-indigo-700 shadow-sm' : 'text-slate-600')}
            >
              {t(week ? 'bible.byWeek.name' : 'bible.byDay.name')}
            </button>
          ))}
        </div>
        <div className="mt-4 grid grid-cols-[minmax(0,1fr)_6.5rem] gap-3">
          <label className="block text-sm text-slate-600">
            {t('bible.myBible')}
            <Select className="mt-1" value={translation} onChange={(e) => setTranslation(e.target.value)}>
              {translations.map((tr) => (
                <option key={tr.id} value={tr.id}>
                  {tr.name}
                </option>
              ))}
            </Select>
          </label>
          <label className="block text-sm text-slate-600">
            {t('bible.year')}
            <Select
              className="mt-1"
              value={year}
              onChange={(e) => {
                setUndo(null)
                go(null, Number(e.target.value))
              }}
            >
              {yearChoices(today).map((y) => (
                <option key={y}>{y}</option>
              ))}
            </Select>
          </label>
        </div>
        <div className="mt-3">
          <Toggle checked={fill === 'on'} onChange={(on) => setFill(on ? 'on' : 'off')} label={t('bible.fillBefore')} />
        </div>
      </Card>

      {undo && (
        <div role="status" className="fixed inset-x-2 bottom-[calc(4rem+env(safe-area-inset-bottom))] z-30 mx-auto flex max-w-xl items-center gap-2 rounded-2xl bg-slate-900 py-2 pr-2 pl-4 text-white shadow-xl lg:bottom-4">
          <span className="min-w-0 flex-1 text-sm">{t(undo.before ? 'bible.markedBefore' : undo.read ? 'bible.markedCount' : 'bible.unmarkedCount', { count: undo.chapters.length })}</span>
          <Button
            className="min-h-11"
            onClick={() => {
              mark.mutate({ chapters: undo.chapters, read: !undo.read })
              setUndo(null)
            }}
          >
            <Undo2 size={16} /> {t('bible.undo')}
          </Button>
          <button type="button" onClick={() => setUndo(null)} className="flex h-11 w-9 items-center justify-center text-slate-300 hover:text-white" aria-label={t('common.close')}>
            <X size={18} />
          </button>
        </div>
      )}
      {jumping && (
        <PlanJump
          weeks={weeks}
          byWeek={byWeek}
          selected={part.from}
          read={read}
          onPick={(next) => {
            setJumping(false)
            go(next)
          }}
          onClose={() => setJumping(false)}
        />
      )}
      {commenting && <CommentFlow suggested={chapters} translation={translation} onClose={() => setCommenting(false)} />}
    </div>
  )
}
