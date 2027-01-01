import { Lock } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { NavLink, Route, Routes } from 'react-router'
import { useChatUnread } from '../../api/hooks'
import { UnreadBadge } from '../../components/UnreadBadge'
import { Empty, PageHeader, Spinner, cx } from '../../components/ui'
import { viewAs } from '../../lib/viewAs'
import { useAuth } from '../../auth/authContext'
import { BibleChatPage } from './BibleChatPage'
import { useBookmark } from './bibleApi'
import { ChapterPage } from './ChapterPage'
import { CommentsPage } from './CommentsPage'
import { PlanPage } from './PlanPage'

function Tabs({ children }: { children: React.ReactNode }) {
  const { t } = useTranslation()
  const { church } = useAuth()
  const unread = useChatUnread()
  const tab = ({ isActive }: { isActive: boolean }) =>
    cx('flex min-h-11 flex-1 items-center justify-center rounded-lg px-1 text-center text-sm leading-tight font-medium', isActive ? 'bg-white text-indigo-700 shadow-sm' : 'text-slate-600')
  return (
    <div className="mx-auto max-w-4xl">
      <PageHeader title={t('bible.title')} />
      <nav className="mb-4 flex rounded-xl bg-slate-200/70 p-1">
        <NavLink to="/reading" end className={tab}>
          {t('bible.tabPlan')}
        </NavLink>
        <NavLink to="/reading/comments" className={tab}>
          {t('bible.tabComments')}
        </NavLink>
        {church && (
          <NavLink to="/reading/chat" className={tab}>
            {t('bible.tabChat')} <span className="ml-1.5 inline-flex"><UnreadBadge unread={unread?.bible} /></span>
          </NavLink>
        )}
      </nav>
      {children}
    </div>
  )
}

/** Čtení Bible: plán na rok, čtečka a komentáře v jednom. */
export function ReadingPage() {
  const { church } = useAuth()
  const { t } = useTranslation()
  const bookmark = useBookmark()
  if (viewAs) {
    return (
      <Empty>
        <Lock size={18} className="mr-1.5 inline" />
        {t('viewAs.private')}
      </Empty>
    )
  }
  // Nejdřív vědět, kterou Bibli člověk čte, ať se nenačítá plán pro jinou.
  if (bookmark.isLoading) return <Spinner />
  return (
    <Routes>
      <Route index element={<Tabs><PlanPage /></Tabs>} />
      <Route path="comments" element={<Tabs><CommentsPage /></Tabs>} />
      {church && <Route path="chat" element={<Tabs><BibleChatPage /></Tabs>} />}
      <Route path=":chapter" element={<ChapterPage />} />
    </Routes>
  )
}
