import { Check, Mail, Send } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, usePermissionOverview, useServiceTypes } from '../api/hooks'
import type { PersonDetail, Role } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { fullName, roleLabel } from '../lib/labels'
import { builtInRoles, roleOfTag, tagGivesRole } from '../lib/roles'
import { Button, ErrorMessage, Input, Modal, Success, cx } from './ui'

interface Invitee {
  id: string
  firstName: string
  lastName: string
  email: string | null
  hasAccess: boolean
  services: { code: string }[]
}

/** Pozvánka na jeden zátah: tlačítko → vybrat role → odeslat. Server dá přístup, nastaví role a pošle e-mail. */
export function InviteButton({ person }: { person: Invitee }) {
  const { t } = useTranslation()
  const canEdit = useAppAbility().can('manage', 'Person')
  const ownRoles = (usePermissionOverview().data?.roles ?? []).filter((r) => r.name)
  const [roles, setRoles] = useState<Role[] | null>(null)
  const [services, setServices] = useState<string[]>([])
  const serviceTypes = (useServiceTypes().data ?? []).filter((s) => s.kind === 'Service' && !tagGivesRole(s))
  const invite = useApiMutation(
    (chosen: Role[]) => api.post(`/api/admin/users/${person.id}/access`, { sendInvitation: true, roles: chosen, services }),
    [['admin-users'], ['admin-permissions'], ['person', person.id], ['people'], ['teams']],
  )

  const options = [
    ...builtInRoles.filter((r) => r.role !== 'Admin').map(({ role }) => ({ role: role as Role, label: roleLabel[role], hint: t(`admin.roleHint.${role}`) })),
    ...ownRoles.map((r) => ({ role: r.role, label: r.name!, hint: t('admin.roleHintOwn') })),
    { role: 'Admin' as Role, label: roleLabel.Admin, hint: t('admin.roleHint.Admin') },
  ]

  const open = () => {
    invite.reset()
    // Kdo už štítek dávající roli má, má ji předvybranou (jinak by o ni pozvánkou přišel).
    const codes = person.services.map((s) => s.code)
    const current = [...codes.map((code) => roleOfTag(code)), ...ownRoles.map((r) => r.role).filter((r) => codes.includes(r))]
    setRoles(['Clen', ...current.filter((r) => r !== undefined)])
    setServices(serviceTypes.map((s) => s.code).filter((code) => codes.includes(code)))
  }
  // Hudebník slouží vždycky, takže je zároveň Služebník.
  const serving = !!roles && (roles.includes('Sluzba') || roles.includes('Hudebnik') || services.length > 0)
  const isChecked = (role: Role) => (role === 'Neclen' ? roles?.length === 0 && !serving : role === 'Sluzba' ? serving : !!roles?.includes(role))
  const toggle = (role: Role, on: boolean) => {
    if (role === 'Neclen') {
      // Nečlen = nemá žádnou jinou roli.
      setRoles([])
      setServices([])
      return
    }
    if (role === 'Sluzba' && !on) setServices([])
    // Vedoucí kapely je vždy i Hudebník.
    const added: Role[] = role === 'VedouciKapely' && !roles!.includes('Hudebnik') ? [role, 'Hudebnik'] : [role]
    setRoles(on ? [...roles!, ...added] : roles!.filter((r) => r !== role))
  }
  const close = () => setRoles(null)

  const send = () => {
    if (!roles) return
    if (roles.includes('Admin') && !confirm(t('admin.promoteConfirm', { name: fullName(person) }))) return
    // Se službou je Služebník sám od sebe; jako role se posílá jen ten bez služby.
    invite.mutate(services.length > 0 || roles.includes('Hudebnik') ? roles.filter((r) => r !== 'Sluzba') : roles)
  }

  return (
    <>
      {!person.hasAccess && (
        <div>
          {!person.email && canEdit ? (
            <AddEmail personId={person.id} onSaved={open} />
          ) : (
            <Button disabled={!person.email} onClick={open}>
              <Mail size={16} /> {t('invite.button')}
            </Button>
          )}
          {!person.email && !canEdit && <p className="mt-1 text-xs text-slate-500">{t('admin.fillEmailFirst')}</p>}
        </div>
      )}
      {roles && (
        <Modal
          title={t('invite.title', { name: fullName(person) })}
          onClose={close}
          footer={
            invite.isSuccess ? (
              <Button onClick={close}>{t('common.close')}</Button>
            ) : (
              <>
                <Button variant="secondary" onClick={close}>
                  {t('common.cancel')}
                </Button>
                <Button disabled={invite.isPending} onClick={send}>
                  <Send size={15} /> {t('invite.send')}
                </Button>
              </>
            )
          }
        >
          {invite.isSuccess ? (
            <Success>{t('invite.sent', { email: person.email })}</Success>
          ) : (
            <div className="space-y-3">
              <p className="font-medium">{t('invite.chooseRole')}</p>
              <div className="space-y-1">
                {options.map((o) => (
                  <div key={o.role}>
                  <label className="flex cursor-pointer items-start gap-3 rounded-lg px-2 py-2 hover:bg-indigo-50">
                    <input
                      type="checkbox"
                      className="mt-0.5 h-5 w-5 shrink-0 accent-indigo-600"
                      checked={isChecked(o.role)}
                      disabled={invite.isPending || (o.role === 'Sluzba' && roles.includes('Hudebnik')) || (o.role === 'Hudebnik' && roles.includes('VedouciKapely'))}
                      onChange={(e) => toggle(o.role, e.target.checked)}
                    />
                    <span>
                      <span className="block text-sm font-medium">{o.label}</span>
                      <span className="block text-xs text-slate-500">{o.hint}</span>
                    </span>
                  </label>
                  {o.role === 'Sluzba' && serving && (
                    <div className="mb-2 ml-10">
                      <p className="mb-1.5 text-xs text-slate-500">{t('invite.whichServices')}</p>
                      <div className="flex flex-wrap gap-1.5">
                        {serviceTypes.map((s) => {
                          const on = services.includes(s.code)
                          return (
                            <button
                              key={s.id}
                              type="button"
                              aria-pressed={on}
                              disabled={invite.isPending}
                              onClick={() => setServices(on ? services.filter((c) => c !== s.code) : [...services, s.code])}
                              className={cx('inline-flex items-center gap-1 rounded-full border px-3 py-1.5 text-sm', on ? 'border-indigo-600 bg-indigo-600 text-white' : 'border-slate-300 bg-white hover:bg-slate-50')}
                            >
                              {on && <Check size={14} />} {s.name}
                            </button>
                          )
                        })}
                      </div>
                    </div>
                  )}
                  </div>
                ))}
              </div>
              <p className="text-sm text-slate-500">{t('invite.note', { email: person.email })}</p>
              <ErrorMessage error={invite.error} />
            </div>
          )}
        </Modal>
      )}
    </>
  )
}

