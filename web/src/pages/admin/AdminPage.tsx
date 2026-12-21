import { useTranslation } from 'react-i18next'
import { NavLink, Route, Routes } from 'react-router'
import { useAppAbility } from '../../auth/authContext'
import { RequireAbility } from '../../auth/guards'
import { PageHeader } from '../../components/ui'
import { AuditPage } from './AuditPage'
import { ImportPage } from './ImportPage'
import { PermissionsPage } from './PermissionsPage'
import { ServiceTypesPage } from './ServiceTypesPage'
import { UsersPage } from './UsersPage'

const tabClass = ({ isActive }: { isActive: boolean }) =>
  `border-b-2 px-3 py-2 text-sm font-medium ${isActive ? 'border-indigo-600 text-indigo-700' : 'border-transparent text-slate-500 hover:text-slate-800'}`

export function AdminPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()

  return (
    <RequireAbility allowed={ability.can('manage', 'Access')}>
      <PageHeader title={t('admin.title')} />
      <nav className="mb-6 flex flex-wrap gap-1 border-b border-slate-200">
        <NavLink to="/admin" end className={tabClass}>
          {t('admin.tabUsers')}
        </NavLink>
        <NavLink to="/admin/services" className={tabClass}>
          {t('admin.tabServices')}
        </NavLink>
        <NavLink to="/admin/import" className={tabClass}>
          {t('admin.tabImport')}
        </NavLink>
        <NavLink to="/admin/permissions" className={tabClass}>
          {t('admin.tabPermissions')}
        </NavLink>
        <NavLink to="/admin/audit" className={tabClass}>
          {t('admin.tabAudit')}
        </NavLink>
      </nav>
      <Routes>
        <Route index element={<UsersPage />} />
        <Route path="services" element={<ServiceTypesPage />} />
        <Route path="import" element={<ImportPage />} />
        <Route path="permissions" element={<PermissionsPage />} />
        <Route path="audit" element={<AuditPage />} />
      </Routes>
    </RequireAbility>
  )
}
