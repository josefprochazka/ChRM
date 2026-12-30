import { ChevronDown, MessageSquareQuote, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation } from '../../api/hooks'
import { Button, CopyButton, Empty, ErrorMessage, Spinner, cx } from '../../components/ui'
import { formatDate } from '../../lib/labels'
import { type BibleComment, translationName, useBookmark, useCommentKey, useComments, useTranslationChoice } from './bibleApi'
import { CommentText } from './CommentDialog'
import { CommentFlow } from './CommentFlow'
import { KeyHelp } from './KeyHelp'

export function CommentCard({ comment }: { comment: BibleComment }) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)
  const remove = useApiMutation(() => api.delete(`/api/bible/comments/${comment.id}`), [['bible', 'comments']])
  return (
    <article className="rounded-2xl border border-slate-200 bg-white shadow-sm">
      <button type="button" aria-expanded={open} onClick={() => setOpen(!open)} className="flex min-h-14 w-full items-center gap-3 px-4 py-2 text-left">
        <span className="min-w-0 flex-1">
          <span className={cx('block font-semibold', !open && 'truncate')}>{comment.label}</span>
          <span className="block truncate text-xs text-slate-500">
            {formatDate(comment.createdAt)} · {translationName(comment.translation)} · {t(`bible.lengths.${comment.length}`)}
            {comment.focus && ` · ${comment.focus}`}
          </span>
        </span>
        <ChevronDown size={18} className={cx('shrink-0 text-slate-400 transition', open && 'rotate-180')} />
      </button>
      {open && (
        <div className="border-t border-slate-100 px-4 py-4">
          <CommentText text={comment.text} />
          <ErrorMessage error={remove.error} />
          <div className="mt-4 flex justify-end gap-2">
            <CopyButton text={`${comment.label}\n\n${comment.text}`} />
            <Button variant="ghost" className="text-rose-700 hover:bg-rose-50" disabled={remove.isPending} onClick={() => confirm(t('bible.deleteConfirm')) && remove.mutate(undefined)}>
              <Trash2 size={16} /> {t('bible.delete')}
            </Button>
          </div>
        </div>
      )}
    </article>
  )
}

export function CommentsPage() {
  const { t } = useTranslation()
  const comments = useComments()
  const key = useCommentKey()
  const [translation] = useTranslationChoice()
  const last = useBookmark().data?.lastChapter
  const [writing, setWriting] = useState(false)
  if (comments.error) return <ErrorMessage error={comments.error} />
  if (!comments.data) return <Spinner />
  return (
    <div className="space-y-3">
      <Button className="min-h-12 w-full sm:w-auto" onClick={() => setWriting(true)}>
        <MessageSquareQuote size={17} /> {t('bible.newComment')}
      </Button>
      <p className="text-sm text-slate-600">{t('bible.commentsText')}</p>
      {key.data?.source === 'none' && <KeyHelp />}
      {comments.data.length === 0 ? <Empty>{t('bible.noComments')}</Empty> : comments.data.map((c) => <CommentCard key={c.id} comment={c} />)}
      {writing && <CommentFlow suggested={last ? [last] : []} translation={translation} onClose={() => setWriting(false)} />}
    </div>
  )
}
