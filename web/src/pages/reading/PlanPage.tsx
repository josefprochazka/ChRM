import { BookOpen, Check, CheckCheck, ChevronLeft, ChevronRight, MessageSquareQuote, Undo2, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import { Button, Card, ErrorMessage, Select, Spinner, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { chapterPath, passageLabel } from '../../lib/bible'
import { formatDayMonth } from '../../lib/labels'
import { translations, useBookmark, useBooks, useMarkRead, usePlan, useTranslationChoice } from './bibleApi'
import { CommentFlow } from './CommentFlow'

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
  const plan = usePlan(Number(params.get('year')) || null, translation)
  const books = useBooks(translation)
  const mark = useMarkRead(plan.data?.year, translation)
  const last = useBookmark().data?.lastChapter
  const [commenting, setCommenting] = useState(false)
  // Co přesně poslední hromadné odškrtnutí změnilo – „Vrátit zpět“ nesáhne na nic, co bylo odškrtnuté už předtím.
  const [undo, setUndo] = useState<{ chapters: string[]; read: boolean } | null>(null)

  if (plan.error ?? books.error) return <ErrorMessage error={plan.error ?? books.error} />
  // Po přepnutí Bible počkat na její plán, ať se neodškrtává podle čísel té předchozí.
  if (!plan.data || !books.data || plan.data.translation !== translation) return <Spinner />

  const { year, currentYear, currentWeek, weeks } = plan.data
  const read = new Set(plan.data.read)
  // Letos aktuální týden, v jiném roce začátek (loni konec).
  const defaultWeek = year === currentYear ? currentWeek : year < currentYear ? weeks.length : 1
  const number = Math.min(Math.max(Number(params.get('week')) || defaultWeek, 1), weeks.length)
  const week = weeks[number - 1]
  const go = (nextWeek: number | null, nextYear = year) =>
    setParams({ ...(nextYear !== currentYear && { year: String(nextYear) }), ...(nextWeek && nextWeek !== defaultWeek && { week: String(nextWeek) }) }, { replace: true })

  const label = (c: string) => passageLabel(c, books.data, currentLanguage())
  const chapters = [...week.newTestament, ...week.oldTestament]
  const upToHere = weeks.slice(0, number).flatMap((w) => [...w.newTestament, ...w.oldTestament])
  const total = weeks.reduce((sum, w) => sum + w.newTestament.length + w.oldTestament.length, 0)
  const percent = Math.floor((read.size / total) * 100)
  const weekDone = chapters.every((c) => read.has(c))
  const firstUnread = weeks.find((w) => [...w.newTestament, ...w.oldTestament].some((c) => !read.has(c)))
  const showCatchUp = year === currentYear && read.size > 0 && firstUnread && firstUnread.number < currentWeek && firstUnread.number !== number

  const markAll = (which: string[], nowRead: boolean) => {
    const changed = which.filter((c) => read.has(c) !== nowRead)
    mark.mutate({ chapters: changed, read: nowRead })
    setUndo({ chapters: changed, read: nowRead })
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
          <Button variant="ghost" className="min-h-11 min-w-11" disabled={number === 1} onClick={() => go(number - 1)} aria-label={t('bible.previousWeek')}>
            <ChevronLeft size={20} />
          </Button>
          <div className="text-center">
            <p className="text-lg font-semibold">
              {t('bible.week', { number, total: weeks.length })}
            </p>
            <p className="text-sm text-slate-500">
              {formatDayMonth(week.from)} – {formatDayMonth(week.to)}
              {year === currentYear && number === currentWeek && <span className="ml-1.5 font-medium text-indigo-700">{t('bible.thisWeek')}</span>}
            </p>
          </div>
          <Button variant="ghost" className="min-h-11 min-w-11" disabled={number === weeks.length} onClick={() => go(number + 1)} aria-label={t('bible.nextWeek')}>
            <ChevronRight size={20} />
          </Button>
        </div>

        {year === currentYear && number !== currentWeek && (
          <div className="mb-3 text-center">
            <Button variant="secondary" onClick={() => go(null)}>
              {t('bible.toThisWeek')}
            </Button>
          </div>
        )}
        {showCatchUp && (
          <button type="button" onClick={() => go(firstUnread.number)} className="mb-3 w-full rounded-xl bg-amber-50 px-3 py-2.5 text-left text-sm text-amber-900 hover:bg-amber-100">
            {t('bible.catchUp', { week: firstUnread.number })}
          </button>
        )}

        <ErrorMessage error={mark.error} />
        <div className="grid gap-5 md:grid-cols-2">
          {[
            { title: t('bible.newTestament'), items: week.newTestament },
            { title: t('bible.oldTestament'), items: week.oldTestament },
          ].map(({ title, items }) => (
            <section key={title}>
              <h3 className="mb-2 flex justify-between text-sm font-semibold text-slate-700">
                {title}
                <span className="font-normal text-slate-500">
                  {items.filter((c) => read.has(c)).length}/{items.length}
                </span>
              </h3>
              <ul className="grid grid-cols-2 gap-2 md:grid-cols-1 xl:grid-cols-2">
                {items.map((c) => (
                  <ChapterRow key={c} chapter={c} label={label(c)} read={read.has(c)} onToggle={() => {
                    setUndo(null)
                    mark.mutate({ chapters: [c], read: !read.has(c) })
                  }} />
                ))}
              </ul>
            </section>
          ))}
        </div>

        <div className="mt-5 flex flex-wrap gap-2 border-t border-slate-100 pt-4">
          <Button className="min-h-11" variant={weekDone ? 'secondary' : 'primary'} onClick={() => markAll(chapters, !weekDone)}>
            {weekDone ? <Undo2 size={16} /> : <Check size={16} />} {t(weekDone ? 'bible.unmarkWeek' : 'bible.markWeek')}
          </Button>
          <Button className="min-h-11" variant="secondary" onClick={() => setCommenting(true)}>
            <MessageSquareQuote size={16} /> {t('bible.weekComment')}
          </Button>
          {number > 1 && upToHere.some((c) => !read.has(c)) && (
            <Button className="min-h-11" variant="ghost" onClick={() => confirm(t('bible.upToHereConfirm', { week: number })) && markAll(upToHere, true)}>
              <CheckCheck size={16} /> {t('bible.upToHere')}
            </Button>
          )}
        </div>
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
              {[currentYear - 1, currentYear, currentYear + 1].map((y) => (
                <option key={y}>{y}</option>
              ))}
            </Select>
          </label>
        </div>
      </Card>

      {undo && (
        <div role="status" className="fixed inset-x-2 bottom-[calc(4rem+env(safe-area-inset-bottom))] z-30 mx-auto flex max-w-xl items-center gap-2 rounded-2xl bg-slate-900 py-2 pr-2 pl-4 text-white shadow-xl lg:bottom-4">
          <span className="min-w-0 flex-1 text-sm">{t(undo.read ? 'bible.markedCount' : 'bible.unmarkedCount', { count: undo.chapters.length })}</span>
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
      {commenting && <CommentFlow suggested={chapters} translation={translation} onClose={() => setCommenting(false)} />}
    </div>
  )
}
