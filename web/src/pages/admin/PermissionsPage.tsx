import { RotateCcw } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation, usePermissionOverview } from '../../api/hooks'
import type { ConfigurableRole, PermissionInfo } from '../../api/types'
import { Badge, Button, Card, ErrorMessage, Spinner, Toggle, cx } from '../../components/ui'
import { roleLabel, sectionLabel } from '../../lib/labels'

/** „Co kdo smí“ – správce tu každé roli zapíná a vypíná oprávnění. Změna platí hned všem, kdo roli mají. */
export function PermissionsPage() {
  const { t } = useTranslation()
  const overview = usePermissionOverview()
  const [selected, setSelected] = useState<ConfigurableRole>('Clen')
  const save = useApiMutation(
    (v: { role: ConfigurableRole; permissions: string[] | null }) => api.put(`/api/admin/roles/${v.role}/permissions`, { permissions: v.permissions }),
    [['admin-permissions'], ['admin-users'], ['me']],
  )

  if (overview.isLoading) return <Spinner />
  if (overview.error) return <ErrorMessage error={overview.error} />

  const { permissions, roles, sections } = overview.data!
  const role = roles.find((r) => r.role === selected) ?? roles[0]
  // Během ukládání ukazuj už nový stav, ať přepínač neskáče.
  const active = new Set(save.isPending && save.variables.role === role.role && save.variables.permissions ? save.variables.permissions : role.permissions)

  const toggle = (permission: PermissionInfo, on: boolean) => {
    const next = new Set(active)
    if (on) [permission.key, ...permission.requires].forEach((key) => next.add(key))
    else {
      next.delete(permission.key)
      // Co bez něj nemá smysl, se vypne taky (upravovat písně nejde bez jejich čtení).
      permissions.filter((p) => p.requires.includes(permission.key)).forEach((p) => next.delete(p.key))
    }
    save.mutate({ role: role.role, permissions: [...next] })
  }

  const visible = permissions.filter((p) => !role.isEditable || !p.adminOnly)
  const groups = [...new Set(visible.map((p) => p.module))]

  return (
    <div className="space-y-4">
      <p className="text-sm text-slate-600">{t('admin.permissionsIntro')}</p>
      <div className="flex flex-wrap gap-1.5">
        {roles.map((r) => (
          <button
            key={r.role}
            type="button"
            onClick={() => setSelected(r.role)}
            className={cx(
              'rounded-lg border px-3 py-2 text-sm font-medium transition',
              r.role === role.role ? 'border-indigo-600 bg-indigo-600 text-white' : 'border-slate-300 bg-white text-slate-700 hover:bg-slate-50',
            )}
          >
            {roleLabel[r.role]}
          </button>
        ))}
      </div>

      <Card
        title={
          <span className="flex items-center gap-2">
            {roleLabel[role.role]} {role.isCustom && <Badge color="amber">{t('admin.customPermissions')}</Badge>}
          </span>
        }
        actions={
          role.isCustom && (
            <Button variant="ghost" disabled={save.isPending} onClick={() => save.mutate({ role: role.role, permissions: null })}>
              <RotateCcw size={15} /> {t('admin.resetPermissions')}
            </Button>
          )
        }
      >
        <p className="mb-4 text-sm text-slate-500">{t(`admin.roleHint.${role.role}`)}</p>
        <div className="space-y-5">
          {groups.map((module) => (
            <section key={module ?? 'other'}>
              <h3 className="mb-1 text-xs font-semibold tracking-wide text-slate-500 uppercase">{module ? t(`modules.${module}`) : t('admin.otherPermissions')}</h3>
              <div className="divide-y divide-slate-100">
                {visible
                  .filter((p) => p.module === module)
                  .map((p) => (
                    <div key={p.key} className="py-1">
                      <Toggle
                        checked={active.has(p.key)}
                        disabled={!role.isEditable || save.isPending || (p.missingModules.length > 0 && !active.has(p.key))}
                        onChange={(on) => toggle(p, on)}
                        label={p.description}
                      />
                      {p.missingModules.length > 0 && (
                        <p className="pb-1 text-xs text-slate-500">{t('admin.moduleOff', { modules: p.missingModules.map((m) => t(`modules.${m}`)).join(', ') })}</p>
                      )}
                    </div>
                  ))}
              </div>
            </section>
          ))}
        </div>
        <div className="mt-3">
          <ErrorMessage error={save.error} />
        </div>
      </Card>

      <Card title={t('admin.sectionsTitle')}>
        <ul className="space-y-1 text-sm text-slate-700">
          {sections.map((s) => (
            <li key={s.section}>
              <b>{sectionLabel[s.section] ?? s.section}</b> – {t('admin.sectionSees')} <code>{s.serviceCode}</code> {t('admin.andAdmin')}
            </li>
          ))}
        </ul>
        <p className="mt-3 text-xs text-slate-500">{t('admin.rolesNote')}</p>
      </Card>
    </div>
  )
}
