import { Lock, Minus, Plus, RotateCcw } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation, usePermissionOverview, useServiceTypes } from '../../api/hooks'
import type { PermissionInfo, Role, ServiceType } from '../../api/types'
import { Hint } from '../../components/Hint'
import { TagForm } from '../../components/TagForm'
import { Button, Card, ErrorMessage, Modal, Spinner, cx } from '../../components/ui'
import { roleLabel } from '../../lib/labels'

/**
 * „Co kdo smí“: nahoře role, pod nimi pro každou stejný seznam práv. Změny se nejdřív jen naklikají
 * a uloží se až po potvrzení okna, které vyjmenuje, co role získá a co ztratí.
 */
export function PermissionsPage() {
  const { t } = useTranslation()
  const overview = usePermissionOverview()
  const [selected, setSelected] = useState<Role>('Clen')
  const [draft, setDraft] = useState<Set<string> | null>(null)
  const [confirming, setConfirming] = useState(false)
  const [adding, setAdding] = useState(false)
  const services = useServiceTypes()
  const save = useApiMutation(
    (v: { role: Role; permissions: string[] }) => api.put(`/api/admin/roles/${v.role}/permissions`, { permissions: v.permissions }),
    [['admin-permissions'], ['admin-users'], ['me']],
  )
  const cancelRole = useApiMutation(
    (own: ServiceType) => api.put(`/api/service-types/${own.id}`, { name: own.name, description: own.description, color: own.color, isActive: false }),
    [['admin-permissions'], ['admin-users'], ['service-types'], ['teams'], ['me']],
  )
  const reset = useApiMutation((role: Role) => api.put(`/api/admin/roles/${role}/permissions`, { permissions: null }), [['admin-permissions'], ['admin-users'], ['me']])

  if (overview.isLoading) return <Spinner />
  if (overview.error) return <ErrorMessage error={overview.error} />

  const { permissions, roles } = overview.data!
  const role = roles.find((r) => r.role === selected) ?? roles[0]
  const label = role.name ?? roleLabel[role.role]
  const hint = role.name ? t('admin.roleHintOwn') : t(`admin.roleHint.${role.role}`)
  const saved = new Set(role.permissions)
  const active = draft ?? saved
  const added = permissions.filter((p) => active.has(p.key) && !saved.has(p.key))
  const removed = permissions.filter((p) => !active.has(p.key) && saved.has(p.key))
  const own = services.data?.find((s) => s.code === role.role)
  const changes = added.length + removed.length
  const groups = [...new Set(permissions.map((p) => p.module))]

  const toggle = (permission: PermissionInfo, on: boolean) => {
    const next = new Set(active)
    if (on) [permission.key, ...permission.requires].forEach((key) => next.add(key))
    else {
      next.delete(permission.key)
      // Co bez něj nemá smysl, se vypne taky (upravovat písně nejde bez jejich čtení).
      permissions.filter((p) => p.requires.includes(permission.key)).forEach((p) => next.delete(p.key))
    }
    setDraft(next)
  }

  const select = (next: Role) => {
    // Rozdělané změny se neztratí potichu – nejdřív se potvrdí, nebo zahodí.
    if (changes > 0) setConfirming(true)
    else {
      setDraft(null)
      setSelected(next)
    }
  }

  const discard = () => {
    setDraft(null)
    setConfirming(false)
    save.reset()
  }

  return (
    <div className="space-y-3 pb-16">
      <div className="flex flex-wrap gap-1.5" role="tablist">
        {roles.map((r) => (
          <button
            key={r.role}
            type="button"
            role="tab"
            aria-selected={r.role === role.role}
            onClick={() => r.role !== role.role && select(r.role)}
            className={cx(
              'rounded-lg border px-3 py-1.5 text-sm font-medium transition',
              r.role === role.role ? 'border-indigo-600 bg-indigo-600 text-white' : 'border-slate-300 bg-white text-slate-700 hover:bg-slate-50',
            )}
          >
            {r.name ?? roleLabel[r.role]}
          </button>
        ))}
        <button
          type="button"
          onClick={() => (changes > 0 ? setConfirming(true) : setAdding(true))}
          className="inline-flex items-center gap-1 rounded-lg border border-dashed border-indigo-300 px-3 py-1.5 text-sm font-medium text-indigo-700 hover:bg-indigo-50"
        >
          <Plus size={15} /> {t('tags.newRole')}
        </button>
      </div>

      <Card>
        <div className="mb-3 flex flex-wrap items-center gap-x-3 gap-y-1">
          <h2 className="flex items-center gap-1.5 font-semibold">
            {label} <Hint text={hint} />
          </h2>
          <p className="min-w-0 flex-1 text-sm text-slate-500">{hint}</p>
          {role.name && own && changes === 0 && (
            <button
              type="button"
              disabled={cancelRole.isPending}
              onClick={async () => {
                if (!confirm(t('admin.cancelRoleConfirm', { role: label }))) return
                await cancelRole.mutateAsync(own)
                setSelected('Clen')
              }}
              className="text-xs text-rose-600 hover:underline"
            >
              {t('admin.cancelRole')}
            </button>
          )}
          {role.isCustom && !role.name && changes === 0 && (
            <button
              type="button"
              disabled={reset.isPending}
              onClick={() => confirm(t('admin.resetConfirm', { role: label })) && reset.mutate(role.role)}
              className="inline-flex items-center gap-1 text-xs text-indigo-700 hover:underline"
            >
              <RotateCcw size={13} /> {t('admin.resetPermissions')}
            </button>
          )}
        </div>
        <div className="gap-x-6 md:columns-2">
          {groups.map((module) => (
            <section key={module ?? 'other'} className="mb-3 break-inside-avoid">
              <h3 className="px-2 pb-0.5 text-[11px] font-semibold tracking-wide text-slate-500 uppercase">{module ? t(`modules.${module}`) : t('admin.otherPermissions')}</h3>
              <ul>
                {permissions
                  .filter((p) => p.module === module)
                  .map((p) => {
                    const on = active.has(p.key)
                    const locked = !role.isEditable || p.adminOnly || (p.missingModules.length > 0 && !on)
                    const why = !role.isEditable
                      ? undefined
                      : p.adminOnly
                        ? t('admin.adminOnly')
                        : p.missingModules.length > 0
                          ? t('admin.moduleOff', { modules: p.missingModules.map((m) => t(`modules.${m}`)).join(', ') })
                          : undefined
                    return (
                      <li key={p.key}>
                        <label
                          title={why}
                          className={cx(
                            'flex items-center gap-2 rounded-md px-2 py-1 text-[13px] leading-tight',
                            locked ? 'cursor-default' : 'cursor-pointer hover:bg-indigo-50',
                            on !== saved.has(p.key) && 'bg-amber-100 hover:bg-amber-100',
                          )}
                        >
                          <input
                            type="checkbox"
                            className="h-4 w-4 shrink-0 accent-indigo-600"
                            checked={on}
                            disabled={locked || save.isPending}
                            onChange={(e) => toggle(p, e.target.checked)}
                          />
                          <span className={on ? 'font-medium text-slate-900' : 'text-slate-500'}>{p.description}</span>
                          {why && (
                            <span className="inline-flex shrink-0 items-center gap-1 text-[11px] text-slate-400">
                              <Lock size={11} /> {p.adminOnly ? t('admin.adminOnlyShort') : t('admin.moduleOffShort')}
                            </span>
                          )}
                        </label>
                      </li>
                    )
                  })}
              </ul>
            </section>
          ))}
        </div>
        <ErrorMessage error={reset.error ?? cancelRole.error} />
      </Card>

      {changes > 0 && !confirming && (
        <div className="fixed inset-x-3 bottom-20 z-20 mx-auto flex max-w-md items-center gap-2 rounded-2xl border border-amber-300 bg-amber-50 p-3 shadow-lg lg:bottom-6">
          <span className="flex-1 text-sm font-medium text-amber-950">{t('admin.changesCount', { count: changes })}</span>
          <Button variant="ghost" onClick={discard}>
            {t('admin.discard')}
          </Button>
          <Button onClick={() => setConfirming(true)}>{t('common.save')}</Button>
        </div>
      )}

      {adding && (
        <TagForm
          role
          onClose={(created) => {
            setAdding(false)
            if (created) setSelected(created.code as Role)
          }}
        />
      )}

      {confirming && changes > 0 && (
        <Modal
          title={t('admin.confirmTitle', { role: label })}
          onClose={() => setConfirming(false)}
          footer={
            <>
              <Button variant="ghost" onClick={discard}>
                {t('admin.discard')}
              </Button>
              <Button
                disabled={save.isPending}
                onClick={async () => {
                  await save.mutateAsync({ role: role.role, permissions: [...active] })
                  discard()
                }}
              >
                {t('admin.confirmSave')}
              </Button>
            </>
          }
        >
          <div className="space-y-4 text-sm">
            {added.length > 0 && (
              <div>
                <p className="mb-1 font-semibold text-emerald-800">{t('admin.confirmAdded')}</p>
                <ul className="space-y-1">
                  {added.map((p) => (
                    <li key={p.key} className="flex items-center gap-2 rounded-lg bg-emerald-50 px-2.5 py-1.5 text-emerald-950">
                      <Plus size={15} className="shrink-0" /> {p.description}
                    </li>
                  ))}
                </ul>
              </div>
            )}
            {removed.length > 0 && (
              <div>
                <p className="mb-1 font-semibold text-rose-800">{t('admin.confirmRemoved')}</p>
                <ul className="space-y-1">
                  {removed.map((p) => (
                    <li key={p.key} className="flex items-center gap-2 rounded-lg bg-rose-50 px-2.5 py-1.5 text-rose-950">
                      <Minus size={15} className="shrink-0" /> {p.description}
                    </li>
                  ))}
                </ul>
              </div>
            )}
            <p className="text-slate-500">{t('admin.confirmNote')}</p>
            <ErrorMessage error={save.error} />
          </div>
        </Modal>
      )}
    </div>
  )
}
