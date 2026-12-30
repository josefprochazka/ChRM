import { Check } from 'lucide-react'
import { useEffect, useRef } from 'react'
import { useTranslation } from 'react-i18next'
import { Modal, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { formatDayMonth, todayIso } from '../../lib/labels'
import type { PlanWeek } from './bibleApi'

interface PlanJumpProps {
  weeks: PlanWeek[]
  byWeek: boolean
  /** První den právě zobrazeného dne nebo týdne. */
  selected: string
  read: Set<string>
  /** Pořadí dne nebo týdne v roce (od 1). */
  onPick: (number: number) => void
  onClose: () => void
}

/** Měsíc, do kterého týden patří: rozhoduje čtvrtek, stejně jako u čísla týdne. */
const monthOf = (week: PlanWeek) => Number(week.days[3].date.slice(5, 7))

/** Celý rok najednou: klepnutím se skočí na kterýkoli týden nebo den, měsíce dole seznam posunou. */
export function PlanJump({ weeks, byWeek, selected, read, onPick, onClose }: PlanJumpProps) {
  const { t } = useTranslation()
  const rows = useRef<Record<number, HTMLLIElement | null>>({})
  const today = todayIso()
  const start = weeks.find((w) => w.from <= selected && selected <= w.to)?.number ?? 1
  useEffect(() => {
    rows.current[start]?.scrollIntoView({ block: 'center' })
  }, [start])

  const month = new Intl.DateTimeFormat(currentLanguage(), { month: 'short' })
  const isDone = (days: PlanWeek['days']) => days.every((d) => [...d.newTestament, ...d.oldTestament].every((c) => read.has(c)))
  const look = (done: boolean, active: boolean, now: boolean) =>
    cx(
      'rounded-lg border text-sm transition',
      done ? 'bg-emerald-50 text-emerald-900' : 'bg-white hover:bg-slate-50',
      active ? 'border-indigo-600 ring-2 ring-indigo-600' : now ? 'border-indigo-400' : 'border-slate-200',
      now && 'font-bold text-indigo-700',
    )

  return (
    <Modal
      title={t(byWeek ? 'bible.byWeek.jump' : 'bible.byDay.jump')}
      onClose={onClose}
      footer={
        <div className="grid w-full grid-cols-6 gap-1">
          {Array.from({ length: 12 }, (_, i) => (
            <button
              key={i}
              type="button"
              onClick={() => rows.current[weeks.find((w) => monthOf(w) === i + 1)?.number ?? 1]?.scrollIntoView({ block: 'start' })}
              className="min-h-10 rounded-lg bg-slate-100 text-sm text-slate-700 hover:bg-slate-200"
            >
              {month.format(new Date(2000, i, 1))}
            </button>
          ))}
        </div>
      }
    >
      <ul className="space-y-1.5">
        {weeks.map((week) => (
          <li
            key={week.number}
            ref={(el) => {
              rows.current[week.number] = el
            }}
            className="scroll-mt-1"
          >
            {byWeek ? (
              <button
                type="button"
                aria-current={week.number === start}
                onClick={() => onPick(week.number)}
                className={cx('flex min-h-12 w-full items-center gap-3 px-3 text-left', look(isDone(week.days), week.number === start, week.from <= today && today <= week.to))}
              >
                <span className="w-20 font-semibold">{t('bible.weekShort', { number: week.number })}</span>
                <span className="flex-1">
                  {formatDayMonth(week.from)} – {formatDayMonth(week.to)}
                </span>
                {isDone(week.days) && <Check size={17} className="text-emerald-700" />}
              </button>
            ) : (
              <div className="grid grid-cols-[1.75rem_repeat(7,minmax(0,1fr))] items-center gap-1">
                <span className="text-xs text-slate-400" title={t('bible.weekShort', { number: week.number })}>
                  {week.number}.
                </span>
                {week.days.map((day, i) => (
                  <button
                    key={day.date}
                    type="button"
                    aria-current={day.date === selected}
                    onClick={() => onPick((week.number - 1) * 7 + i + 1)}
                    className={cx('min-h-11 text-xs whitespace-nowrap', look(isDone([day]), day.date === selected, day.date === today))}
                  >
                    {formatDayMonth(day.date).replaceAll(' ', '')}
                  </button>
                ))}
              </div>
            )}
          </li>
        ))}
      </ul>
    </Modal>
  )
}