/** Kdo nemá e-mail: tlačítko → vložit e-mail → uložit, a hned se otevře pozvánka. */
function AddEmail({ personId, onSaved }: { personId: string; onSaved: () => void }) {
  const { t } = useTranslation()
  const [email, setEmail] = useState<string | null>(null)
  const save = useApiMutation(
    async (value: string) => {
      // Čerstvá data i verze, ať se uložením e-mailu nepřepíše nic jiného.
      const p = await api.get<PersonDetail>(`/api/people/${personId}`)
      await api.put(`/api/people/${personId}`, {
        firstName: p.firstName,
        lastName: p.lastName,
        email: value,
        phone: p.phone,
        membershipStatus: p.membershipStatus,
        firstVisitOn: p.firstVisitOn,
        nickname: p.nickname,
        version: p.version,
      })
      // Dřív než tohle políčko zmizí (člověk už e-mail má).
      onSaved()
    },
    [['person', personId], ['people'], ['admin-users']],
  )

  if (email === null) {
    return (
      <Button variant="secondary" onClick={() => setEmail('')}>
        <Mail size={16} /> {t('invite.addEmail')}
      </Button>
    )
  }
  return (
    <form
      className="space-y-1"
      onSubmit={(e) => {
        e.preventDefault()
        save.mutate(email.trim())
      }}
    >
      <div className="flex gap-2">
        <Input
          type="email"
          required
          autoFocus
          className="min-w-48"
          placeholder={t('people.email')}
          aria-label={t('people.email')}
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          onKeyDown={(e) => e.key === 'Escape' && setEmail(null)}
        />
        <Button type="submit" disabled={save.isPending || !email.trim()}>
          {t('common.save')}
        </Button>
      </div>
      <ErrorMessage error={save.error} />
    </form>
  )
}
