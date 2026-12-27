import { Check, CheckCheck, ChevronLeft, ChevronRight, MessageSquareQuote } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import { Button, Card, ErrorMessage, Modal, Select, Spinner, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { chapterPath, passageLabel } from '../../lib/bible'
import { formatDayMonth } from '../../lib/labels'
import { useBooks, useMarkRead, usePlan, useTranslationChoice } from './bibleApi'
import { CommentDialog } from './CommentDialog'

/** Vlevo se odškrtává přečtené, klik na název kapitolu otevře. Komentář je schválně úplně jinde. */
function ChapterRow({ label, chapter, read, onToggle }: { label: string; chapter: string; read: boolean; onToggle: () => void }) {
  const { t } = useTranslation()
  return (
    <li className={cx('flex items-center rounded-xl border transition', read ? 'border-emerald-200 bg-emerald-50' : 'border-slate-200 bg-white')}>
      <button type="button" role="checkbox" aria-checked={read} aria-label={t('bible.markRead', { chapter: label })} onClick={onToggle} className="flex h-12 w-11 shrink-0 items-center justify-center">
        <span className={cx('flex h-6 w-6 items-center justify-center rounded-full border-2', read ? 'border-emerald-600 bg-emerald-600 text-white' : 'border-slate-300 bg-white')}>
          {read && <Check size={15} strokeWidth={3} />}
        </span>
      </button>
      <Link to={chapterPath(chapter)} className="flex min-h-12 min-w-0 flex-1 items-center justify-between gap-1 pr-2 hover:text-indigo-700">
        <span className={cx('min-w-0 text-sm font-medium break-words sm:text-base', read && 'text-emerald-900')}>{label}</span>
        <ChevronRight size={17} className="hidden shrink-0 text-slate-400 sm:block" />
      </Link>
    </li>
  )
}

/** Komentář k několika kapitolám týdne: na začátku není vybrané nic, ať se neposílá, co člověk nechtěl. */
function ChooseChapters({ chapters, label, onChoose, onClose }: { chapters: string[]; label: (c: string) => string; onChoose: (chapters: string[]) => void; onClose: () => void }) {
  const { t } = useTranslation()
  const [chosen, setChosen] = useState<string[]>([])
  return (
    <Modal
      title={t('bible.chooseTitle')}
      onClose={onClose}
      footer={
        <Button disabled={chosen.length === 0 || chosen.length > 20} onClick={() => onChoose(chapters.filter((c) => chosen.includes(c)))}>
          {t('bible.chooseNext', { count: chosen.length })}
        </Button>
      }
    >
      <p className="mb-3 text-sm text-slate-600">{t('bible.chooseText')}</p>
      <div className="grid grid-cols-2 gap-x-3">
        {chapters.map((c) => (
          <label key={c} className="flex min-h-11 cursor-pointer items-center gap-2 text-sm">
            <input type="checkbox" className="h-5 w-5" checked={chosen.includes(c)} onChange={(e) => setChosen(e.target.checked ? [...chosen, c] : chosen.filter((x) => x !== c))} />
            {label(c)}
          </label>
        ))}
      </div>
    </Modal>
  )
}

export function PlanPage() {
  const { t } = useTranslation()
  const [params, setParams] = useSearchParams()
  const plan = usePlan(Number(params.get('year')) || null)
  const books = useBooks()
  const mark = useMarkRead(plan.data?.year)
  const [translation] = useTranslationChoice()
  const [choosing, setChoosing] = useState(false)
  const [comment, setComment] = useState<string[] | null>(null)

  if (plan.error ?? books.error) return <ErrorMessage error={plan.error ?? books.error} />
  if (!plan.data || !books.data) return <Spinner />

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

  return (
    <div className="space-y-4">
      <Card>
        <h2 className="text-lg font-semibold">{t('bible.planTitle', { year })}</h2>
        <p className="mt-1 text-sm text-slate-600">{t('bible.planText')}</p>
        <p className="mt-1 text-sm text-slate-600">{t('bible.planOther')}</p>
        <div className="mt-3 flex items-center gap-3">
          <div className="h-2.5 flex-1 overflow-hidden rounded-full bg-slate-100" role="progressbar" aria-valuenow={percent} aria-valuemin={0} aria-valuemax={100}>
            <div className="h-full rounded-full bg-emerald-500 transition-all" style={{ width: `${percent}%` }} />
          </div>
          <span className="text-sm whitespace-nowrap text-slate-600">{t('bible.progress', { read: read.size, total })}</span>
        </div>
      </Card>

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
                  <ChapterRow key={c} chapter={c} label={label(c)} read={read.has(c)} onToggle={() => mark.mutate({ chapters: [c], read: !read.has(c) })} />
                ))}
              </ul>
            </section>
          ))}
        </div>

        <div className="mt-5 flex flex-wrap gap-2 border-t border-slate-100 pt-4">
          <Button variant={weekDone ? 'secondary' : 'primary'} disabled={weekDone} onClick={() => mark.mutate({ chapters, read: true })}>
            <Check size={16} /> {t(weekDone ? 'bible.weekDone' : 'bible.markWeek')}
          </Button>
          <Button variant="secondary" onClick={() => setChoosing(true)}>
            <MessageSquareQuote size={16} /> {t('bible.weekComment')}
          </Button>
          {number > 1 && upToHere.some((c) => !read.has(c)) && (
            <Button variant="ghost" onClick={() => confirm(t('bible.upToHereConfirm', { week: number })) && mark.mutate({ chapters: upToHere, read: true })}>
              <CheckCheck size={16} /> {t('bible.upToHere')}
            </Button>
          )}
        </div>
      </Card>

      <label className="flex items-center justify-end gap-2 text-sm text-slate-600">
        {t('bible.year')}
        <Select className="max-w-28" value={year} onChange={(e) => go(null, Number(e.target.value))}>
          {[currentYear - 1, currentYear, currentYear + 1].map((y) => (
            <option key={y}>{y}</option>
          ))}
        </Select>
      </label>

      {choosing && (
        <ChooseChapters
          chapters={chapters}
          label={label}
          onClose={() => setChoosing(false)}
          onChoose={(chosen) => {
            setChoosing(false)
            setComment(chosen)
          }}
        />
      )}
      {comment && <CommentDialog passages={comment} translation={translation} onClose={() => setComment(null)} />}
    </div>
  )
}
