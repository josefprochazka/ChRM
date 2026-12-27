import { Lock } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { NavLink, Route, Routes } from 'react-router'
import { Empty, PageHeader, cx } from '../../components/ui'
import { viewAs } from '../../lib/viewAs'
import { ChapterPage } from './ChapterPage'
import { CommentsPage } from './CommentsPage'
import { PlanPage } from './PlanPage'

function Tabs({ children }: { children: React.ReactNode }) {
  const { t } = useTranslation()
  const tab = ({ isActive }: { isActive: boolean }) =>
    cx('flex min-h-11 flex-1 items-center justify-center rounded-lg text-sm font-medium', isActive ? 'bg-white text-indigo-700 shadow-sm' : 'text-slate-600')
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
      </nav>
      {children}
    </div>
  )
}

/** Čtení Bible: plán na rok, čtečka a komentáře v jednom. */
export function ReadingPage() {
  const { t } = useTranslation()
  if (viewAs) {
    return (
      <Empty>
        <Lock size={18} className="mr-1.5 inline" />
        {t('viewAs.private')}
      </Empty>
    )
  }
  return (
    <Routes>
      <Route index element={<Tabs><PlanPage /></Tabs>} />
      <Route path="comments" element={<Tabs><CommentsPage /></Tabs>} />
      <Route path=":chapter" element={<ChapterPage />} />
    </Routes>
  )
}
