import { useQuery } from '@tanstack/react-query'
import { BookOpen, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router'
import { api } from '../../api/client'
import type { ChatMessage, ChatPage } from '../../api/types'
import { useAuth } from '../../auth/authContext'
import { Bubble, ChatRoom } from '../../components/ChatRoom'
import { PushHint } from '../../components/PushCard'
import { Button } from '../../components/ui'
import { currentLanguage } from '../../i18n'
import { chapterPath, passageLabel } from '../../lib/bible'
import { translationName, useBookmark, useBooks, useTranslationChoice } from './bibleApi'
import { ChoosePassages } from './CommentFlow'

const MAX_PASSAGES = 5

/** K čemu zpráva je. Vždy i s názvem Bible, protože jiná může mít verš pod jiným číslem. */
function About({ message }: { message: ChatMessage }) {
  const books = useBooks(message.translation ?? 'ces_bible').data ?? []
  if (message.passages.length === 0) return null
  return (
    <p className="mb-1 flex flex-wrap gap-x-2 text-xs font-semibold">
      {message.passages.map((p) => (
        <Link key={p} to={chapterPath(p.split(':')[0])} className="text-indigo-700 underline decoration-indigo-300 underline-offset-2">
          {passageLabel(p, books, currentLanguage())}
        </Link>
      ))}
      <span className="font-normal text-slate-500">{translationName(message.translation ?? '')}</span>
    </p>
  )
}

/** Společný chat ke čtení Bible: ke konkrétnímu místu, nebo jen tak. */
export function BibleChatPage() {
  const { t } = useTranslation()
  const [translation] = useTranslationChoice()
  const books = useBooks(translation).data ?? []
  const last = useBookmark().data?.lastChapter
  // Z kapitoly se sem přichází i s vybranými verši.
  const [passages, setPassages] = useState<string[]>((useLocation().state as { passages?: string[] } | null)?.passages ?? [])
  const [choosing, setChoosing] = useState(false)

  return (
    <div className="flex h-[calc(100dvh-17rem)] flex-col lg:h-[calc(100dvh-15rem)]">
      <p className="mb-2 text-sm text-slate-600">{t('bible.chatText')}</p>
      <PushHint />
      <ChatRoom
        path="/api/chat/bible"
        aboutBible
        queryKey="bible-chat"
        none={t('bible.chatNone')}
        extra={{ passages, translation }}
        about={(message) => <About message={message} />}
        onSent={() => setPassages([])}
        attachment={
          <div className="mt-2 flex flex-wrap items-center gap-2">
            {passages.map((p) => (
              <span key={p} className="flex items-center rounded-full bg-indigo-100 pl-3 text-sm font-medium text-indigo-900">
                {passageLabel(p, books, currentLanguage())}
                <button type="button" onClick={() => setPassages(passages.filter((x) => x !== p))} aria-label={t('common.remove')} className="flex h-9 w-9 items-center justify-center text-indigo-500 hover:text-indigo-800">
                  <X size={15} />
                </button>
              </span>
            ))}
            {passages.length === 0 && (
              <Button variant="ghost" className="min-h-10 px-2" onClick={() => setChoosing(true)}>
                <BookOpen size={16} /> {t('bible.attach')}
              </Button>
            )}
          </div>
        }
      />
      {choosing && (
        <ChoosePassages
          title={t('bible.attachTitle')}
          intro={t('bible.attachText')}
          max={MAX_PASSAGES}
          suggested={last ? [last] : []}
          translation={translation}
          onChoose={(chosen) => {
            setPassages(chosen)
            setChoosing(false)
          }}
          onClose={() => setChoosing(false)}
        />
      )}
    </div>
  )
}

/** Dole u kapitoly: co k ní napsali ostatní. Když nic, nic se neukazuje. */
export function ChapterChat({ chapter }: { chapter: string }) {
  const { t } = useTranslation()
  const { church } = useAuth()
  const chat = useQuery({ queryKey: ['bible-chat', chapter], queryFn: () => api.get<ChatPage>(`/api/chat/bible?chapter=${chapter}`), enabled: !!church })
  if (!chat.data?.messages.length) return null
  return (
    <section>
      <h2 className="mb-2 font-semibold">{t('bible.chatForChapter')}</h2>
      <ul className="space-y-2 rounded-2xl bg-slate-100 p-3">
        {chat.data.messages.map((m) => (
          <Bubble key={m.id} message={m} mine={m.author.id === church?.personId} about={<About message={m} />} />
        ))}
      </ul>
    </section>
  )
}
