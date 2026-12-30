import { useInfiniteQuery } from '@tanstack/react-query'
import { Send, Trash2 } from 'lucide-react'
import { type ReactNode, useLayoutEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation } from '../api/hooks'
import type { ChatMessage, ChatPage as Page } from '../api/types'
import { useAppAbility, useAuth } from '../auth/authContext'
import { Avatar, Button, Empty, ErrorMessage, Spinner, Textarea, cx } from './ui'
import { formatDateTime, fullName } from '../lib/labels'

export function Bubble({ message, mine, about, onDelete }: { message: ChatMessage; mine: boolean; about?: ReactNode; onDelete?: () => void }) {
  const { t } = useTranslation()
  return (
    <li className={cx('flex items-end gap-2', mine && 'flex-row-reverse')}>
      {!mine && <Avatar firstName={message.author.firstName} lastName={message.author.lastName} />}
      <div className={cx('max-w-[80%] min-w-0 rounded-2xl px-3 py-2 shadow-sm', mine ? 'rounded-br-md bg-emerald-100' : 'rounded-bl-md bg-white')}>
        {!mine && <p className="text-xs font-semibold text-indigo-700">{fullName(message.author)}</p>}
        {about}
        <p className="text-sm break-words whitespace-pre-wrap text-slate-900">{message.body}</p>
        <p className="mt-0.5 flex items-center justify-end gap-1 text-[11px] text-slate-500">
          {formatDateTime(message.createdAt)}
          {onDelete && (
            <button type="button" onClick={onDelete} aria-label={t('forum.delete')} title={t('forum.delete')} className="rounded p-1 text-slate-400 hover:text-rose-700">
              <Trash2 size={13} />
            </button>
          )}
        </p>
      </div>
    </li>
  )
}

interface ChatRoomProps {
  path: string
  queryKey: string
  none: string
  /** Co se posílá spolu s textem. */
  extra?: object
  /** Co se ukáže nad textem zprávy. */
  about?: (message: ChatMessage) => ReactNode
  /** Řádek nad políčkem na psaní. */
  attachment?: ReactNode
  onSent?: () => void
}

/** Zprávy a políčko na psaní; vyplní výšku rodiče. Nové zprávy se načítají samy. */
export function ChatRoom({ path, queryKey, none, extra, about, attachment, onSent }: ChatRoomProps) {
  const { t } = useTranslation()
  const { church } = useAuth()
  const isAdmin = useAppAbility().can('manage', 'Access')
  const [text, setText] = useState('')
  const chat = useInfiniteQuery({
    queryKey: [queryKey],
    queryFn: ({ pageParam }) => api.get<Page>(`${path}${pageParam ? `?before=${encodeURIComponent(pageParam)}` : ''}`),
    initialPageParam: '',
    getNextPageParam: (page) => (page.hasOlder ? page.messages[0]?.createdAt : undefined),
    refetchInterval: 5_000,
  })
  const send = useApiMutation((body: string) => api.post(path, { ...extra, body }), [[queryKey]])
  const remove = useApiMutation((id: string) => api.delete(`/api/chat/${id}`), [[queryKey]])

  // Stránky jdou od nejnovější, zprávy v nich od nejstarší.
  const messages = [...(chat.data?.pages ?? [])].reverse().flatMap((page) => page.messages)
  const lastId = messages.at(-1)?.id
  const list = useRef<HTMLDivElement>(null)
  const atBottom = useRef(true)
  const height = useRef(0)

  // Nová zpráva posune dolů jen toho, kdo je dole; po načtení starších zůstane pohled na místě.
  useLayoutEffect(() => {
    const el = list.current
    if (!el) return
    if (atBottom.current) el.scrollTop = el.scrollHeight
    else if (el.scrollTop < 80) el.scrollTop += el.scrollHeight - height.current
    height.current = el.scrollHeight
  }, [lastId, messages.length])

  const submit = () => {
    const body = text.trim()
    if (!body) return
    atBottom.current = true
    // Políčko se vyprázdní hned, ať jde psát dál. Když se zpráva neodešle, text se vrátí.
    setText('')
    send.mutateAsync(body).then(onSent, () => setText((typed) => (typed ? `${body}\n${typed}` : body)))
  }

  return (
    <>
      <div
        ref={list}
        onScroll={(e) => {
          const el = e.currentTarget
          atBottom.current = el.scrollHeight - el.scrollTop - el.clientHeight < 60
        }}
        className="min-h-0 flex-1 overflow-y-auto rounded-2xl border border-slate-200 bg-slate-100 p-3"
      >
        {chat.isLoading && <Spinner />}
        {chat.hasNextPage && (
          <div className="mb-3 text-center">
            <Button variant="secondary" disabled={chat.isFetchingNextPage} onClick={() => void chat.fetchNextPage()}>
              {t('forum.older')}
            </Button>
          </div>
        )}
        {chat.data && messages.length === 0 && <Empty>{none}</Empty>}
        <ul className="space-y-2">
          {messages.map((m) => {
            const mine = m.author.id === church?.personId
            return <Bubble key={m.id} message={m} mine={mine} about={about?.(m)} onDelete={mine || isAdmin ? () => confirm(t('forum.deleteConfirm')) && remove.mutate(m.id) : undefined} />
          })}
        </ul>
      </div>
      <ErrorMessage error={chat.error ?? send.error ?? remove.error} />
      {attachment}
      <form
        className="mt-2 flex items-end gap-2"
        onSubmit={(e) => {
          e.preventDefault()
          submit()
        }}
      >
        <Textarea
          rows={1}
          value={text}
          maxLength={4000}
          placeholder={t('forum.placeholder')}
          aria-label={t('forum.placeholder')}
          className="field-sizing-content max-h-32 flex-1 resize-none"
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            // Na počítači Enter odešle a Shift+Enter udělá nový řádek; na mobilu je Enter nový řádek.
            if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing && window.matchMedia('(pointer: fine)').matches) {
              e.preventDefault()
              submit()
            }
          }}
        />
        <Button type="submit" disabled={!text.trim()} aria-label={t('forum.send')}>
          <Send size={18} />
        </Button>
      </form>
    </>
  )
}
