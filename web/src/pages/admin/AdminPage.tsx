import { useTranslation } from 'react-i18next'
import { NavLink, Route, Routes } from 'react-router'
import { useAppAbility } from '../../auth/authContext'
import { RequireAbility } from '../../auth/guards'
import { PageHeader } from '../../components/ui'
import { AuditPage } from './AuditPage'
import { ImportPage } from './ImportPage'
import { PermissionsPage } from './PermissionsPage'
import { ServiceTypesPage } from './ServiceTypesPage'
import { SignedInPage } from './SignedInPage'
import { UsersPage } from './UsersPage'

const tabClass = ({ isActive }: { isActive: boolean }) =>
  `border-b-2 px-3 py-2 text-sm font-medium ${isActive ? 'border-indigo-600 text-indigo-700' : 'border-transparent text-slate-500 hover:text-slate-800'}`

export function AdminPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()

  // Přístupy a „Co kdo smí“ vidí jen správce, zbytek ten, komu to správce povolil.
  const access = ability.can('manage', 'Access')
  const tabs = [
    { path: '', label: t('admin.tabUsers'), allowed: access, page: <UsersPage /> },
    { path: 'signed-in', label: t('viewAs.tab'), allowed: access, page: <SignedInPage /> },
    { path: 'services', label: t('admin.tabServices'), allowed: ability.can('manage', 'ServiceType'), page: <ServiceTypesPage /> },
    { path: 'import', label: t('admin.tabImport'), allowed: ability.can('import', 'Person'), page: <ImportPage /> },
    { path: 'permissions', label: t('admin.tabPermissions'), allowed: access, page: <PermissionsPage /> },
    { path: 'audit', label: t('admin.tabAudit'), allowed: ability.can('read', 'Audit'), page: <AuditPage /> },
  ]

  return (
    <>
      <PageHeader title={t('admin.title')} />
      <nav className="mb-6 flex flex-wrap gap-1 border-b border-slate-200">
        {tabs
          .filter((tab) => tab.allowed)
          .map((tab) => (
            <NavLink key={tab.path} to={tab.path ? `/admin/${tab.path}` : '/admin'} end className={tabClass}>
              {tab.label}
            </NavLink>
          ))}
      </nav>
      <Routes>
        {tabs.map((tab) => (
          <Route key={tab.path} path={tab.path} element={<RequireAbility allowed={tab.allowed}>{tab.page}</RequireAbility>} />
        ))}
      </Routes>
    </>
  )
}
