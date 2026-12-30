import { TriangleAlert } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import type { BibleChapter } from './bibleApi'

/** Co má člověk vědět, než začne vybírat verše: jiné číslování a u ČSP i to, že text je z jiného překladu. */
export function ChapterNotes({ chapter }: { chapter: BibleChapter }) {
  const { t } = useTranslation()
  const notes = [...(chapter.translation === 'csp' ? [t('bible.cspText')] : []), ...chapter.notes]
  if (notes.length === 0) return null
  return (
    <div className="mb-3 space-y-1.5 rounded-xl bg-amber-50 p-3 text-sm text-amber-900">
      {notes.map((note) => (
        <p key={note} className="flex gap-2">
          <TriangleAlert size={16} className="mt-0.5 shrink-0" /> <span className="min-w-0">{note}</span>
        </p>
      ))}
    </div>
  )
}
