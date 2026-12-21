import { useTranslation } from 'react-i18next'
import { usePermissionOverview } from '../../api/hooks'
import { Card, ErrorMessage, Spinner } from '../../components/ui'
import { roleLabel, sectionLabel } from '../../lib/labels'

/** Přehled „co kdo vidí“ – generuje se ze stejné mapy role → oprávnění, kterou používá server. */
export function PermissionsPage() {
  const { t } = useTranslation()
  const overview = usePermissionOverview()

  if (overview.isLoading) return <Spinner />
  if (overview.error) return <ErrorMessage error={overview.error} />

  return (
    <div className="grid gap-4 md:grid-cols-3">
      {overview.data!.roles.map((role) => (
        <Card key={role.role} title={roleLabel[role.role]}>
          <ul className="list-inside list-disc space-y-1 text-sm text-slate-700">
            {role.permissions.map((p) => (
              <li key={p.key}>{p.description}</li>
            ))}
          </ul>
        </Card>
      ))}
      <Card title={t('admin.sectionsTitle')} className="md:col-span-3">
        <ul className="space-y-1 text-sm text-slate-700">
          {overview.data!.sections.map((s) => (
            <li key={s.section}>
              <b>{sectionLabel[s.section] ?? s.section}</b> – {t('admin.sectionSees')} <code>{s.serviceCode}</code> {t('admin.andAdmin')}
            </li>
          ))}
        </ul>
        <p className="mt-3 text-xs text-slate-500">
          {t('admin.rolesNote')}
        </p>
      </Card>
    </div>
  )
}
