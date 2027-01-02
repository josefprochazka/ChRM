import { Check, ChevronDown, Plus } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Button, ErrorMessage, Modal, Select, Spinner, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { type BibleBook, chapterRange, passageCode, passageLabel, splitChapter, toggleVerse } from '../../lib/bible'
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

function BookSelect({ books, value, onChange }: { books: BibleBook[]; value: string; onChange: (book: string) => void }) {
  const { t } = useTranslation()
  return (
    <Select aria-label={t('bible.book')} value={value} onChange={(e) => onChange(e.target.value)}>
      {books.map((b) => (
        <option key={b.id} value={b.id}>
          {b.name}
        </option>
      ))}
    </Select>
  )
}

/** Přidat jednu kapitolu, nebo rovnou několik za sebou (od–do). */
function AddChapters({ books, startBook, max, onAdd }: { books: BibleBook[]; startBook: string; max: number; onAdd: (chapters: string[]) => void }) {
  const { t } = useTranslation()
  const [book, setBook] = useState(startBook)
  const [from, setFrom] = useState(1)
  const [to, setTo] = useState(1)
  const count = books.find((b) => b.id === book)?.chapters ?? 0
  const last = Math.min(count, from + max - 1)
  const number = (label: string, value: number, first: number, end: number, onChange: (value: number) => void) => (
    <label className="flex min-w-0 items-center gap-2 text-sm text-slate-600">
      {label}
      <Select aria-label={label} value={value} onChange={(e) => onChange(Number(e.target.value))}>
        {Array.from({ length: end - first + 1 }, (_, i) => (
          <option key={first + i}>{first + i}</option>
        ))}
      </Select>
    </label>
  )
  return (
    <div className="mt-4 border-t border-slate-100 pt-4">
      <p className="mb-2 text-sm font-semibold text-slate-700">{t('bible.addChapters')}</p>
      <div className="space-y-2">
        <BookSelect
          books={books}
          value={book}
          onChange={(next) => {
            setBook(next)
            setFrom(1)
            setTo(1)
          }}
        />
        <div className="grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto] gap-2">
          {number(t('bible.from'), from, 1, count, (next) => {
            setFrom(next)
            setTo(Math.min(count, next + max - 1, Math.max(next, to)))
          })}
          {number(t('bible.to'), to, from, last, setTo)}
          <Button variant="secondary" className="min-h-11" onClick={() => onAdd(chapterRange(book, from, to))}>
            <Plus size={16} /> {t('bible.add')}
          </Button>
        </div>
      </div>
    </div>
  )
}

/** Výběr, k čemu komentář bude: kapitoly celé, nebo jen verše. Na začátku není vybrané nic, ať se neposílá, co člověk nechtěl. */
export function ChoosePassages({ suggested, translation, title, intro, max = 30, allowBook, onChoose, onClose }: {
  suggested: string[]
  translation: string
  title: string
  intro: string
  max?: number
  /** Nabídnout i celou knihu (jen u komentářů). */
  allowBook?: boolean
  onChoose: (passages: string[]) => void
  onClose: () => void
}) {
  const { t } = useTranslation()
  const books = useBooks(translation)
  const [chapters, setChapters] = useState(suggested)
  const [chosen, setChosen] = useState<Chosen>({})
  const [open, setOpen] = useState<string | null>(null)
  const startBook = suggested[0] ? splitChapter(suggested[0])[0] : 'JHN'
  const [wholeBook, setWholeBook] = useState(false)
  const [book, setBook] = useState(startBook)
  const passages = wholeBook ? [book] : chapters.filter((c) => c in chosen).map((c) => passageCode(c, chosen[c] ?? []))
  const allChosen = chapters.every((c) => c in chosen)
  const label = (p: string) => passageLabel(p, books.data ?? [], currentLanguage())

  /** Přidá celé kapitoly k výběru; kde už jsou vybrané jen verše, zůstanou. */
  const choose = (more: string[]) => setChosen((all) => ({ ...Object.fromEntries(more.map((c) => [c, null])), ...all }))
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
      {allowBook && (
        <div className="mb-3 flex rounded-xl bg-slate-200/70 p-1">
          {[false, true].map((whole) => (
            <button
              key={String(whole)}
              type="button"
              aria-pressed={wholeBook === whole}
              onClick={() => setWholeBook(whole)}
              className={cx('min-h-11 flex-1 rounded-lg px-2 text-sm font-medium', wholeBook === whole ? 'bg-white text-indigo-700 shadow-sm' : 'text-slate-600')}
            >
              {t(whole ? 'bible.modeBook' : 'bible.modeChapters')}
            </button>
          ))}
        </div>
      )}
      <p className="mb-3 text-sm text-slate-600">{wholeBook ? t('bible.bookText') : `${intro} ${t('bible.numberingOf', { name: translationName(translation) })}`}</p>
      {books.error ? (
        <ErrorMessage error={books.error} />
      ) : !books.data ? (
        <Spinner />
      ) : wholeBook ? (
        <BookSelect books={books.data} value={book} onChange={setBook} />
      ) : (
        <>
          {chapters.length > 1 && (
            <div className="mb-2 flex justify-end">
              <Button variant="ghost" onClick={() => (allChosen ? setChosen({}) : choose(chapters))}>
                {t(allChosen ? 'bible.chooseNone' : 'bible.chooseAll')}
              </Button>
            </div>
          )}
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
          {passages.length > max && <p className="mt-3 text-sm font-medium text-rose-700">{t('bible.tooMany', { max, count: passages.length })}</p>}
          <AddChapters
            books={books.data}
            startBook={startBook}
            max={max}
            onAdd={(more) => {
              setChapters([...chapters, ...more.filter((c) => !chapters.includes(c))])
              choose(more)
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
    <ChoosePassages allowBook title={t('bible.chooseTitle')} intro={t('bible.chooseText')} suggested={suggested} translation={translation} onChoose={setPassages} onClose={onClose} />
  )
}
