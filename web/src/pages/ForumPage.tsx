import { useQuery } from '@tanstack/react-query'
import { ArrowLeft, MessageCircle, Plus, Send, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { api } from '../api/client'
import { useApiMutation } from '../api/hooks'
import type { ForumTopic, ForumTopicListItem, PersonRef } from '../api/types'
import { useAppAbility, useAuth } from '../auth/authContext'
import { Avatar, Button, Card, Empty, ErrorMessage, Field, Input, Modal, PageHeader, Spinner, Textarea } from '../components/ui'
import { formatDateTime, fullName } from '../lib/labels'

const maxLength = 4000

/** Fórum „Šalomounovo sloupoví“ – témata, nahoře ta s posledním příspěvkem. Psát smí každý v kostele. */
export function ForumPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const topics = useQuery({ queryKey: ['forum'], queryFn: () => api.get<ForumTopicListItem[]>('/api/forum/topics') })
  const [draft, setDraft] = useState<{ title: string; body: string } | null>(null)
  const create = useApiMutation((d: { title: string; body: string }) => api.post<{ id: string }>('/api/forum/topics', d), [['forum']])

  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <PageHeader
        title={t('forum.title')}
        subtitle={t('forum.subtitle')}
        actions={
          <Button onClick={() => { create.reset(); setDraft({ title: '', body: '' }) }}>
            <Plus size={16} /> {t('forum.add')}
          </Button>
        }
      />
      {topics.isLoading && <Spinner />}
      <ErrorMessage error={topics.error} />
      {topics.data?.length === 0 && (
        <Card className="text-center">
          <MessageCircle className="mx-auto mb-2 text-emerald-600" size={32} />
          <Empty>{t('forum.none')}</Empty>
        </Card>
      )}
      {topics.data?.map((topic) => (
        <Link key={topic.id} to={`/forum/${topic.id}`} className="flex items-center gap-3 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm transition hover:shadow-md">
          <Avatar firstName={topic.author.firstName} lastName={topic.author.lastName} />
          <span className="min-w-0 flex-1">
            <span className="block font-semibold break-words text-slate-900">{topic.title}</span>
            <span className="block text-xs text-slate-500">
              {fullName(topic.author)} · {formatDateTime(topic.lastActivityAt)}
            </span>
          </span>
          <span className="flex shrink-0 items-center gap-1 text-sm text-slate-500" title={t('forum.replies')}>
            <MessageCircle size={16} /> {topic.replyCount}
          </span>
        </Link>
      ))}

      {draft && (
        <Modal
          title={t('forum.add')}
          onClose={() => setDraft(null)}
          footer={
            <>
              <Button variant="secondary" onClick={() => setDraft(null)}>
                {t('common.cancel')}
              </Button>
              <Button
                disabled={create.isPending || !draft.title.trim() || !draft.body.trim()}
                onClick={() => create.mutate(draft, { onSuccess: (created) => navigate(`/forum/${created.id}`) })}
              >
                <Send size={15} /> {t('forum.send')}
              </Button>
            </>
          }
        >
          <div className="space-y-3">
            <Field label={t('forum.topicTitle')}>
              <Input value={draft.title} maxLength={200} placeholder={t('forum.titlePlaceholder')} onChange={(e) => setDraft({ ...draft, title: e.target.value })} />
            </Field>
            <Field label={t('forum.body')}>
              <Textarea rows={6} value={draft.body} maxLength={maxLength} onChange={(e) => setDraft({ ...draft, body: e.target.value })} />
            </Field>
            <ErrorMessage error={create.error} />
          </div>
        </Modal>
      )}
    </div>
  )
}

function Post({ author, createdAt, body, onDelete }: { author: PersonRef; createdAt: string; body: string; onDelete?: () => void }) {
  const { t } = useTranslation()
  return (
    <Card>
      <div className="flex gap-3">
        <Avatar firstName={author.firstName} lastName={author.lastName} size="sm" />
        <div className="min-w-0 flex-1">
          <p className="text-sm font-semibold text-slate-900">
            {fullName(author)} <span className="text-xs font-normal text-slate-500">{formatDateTime(createdAt)}</span>
          </p>
          <p className="mt-1 text-sm break-words whitespace-pre-wrap text-slate-800">{body}</p>
        </div>
        {onDelete && (
          <button type="button" onClick={onDelete} aria-label={t('forum.delete')} title={t('forum.delete')} className="self-start rounded-lg p-1.5 text-slate-400 hover:bg-rose-50 hover:text-rose-700">
            <Trash2 size={16} />
          </button>
        )}
      </div>
    </Card>
  )
}

/** Jedno téma s odpověďmi. Otevřené téma se samo obnovuje, aby se v něm dalo chatovat. */
export function ForumTopicPage() {
  const { t } = useTranslation()
  const { id } = useParams()
  const navigate = useNavigate()
  const { church } = useAuth()
  const isAdmin = useAppAbility().can('manage', 'Access')
  const topic = useQuery({ queryKey: ['forum-topic', id], queryFn: () => api.get<ForumTopic>(`/api/forum/topics/${id}`), refetchInterval: 10_000 })
  const [text, setText] = useState('')
  const reply = useApiMutation((body: string) => api.post(`/api/forum/topics/${id}/replies`, { body }), [['forum-topic', id], ['forum']])
  const removeReply = useApiMutation((replyId: string) => api.delete(`/api/forum/topics/${id}/replies/${replyId}`), [['forum-topic', id], ['forum']])
  const removeTopic = useApiMutation(() => api.delete(`/api/forum/topics/${id}`), [['forum']])

  const canDelete = (author: PersonRef) => isAdmin || author.id === church?.personId
  const data = topic.data

  return (
    <div className="mx-auto max-w-3xl space-y-3">
      <Link to="/forum" className="inline-flex items-center gap-1 text-sm text-indigo-700 hover:underline">
        <ArrowLeft size={15} /> {t('forum.title')}
      </Link>
      {topic.isLoading && <Spinner />}
      <ErrorMessage error={topic.error ?? removeReply.error ?? removeTopic.error} />
      {data && (
        <>
          <h1 className="text-2xl font-bold tracking-tight break-words text-slate-900">{data.title}</h1>
          <Post
            author={data.author}
            createdAt={data.createdAt}
            body={data.body}
            onDelete={
              canDelete(data.author)
                ? () => confirm(t('forum.deleteTopicConfirm')) && removeTopic.mutate(undefined, { onSuccess: () => navigate('/forum') })
                : undefined
            }
          />
          {data.replies.map((r) => (
            <Post
              key={r.id}
              author={r.author}
              createdAt={r.createdAt}
              body={r.body}
              onDelete={canDelete(r.author) ? () => confirm(t('forum.deleteConfirm')) && removeReply.mutate(r.id) : undefined}
            />
          ))}
          <form
            className="space-y-2"
            onSubmit={(e) => {
              e.preventDefault()
              reply.mutate(text, { onSuccess: () => setText('') })
            }}
          >
            <Textarea rows={3} value={text} maxLength={maxLength} placeholder={t('forum.replyPlaceholder')} aria-label={t('forum.replyPlaceholder')} onChange={(e) => setText(e.target.value)} />
            <ErrorMessage error={reply.error} />
            <Button type="submit" disabled={reply.isPending || !text.trim()}>
              <Send size={15} /> {t('forum.send')}
            </Button>
          </form>
        </>
      )}
    </div>
  )
}
