import { cx } from '../../components/ui'
import type { BibleChapter } from './bibleApi'

/** Verše, které se vybírají klepnutím – stejné ve čtečce i při výběru ke komentáři. */
export function VerseList({ verses, selected, onToggle, compact }: { verses: BibleChapter['verses']; selected: number[]; onToggle: (verse: number) => void; compact?: boolean }) {
  return (
    <div className={cx('space-y-0.5', compact ? 'text-sm' : 'text-[17px] leading-relaxed')}>
      {verses.map((verse) => {
        const on = selected.includes(verse.number)
        return (
          <button
            key={verse.number}
            type="button"
            aria-pressed={on}
            onClick={() => onToggle(verse.number)}
            className={cx('block w-full rounded-lg px-2 text-left transition', compact ? 'py-2' : 'py-1', on ? 'bg-indigo-100 text-indigo-950' : 'hover:bg-slate-50')}
          >
            <sup className={cx('mr-1.5 text-xs font-semibold', on ? 'text-indigo-700' : 'text-slate-400')}>{verse.number}</sup>
            {verse.text}
            {verse.source && <span className="ml-1.5 text-xs text-slate-500">({verse.source})</span>}
          </button>
        )
      })}
    </div>
  )
}
