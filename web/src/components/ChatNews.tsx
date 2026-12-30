import { ChevronRight, MessagesSquare } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { useChatUnread } from '../api/hooks'
import { UnreadBadge } from './UnreadBadge'

/** Nové zprávy v chatech na úvodu. Když nic nového není, neukazuje se nic. */
export function ChatNews() {
  const { t } = useTranslation()
  const unread = useChatUnread()
  const chats = [
    { to: '/forum', name: t('nav.forum'), unread: unread?.common },
    { to: '/reading/chat', name: t('home.bibleChat'), unread: unread?.bible },
  ].filter((c) => c.unread?.count)
  if (chats.length === 0) return null
  return (
    <div className="space-y-2">
      {chats.map((c) => (
        <Link key={c.to} to={c.to} className="flex min-h-14 items-center gap-3 rounded-2xl border border-rose-200 bg-white px-4 py-2 shadow-sm hover:border-rose-300">
          <MessagesSquare size={20} className="shrink-0 text-rose-600" />
          <span className="min-w-0 flex-1 text-sm">
            <span className="block font-semibold">{t(c.unread!.mentions > 0 ? 'home.chatMentioned' : 'home.chatNew')}</span>
            <span className="block truncate text-slate-500">{c.name}</span>
          </span>
          <UnreadBadge unread={c.unread} />
          <ChevronRight size={18} className="shrink-0 text-slate-400" />
        </Link>
      ))}
    </div>
  )
}
