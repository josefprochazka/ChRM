import { usePermissionOverview } from '../../api/hooks'
import { Card, ErrorMessage, Spinner } from '../../components/ui'
import { roleLabel, sectionLabel } from '../../lib/labels'

/** Přehled „co kdo vidí“ – generuje se ze stejné mapy role → oprávnění, kterou používá server. */
export function PermissionsPage() {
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
      <Card title="Sekce podle služby" className="md:col-span-3">
        <ul className="space-y-1 text-sm text-slate-700">
          {overview.data!.sections.map((s) => (
            <li key={s.section}>
              <b>{sectionLabel[s.section] ?? s.section}</b> – vidí lidé se službou <code>{s.serviceCode}</code> (a admin)
            </li>
          ))}
        </ul>
        <p className="mt-3 text-xs text-slate-500">
          Role se sčítají. Každý s přístupem je minimálně Člen. Skupinku vidí její vedoucí, členové a admin; docházku jen vedoucí a admin.
        </p>
      </Card>
    </div>
  )
}
