import { Check, ChevronDown, Plus } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Button, ErrorMessage, Modal, Select, Spinner, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { type BibleBook, passageCode, passageLabel, toggleVerse } from '../../lib/bible'
import { translationName, useBooks, useChapter } from './bibleApi'
import { ChapterNotes } from './ChapterNotes'
import { CommentDialog } from './CommentDialog'
import { VerseList } from './VerseList'

/** null = celá kapitola, jinak vybrané verše. */
type Chosen = Record<string, number[] | null>

function Verses({ chapter, translation, selected, onToggle }: { chapter: string; translation: string; selected: number[]; onToggle: (verse: number) => void }) {
  const text = useChapter(translation, chapter)
  if (text.error) return <ErrorMessage error={text.error} />
  if (!text.data) return <Spinner />
  return (
    <>
      <ChapterNotes chapter={text.data} />
      <VerseList compact verses={text.data.verses} selected={selected} onToggle={onToggle} />
    </>
  )
}

function OtherChapter({ books, onAdd }: { books: BibleBook[]; onAdd: (chapter: string) => void }) {
  const { t } = useTranslation()
  const [book, setBook] = useState('JHN')
  const [number, setNumber] = useState(1)
  return (
    <div className="mt-4 border-t border-slate-100 pt-4">
      <p className="mb-2 text-sm font-semibold text-slate-700">{t('bible.otherChapter')}</p>
      <div className="grid grid-cols-[minmax(0,1fr)_4.5rem_auto] gap-2">
        <Select
          aria-label={t('bible.book')}
          value={book}
          onChange={(e) => {
            setBook(e.target.value)
            setNumber(1)
          }}
        >
          {books.map((b) => (
            <option key={b.id} value={b.id}>
              {b.name}
            </option>
          ))}
        </Select>
        <Select aria-label={t('bible.chapter')} value={number} onChange={(e) => setNumber(Number(e.target.value))}>
          {Array.from({ length: books.find((b) => b.id === book)?.chapters ?? 0 }, (_, i) => (
            <option key={i + 1}>{i + 1}</option>
          ))}
        </Select>
        <Button variant="secondary" className="min-h-11" onClick={() => onAdd(`${book}.${number}`)}>
          <Plus size={16} /> {t('bible.add')}
        </Button>
      </div>
    </div>
  )
}

/** Výběr, k čemu komentář bude: kapitoly celé, nebo jen verše. Na začátku není vybrané nic, ať se neposílá, co člověk nechtěl. */
export function ChoosePassages({ suggested, translation, title, intro, max = 20, onChoose, onClose }: {
  suggested: string[]
  translation: string
  title: string
  intro: string
  max?: number
  onChoose: (passages: string[]) => void
  onClose: () => void
}) {
  const { t } = useTranslation()
  const books = useBooks(translation)
  const [chapters, setChapters] = useState(suggested)
  const [chosen, setChosen] = useState<Chosen>({})
  const [open, setOpen] = useState<string | null>(null)
  const passages = chapters.filter((c) => c in chosen).map((c) => passageCode(c, chosen[c] ?? []))
  const label = (p: string) => passageLabel(p, books.data ?? [], currentLanguage())

  const without = (all: Chosen, chapter: string): Chosen => Object.fromEntries(Object.entries(all).filter(([c]) => c !== chapter))
  const toggleChapter = (chapter: string) => setChosen((all) => (chapter in all ? without(all, chapter) : { ...all, [chapter]: null }))
  const toggle = (chapter: string, verse: number) =>
    setChosen((all) => {
      const verses = toggleVerse(all[chapter] ?? [], verse)
      return verses.length ? { ...all, [chapter]: verses } : without(all, chapter)
    })

  return (
    <Modal
      wide
      title={title}
      onClose={onClose}
      footer={
        <Button className="min-h-11 w-full sm:w-auto" disabled={passages.length === 0 || passages.length > max} onClick={() => onChoose(passages)}>
          {t('bible.chooseNext', { count: passages.length })}
        </Button>
      }
    >
      <p className="mb-3 text-sm text-slate-600">
        {intro} {t('bible.numberingOf', { name: translationName(translation) })}
      </p>
      {!books.data ? (
        <Spinner />
      ) : (
        <>
          <ul className="space-y-2">
            {chapters.map((c) => {
              const on = c in chosen
              return (
                <li key={c} className={cx('rounded-xl border', on ? 'border-indigo-400 bg-indigo-50/60' : 'border-slate-200')}>
                  <div className="flex items-center">
                    <button type="button" role="checkbox" aria-checked={on} onClick={() => toggleChapter(c)} className="flex min-h-12 min-w-0 flex-1 items-center gap-3 px-3 text-left">
                      <span className={cx('flex h-6 w-6 shrink-0 items-center justify-center rounded-md border-2', on ? 'border-indigo-600 bg-indigo-600 text-white' : 'border-slate-300 bg-white')}>
                        {on && <Check size={15} strokeWidth={3} />}
                      </span>
                      <span className="min-w-0 font-medium break-words">{label(passageCode(c, chosen[c] ?? []))}</span>
                    </button>
                    <button type="button" aria-expanded={open === c} onClick={() => setOpen(open === c ? null : c)} className="flex min-h-12 items-center gap-1 px-3 text-sm font-medium text-indigo-700">
                      {t('bible.onlyVerses')} <ChevronDown size={16} className={cx('transition', open === c && 'rotate-180')} />
                    </button>
                  </div>
                  {open === c && (
                    <div className="rounded-b-xl border-t border-slate-200 bg-white p-2">
                      <Verses chapter={c} translation={translation} selected={chosen[c] ?? []} onToggle={(verse) => toggle(c, verse)} />
                    </div>
                  )}
                </li>
              )
            })}
          </ul>
          <OtherChapter
            books={books.data}
            onAdd={(chapter) => {
              if (!chapters.includes(chapter)) setChapters([...chapters, chapter])
              if (!(chapter in chosen)) setChosen({ ...chosen, [chapter]: null })
            }}
          />
        </>
      )}
    </Modal>
  )
}

/** Vybrat → zkontrolovat → napsat. Po zavření se výběr zahodí, další komentář začíná od nuly. */
export function CommentFlow({ suggested, translation, onClose }: { suggested: string[]; translation: string; onClose: () => void }) {
  const { t } = useTranslation()
  const [passages, setPassages] = useState<string[] | null>(null)
  return passages ? (
    <CommentDialog passages={passages} translation={translation} onClose={onClose} />
  ) : (
    <ChoosePassages title={t('bible.chooseTitle')} intro={t('bible.chooseText')} suggested={suggested} translation={translation} onChoose={setPassages} onClose={onClose} />
  )
}
