import { useMutation, useQueryClient } from '@tanstack/react-query'
import { RotateCcw, Sparkles, X } from 'lucide-react'
import { Fragment, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { Button, CopyButton, ErrorMessage, Input, Modal, Spinner, Success, cx } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { isWholeBook, passageLabel, versesOf } from '../../lib/bible'
import { type Inline, parseMarkdown } from '../../lib/markdown'
import { type BibleComment, lengths, translationName, useBooks, useChapter, useCommentKey, useRemembered } from './bibleApi'
import { KeyHelp } from './KeyHelp'

const InlineText = ({ parts }: { parts: Inline[] }) => (
  <>
    {parts.map((part, i) => (
      <Fragment key={i}>{part.style === 'bold' ? <strong>{part.text}</strong> : part.style === 'italic' ? <em>{part.text}</em> : part.text}</Fragment>
    ))}
  </>
)

export function CommentText({ text }: { text: string }) {
  return (
    <div className="space-y-3 leading-relaxed text-slate-800">
      {parseMarkdown(text).map((block, i) => {
        if (block.type === 'heading') return <h3 key={i} className="pt-1 font-semibold text-slate-900"><InlineText parts={block.content} /></h3>
        if (block.type === 'paragraph') return <p key={i}><InlineText parts={block.content} /></p>
        const List = block.ordered ? 'ol' : 'ul'
        return (
          <List key={i} className={cx('space-y-1 pl-5', block.ordered ? 'list-decimal' : 'list-disc')}>
            {block.items.map((item, j) => <li key={j}><InlineText parts={item} /></li>)}
          </List>
        )
      })}
    </div>
  )
}

/** Ukázka jednoho vybraného místa – ať je před odesláním jasné, k čemu komentář bude. */
function Preview({ passage, translation }: { passage: string; translation: string }) {
  const { t } = useTranslation()
  const [chapter, selected] = passage.split(':')
  const text = useChapter(translation, chapter)
  if (!text.data) return <p className="text-sm text-slate-500">{text.error ? '' : '…'}</p>
  const numbers = selected ? versesOf(selected) : null
  const verses = numbers ? text.data.verses.filter((v) => numbers.includes(v.number)) : text.data.verses
  return (
    // Vybrané verše celé: tohle je přesně to, co dostane AI.
    <p className={cx('text-sm text-slate-600', !numbers && 'line-clamp-3')}>
      {!numbers && <span className="font-medium">{t('bible.wholeChapter', { count: verses.length })} </span>}
      {(numbers ? verses : verses.slice(0, 8)).map((v) => (
        <Fragment key={v.number}>
          <sup className="mr-0.5 text-slate-400">{v.number}</sup>
          {v.text}{' '}
        </Fragment>
      ))}
    </p>
  )
}

/** Potvrzení → psaní → hotový komentář. Nic se neodešle, dokud člověk nevidí, co má vybrané, a nepotvrdí to. */
export function CommentDialog({ passages: initial, translation, onClose }: { passages: string[]; translation: string; onClose: (written: boolean) => void }) {
  const { t } = useTranslation()
  const books = useBooks(translation).data ?? []
  const key = useCommentKey()
  const queryClient = useQueryClient()
  const [passages, setPassages] = useState(initial)
  const [length, setLength] = useRemembered('chrm.bible.length', 'para', lengths)
  const [focus, setFocus] = useState('')
  const write = useMutation({
    mutationFn: (again: boolean) => api.post<BibleComment>('/api/bible/comments', { passages, translation, length, focus: focus.trim() || null, again }),
    onSettled: () => Promise.all([['bible', 'comments'], ['bible', 'key']].map((queryKey) => queryClient.invalidateQueries({ queryKey }))),
  })
  const label = (p: string) => passageLabel(p, books, currentLanguage())
  const comment = write.data
  // Během psaní dialog nezavírat omylem klepnutím vedle – odpověď se stejně zaplatí a uloží.
  const close = () => !write.isPending && onClose(!!comment)

  if (comment && !write.isPending) {
    return (
      <Modal
        wide
        title={comment.label}
        onClose={close}
        footer={
          <>
            <CopyButton text={`${comment.label}\n\n${comment.text}`} />
            <Button onClick={close}>{t('bible.done')}</Button>
          </>
        }
      >
        {comment.existing && (
          <div className="mb-4 space-y-2">
            <Success>{t('bible.existing')}</Success>
            <Button variant="ghost" onClick={() => write.mutate(true)}>
              <RotateCcw size={16} /> {t('bible.again')}
            </Button>
          </div>
        )}
        <CommentText text={comment.text} />
        <p className="mt-4 text-xs text-slate-500">{t('bible.aiNote')}</p>
      </Modal>
    )
  }

  const source = key.data?.source
  const canWrite = source === 'own' || (source === 'shared' && key.data!.remainingToday! > 0)
  return (
    <Modal
      wide
      title={t('bible.confirmTitle')}
      onClose={close}
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={write.isPending}>
            {t('common.cancel')}
          </Button>
          <Button disabled={!canWrite || passages.length === 0 || write.isPending} onClick={() => write.mutate(false)}>
            <Sparkles size={16} /> {t('bible.send')}
          </Button>
        </>
      }
    >
      {write.isPending ? (
        <div className="py-6 text-center">
          <Spinner />
          <p className="font-medium">{t('bible.writing')}</p>
          <p className="text-sm text-slate-500">{t('bible.writingHint')}</p>
        </div>
      ) : (
        <div className="space-y-5">
          <section>
            <h3 className="mb-2 text-sm font-semibold text-slate-700">{t('bible.selected', { count: passages.length })} · {translationName(translation)}</h3>
            {translation === 'csp' && !passages.some(isWholeBook) && <p className="mb-2 text-sm text-amber-900">{t('bible.cspText')}</p>}
            <ul className="space-y-2">
              {passages.map((p) => (
                <li key={p} className="flex items-start gap-2 rounded-xl border border-indigo-200 bg-indigo-50/60 p-3">
                  <div className="min-w-0 flex-1">
                    <p className="font-semibold text-indigo-900">{label(p)}</p>
                    {isWholeBook(p) ? <p className="text-sm text-slate-600">{t('bible.bookText')}</p> : <Preview passage={p} translation={translation} />}
                  </div>
                  {passages.length > 1 && (
                    <button type="button" onClick={() => setPassages(passages.filter((x) => x !== p))} className="rounded-lg p-2 text-slate-500 hover:bg-white" aria-label={`${t('common.remove')}: ${label(p)}`}>
                      <X size={18} />
                    </button>
                  )}
                </li>
              ))}
            </ul>
          </section>

          <section>
            <h3 className="mb-2 text-sm font-semibold text-slate-700">{t('bible.length')}</h3>
            <div className="grid grid-cols-2 gap-2">
              {lengths.map((l) => (
                <button
                  key={l}
                  type="button"
                  aria-pressed={length === l}
                  onClick={() => setLength(l)}
                  className={cx('min-h-14 rounded-xl border px-2 text-sm font-medium', length === l ? 'border-indigo-500 bg-indigo-50 text-indigo-700' : 'border-slate-200 hover:border-slate-300')}
                >
                  {t(`bible.lengths.${l}`)} <span className="block text-xs font-normal text-slate-500">{t(`bible.lengthHint.${l}`)}</span>
                </button>
              ))}
            </div>
          </section>

          <label className="block">
            <span className="mb-1 block text-sm font-semibold text-slate-700">{t('bible.focus')}</span>
            <Input value={focus} maxLength={300} placeholder={t('bible.focusHint')} onChange={(e) => setFocus(e.target.value)} />
          </label>

          {source === 'none' && <KeyHelp />}
          {source === 'own' && <p className="text-xs text-slate-500">{t(key.data!.provider === 'claude' ? 'bible.ownClaude' : 'bible.ownGemini')}</p>}
          {source === 'shared' && <p className="text-xs text-slate-500">{t('bible.shared', { count: key.data!.remainingToday! })}</p>}
          {source === 'shared' && key.data!.remainingToday === 0 && <KeyHelp />}
          <ErrorMessage error={key.error ?? write.error} />
        </div>
      )}
    </Modal>
  )
}
