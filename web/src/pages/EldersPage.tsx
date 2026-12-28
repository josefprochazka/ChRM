import { FileUp, Lock } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, NavLink, Route, Routes, useParams } from 'react-router'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { PageHeader } from '../components/ui'
import { AgendaTab } from './elders/AgendaTab'
import { CasesTab } from './elders/CasesTab'
import { ElderImportPage } from './elders/ElderImportPage'
import { NotesTab } from './elders/NotesTab'
import { TasksTab } from './elders/TasksTab'

const tabClass = ({ isActive }: { isActive: boolean }) =>
  `border-b-2 px-3 py-2 text-sm font-medium ${isActive ? 'border-indigo-600 text-indigo-700' : 'border-transparent text-slate-500 hover:text-slate-800'}`

/** Staršovstvo – vidí jen Starší, Vikář a správce (server to hlídá znovu u každého požadavku). */
export function EldersPage() {
  const { t } = useTranslation()
  const tabs = [
    { path: '', label: t('elders.tabAgenda'), page: <AgendaTab /> },
    { path: 'people', label: t('elders.tabPeople'), page: <CasesTab /> },
    { path: 'tasks', label: t('elders.tabTasks'), page: <TasksTab /> },
    { path: 'notes', label: t('elders.tabNotes'), page: <NotesTab /> },
  ]

  return (
    <RequireAbility allowed={useAppAbility().can('read', 'Elders')}>
      <PageHeader
        title={t('elders.title')}
        subtitle={
          <span className="inline-flex items-center gap-1">
            <Lock size={13} /> {t('elders.subtitle')}
          </span>
        }
        actions={
          <Link to="/elders/import" className="inline-flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium text-indigo-700 hover:bg-indigo-50">
            <FileUp size={16} /> {t('elders.import.link')}
          </Link>
        }
      />
      <nav className="mb-5 flex gap-1 overflow-x-auto border-b border-slate-200">
        {tabs.map((tab) => (
          <NavLink key={tab.path} to={tab.path ? `/elders/${tab.path}` : '/elders'} end className={tabClass}>
            {tab.label}
          </NavLink>
        ))}
      </nav>
      <Routes>
        {tabs.map((tab) => (
          <Route key={tab.path} path={tab.path} element={tab.page} />
        ))}
        <Route path="import" element={<ElderImportPage />} />
        {/* Zápisy dřív bývaly přímo na /elders/:id. */}
        <Route path=":id" element={<OldNoteLink />} />
      </Routes>
    </RequireAbility>
  )
}

function OldNoteLink() {
  return <Navigate to={`/elders/notes/${useParams().id}`} replace />
}
