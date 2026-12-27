import { ArrowLeft, Check, ChevronLeft, ChevronRight, MessageSquareQuote } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { Button, Card, ErrorMessage, Select, Spinner, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { chapterFromPath, chapterPath, neighbours, passageCode, passageLabel, splitChapter } from '../../lib/bible'
import { translations, useBooks, useChapter, useComments, useMarkRead, usePlan, useTranslationChoice } from './bibleApi'
import { CommentCard } from './CommentsPage'
import { CommentDialog } from './CommentDialog'

export function ChapterPage() {
  const chapter = chapterFromPath(useParams().chapter ?? '')
  // Nová kapitola = nový začátek, výběr veršů se nepřenáší.
  return <Chapter key={chapter} chapter={chapter} />
}

function Chapter({ chapter }: { chapter: string }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const [translation, setTranslation] = useTranslationChoice()
  const text = useChapter(translation, chapter)
  const books = useBooks()
  const plan = usePlan(null)
  const comments = useComments()
  const mark = useMarkRead(plan.data?.year)
  const [selected, setSelected] = useState<number[]>([])
  const [comment, setComment] = useState<string | null>(null)

  useEffect(() => window.scrollTo(0, 0), [])

  if (books.error) return <ErrorMessage error={books.error} />
  if (!books.data) return <Spinner />
  const [bookId, number] = splitChapter(chapter)
  const book = books.data.find((b) => b.id === bookId)
  const { previous, next } = neighbours(chapter, books.data)
  const label = (p: string) => passageLabel(p, books.data, currentLanguage())
  const isRead = plan.data?.read.includes(chapter) ?? false
  const mine = (comments.data ?? []).filter((c) => c.passages.some((p) => p.split(':')[0] === chapter))
  const selection = passageCode(chapter, selected)

  return (
    <div className={cx('mx-auto max-w-2xl space-y-4', selected.length > 0 && 'pb-20')}>
      <Link to="/reading" className="inline-flex min-h-11 items-center gap-1.5 text-sm font-medium text-indigo-700">
        <ArrowLeft size={17} /> {t('bible.toPlan')}
      </Link>

      <div className="grid grid-cols-[minmax(0,1fr)_5rem] gap-2 sm:grid-cols-[minmax(0,1fr)_5rem_14rem]">
        <Select aria-label={t('bible.book')} value={bookId} onChange={(e) => navigate(chapterPath(`${e.target.value}.1`))}>
          {books.data.map((b) => (
            <option key={b.id} value={b.id}>
              {b.name}
            </option>
          ))}
        </Select>
        <Select aria-label={t('bible.chapter')} value={number} onChange={(e) => navigate(chapterPath(`${bookId}.${e.target.value}`))}>
          {Array.from({ length: book?.chapters ?? 0 }, (_, i) => (
            <option key={i + 1}>{i + 1}</option>
          ))}
        </Select>
        <Select className="col-span-2 sm:col-span-1" aria-label={t('bible.translation')} value={translation} onChange={(e) => setTranslation(e.target.value)}>
          {translations.map((tr) => (
            <option key={tr.id} value={tr.id}>
              {tr.name}
            </option>
          ))}
        </Select>
      </div>

      <Card>
        <h1 className="mb-1 text-2xl font-bold tracking-tight">{label(chapter)}</h1>
        <p className="mb-4 text-sm text-slate-500">{t('bible.tapVerses')}</p>
        <ErrorMessage error={text.error} />
        {text.isLoading && <Spinner />}
        <div className="space-y-0.5 text-[17px] leading-relaxed">
          {text.data?.verses.map((verse) => {
            const on = selected.includes(verse.number)
            return (
              <button
                key={verse.number}
                type="button"
                aria-pressed={on}
                onClick={() => setSelected((all) => (all.includes(verse.number) ? all.filter((n) => n !== verse.number) : [...all, verse.number]))}
                className={cx('block w-full rounded-lg px-2 py-1 text-left transition', on ? 'bg-indigo-100 text-indigo-950' : 'hover:bg-slate-50')}
              >
                <sup className={cx('mr-1.5 text-xs font-semibold', on ? 'text-indigo-700' : 'text-slate-400')}>{verse.number}</sup>
                {verse.text}
              </button>
            )
          })}
        </div>

        {text.data && (
          <div className="mt-5 flex flex-wrap gap-2 border-t border-slate-100 pt-4">
            <Button className={cx('min-h-11', isRead && 'bg-emerald-600 hover:bg-emerald-700')} aria-pressed={isRead} disabled={!plan.data} onClick={() => mark.mutate({ chapters: [chapter], read: !isRead })}>
              <Check size={17} /> {t(isRead ? 'bible.isRead' : 'bible.read')}
            </Button>
            <Button variant="secondary" className="min-h-11" onClick={() => setComment(chapter)}>
              <MessageSquareQuote size={17} /> {t('bible.chapterComment')}
            </Button>
          </div>
        )}
        <ErrorMessage error={mark.error} />
      </Card>

      <div className="flex justify-between gap-2">
        {previous ? (
          <Link to={chapterPath(previous)} className="inline-flex min-h-11 items-center gap-1 text-sm font-medium text-indigo-700">
            <ChevronLeft size={18} /> {label(previous)}
          </Link>
        ) : (
          <span />
        )}
        {next && (
          <Link to={chapterPath(next)} className="inline-flex min-h-11 items-center gap-1 text-sm font-medium text-indigo-700">
            {label(next)} <ChevronRight size={18} />
          </Link>
        )}
      </div>

      {mine.length > 0 && (
        <section className="space-y-2">
          <h2 className="font-semibold">{t('bible.myForChapter')}</h2>
          {mine.map((c) => (
            <CommentCard key={c.id} comment={c} />
          ))}
        </section>
      )}

      <p className="text-xs text-slate-500">{t(`bible.source.${translation}`)}</p>

      {selected.length > 0 && !comment && (
        <div className="fixed inset-x-2 bottom-[calc(4rem+env(safe-area-inset-bottom))] z-30 mx-auto flex max-w-xl items-center gap-2 rounded-2xl bg-slate-900 py-2 pr-2 pl-4 text-white shadow-xl lg:bottom-4">
          <span className="min-w-0 flex-1 truncate text-sm font-medium">{label(selection)}</span>
          <button type="button" onClick={() => setSelected([])} className="min-h-11 rounded-xl px-3 text-sm text-slate-300 hover:text-white">
            {t('bible.clear')}
          </button>
          <Button className="min-h-11" onClick={() => setComment(selection)}>
            <MessageSquareQuote size={16} /> {t('bible.comment')}
          </Button>
        </div>
      )}
      {comment && (
        <CommentDialog
          passages={[comment]}
          translation={translation}
          onClose={(written) => {
            setComment(null)
            // Po odeslání výběr zmizí, ať se podruhé nepošle omylem.
            if (written) setSelected([])
          }}
        />
      )}
    </div>
  )
}
