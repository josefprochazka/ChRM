import { Mail, Send } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, usePermissionOverview } from '../api/hooks'
import type { PersonDetail, Role } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { fullName, roleLabel } from '../lib/labels'
import { Button, ErrorMessage, Input, Modal, Success } from './ui'

interface Invitee {
  id: string
  firstName: string
  lastName: string
  email: string | null
  hasAccess: boolean
  services: { code: string }[]
}

/** Role, které plynou ze štítku – kdo už štítek má, má je předvybrané (jinak by o něj pozvánkou přišel). */
const roleOfService: Partial<Record<string, Role>> = { hudebnik: 'Hudebnik', starsi: 'Starsi' }

/** Pozvánka na jeden zátah: tlačítko → vybrat role → odeslat. Server dá přístup, nastaví role a pošle e-mail. */
export function InviteButton({ person }: { person: Invitee }) {
  const { t } = useTranslation()
  const canEdit = useAppAbility().can('manage', 'Person')
  const ownRoles = (usePermissionOverview().data?.roles ?? []).filter((r) => r.name)
  const [roles, setRoles] = useState<Role[] | null>(null)
  const invite = useApiMutation(
    (chosen: Role[]) => api.post(`/api/admin/users/${person.id}/access`, { sendInvitation: true, roles: chosen }),
    [['admin-users'], ['admin-permissions'], ['person', person.id], ['people'], ['teams']],
  )

  const options = [
    ...(['Clen', 'Hudebnik', 'Starsi'] as Role[]).map((role) => ({ role, label: roleLabel[role], hint: t(`admin.roleHint.${role}`) })),
    ...ownRoles.map((r) => ({ role: r.role, label: r.name!, hint: t('admin.roleHintOwn') })),
    { role: 'Admin' as Role, label: roleLabel.Admin, hint: t('admin.roleHint.Admin') },
  ]

  const open = () => {
    invite.reset()
    const codes = person.services.map((s) => s.code)
    const current = [...codes.map((code) => roleOfService[code]), ...ownRoles.map((r) => r.role).filter((r) => codes.includes(r))]
    setRoles(['Clen', ...current.filter((r) => r !== undefined)])
  }
  const close = () => setRoles(null)

  const send = () => {
    if (!roles) return
    if (roles.includes('Admin') && !confirm(t('admin.promoteConfirm', { name: fullName(person) }))) return
    invite.mutate(roles)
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
                  <label key={o.role} className="flex cursor-pointer items-start gap-3 rounded-lg px-2 py-2 hover:bg-indigo-50">
                    <input
                      type="checkbox"
                      className="mt-0.5 h-5 w-5 shrink-0 accent-indigo-600"
                      checked={roles.includes(o.role)}
                      disabled={invite.isPending}
                      onChange={(e) => setRoles(e.target.checked ? [...roles, o.role] : roles.filter((r) => r !== o.role))}
                    />
                    <span>
                      <span className="block text-sm font-medium">{o.label}</span>
                      <span className="block text-xs text-slate-500">{o.hint}</span>
                    </span>
                  </label>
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
