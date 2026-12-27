import { Crown, Pencil, Plus, Trash2, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useBandRotation, useBands } from '../api/hooks'
import type { Band, BandMember } from '../api/types'
import { useAppAbility, useAuth } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { PersonPicker } from '../components/PersonPicker'
import { Avatar, Badge, Button, Card, Empty, ErrorMessage, Field, Input, Modal, PageHeader, Spinner } from '../components/ui'
import { fullName } from '../lib/labels'

/** Kapela určuje i to, kdo má v rozpisu službu, a označení vedoucích. */
const bandQueries = [['bands'], ['band-rotation'], ['my-schedule'], ['schedule'], ['teams'], ['admin-users']]

/** Modul Kapely – hudebníci vidí, kdo hraje v které kapele a kdo ji vede. Spravuje admin. */
export function BandsPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const canRead = ability.can('read', 'Band')
  const canManage = ability.can('manage', 'Band')
  const bands = useBands(canRead)
  const rotation = useBandRotation(canRead)
  const running = rotation.data?.bands ?? []
  const missing = running.length > 0 ? (bands.data ?? []).filter((b) => !running.some((r) => r.id === b.id)) : []
  const [editing, setEditing] = useState<Band | 'new' | null>(null)

  return (
    <RequireAbility allowed={canRead}>
      <div className="mx-auto max-w-4xl">
        <PageHeader
          title={t('bands.title')}
          subtitle={t('bands.subtitle')}
          actions={
            canManage && (
              <Button onClick={() => setEditing('new')}>
                <Plus size={16} /> {t('bands.add')}
              </Button>
            )
          }
        />
        {bands.isLoading ? (
          <Spinner />
        ) : bands.error ? (
          <ErrorMessage error={bands.error} />
        ) : (bands.data ?? []).length === 0 ? (
          <Card>
            <Empty>{t('bands.empty')}</Empty>
          </Card>
        ) : (
          <>
            {canManage && missing.length > 0 && (
              <p className="mb-4 rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-900">
                {t('rotation.missing', { bands: missing.map((b) => b.name).join(', ') })}{' '}
                <Link to="/schedule" className="font-medium underline">
                  {t('schedule.title')}
                </Link>
              </p>
            )}
            <div className="grid gap-4 md:grid-cols-2">
              {bands.data!.map((band) => (
                <BandCard key={band.id} band={band} canManage={canManage} onEdit={() => setEditing(band)} />
              ))}
            </div>
          </>
        )}
      </div>
      {editing && <BandForm band={editing === 'new' ? undefined : editing} onClose={() => setEditing(null)} />}
    </RequireAbility>
  )
}

function BandCard({ band, canManage, onEdit }: { band: Band; canManage: boolean; onEdit: () => void }) {
  const { t } = useTranslation()
  const { church } = useAuth()
  const setMember = useApiMutation(
    (m: { personId: string; instrument: string | null; isLeader: boolean }) =>
      api.put(`/api/bands/${band.id}/members/${m.personId}`, { instrument: m.instrument, isLeader: m.isLeader }),
    bandQueries,
  )
  const removeMember = useApiMutation((personId: string) => api.delete(`/api/bands/${band.id}/members/${personId}`), bandQueries)
  const leaders = band.members.filter((m) => m.isLeader)

  return (
    <Card
      title={band.name}
      actions={
        canManage && (
          <Button variant="ghost" onClick={onEdit} aria-label={t('common.edit')}>
            <Pencil size={16} />
          </Button>
        )
      }
    >
      {band.note && <p className="mb-3 text-sm text-slate-600">{band.note}</p>}
      {leaders.length > 0 && (
        <p className="mb-3 flex flex-wrap items-center gap-1.5 text-sm">
          <Crown size={15} className="text-amber-500" />
          <span className="text-slate-500">{t('bands.leaders')}:</span>
          <span className="font-semibold">{leaders.map(fullName).join(', ')}</span>
        </p>
      )}
      {canManage && leaders.length === 0 && band.members.length > 0 && (
        <p className="mb-3 flex items-center gap-1.5 rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-900">
          <Crown size={15} className="shrink-0" /> {t('bands.chooseLeader')}
        </p>
      )}
      {band.members.length === 0 ? (
        <p className="text-sm text-slate-500">{t('bands.noMembers')}</p>
      ) : (
        <ul className="divide-y divide-slate-100">
          {band.members.map((member) => (
            <MemberRow
              key={member.personId}
              member={member}
              isMe={member.personId === church?.personId}
              canManage={canManage}
              onSave={(instrument, isLeader) => setMember.mutate({ personId: member.personId, instrument, isLeader })}
              onRemove={() => removeMember.mutate(member.personId)}
            />
          ))}
        </ul>
      )}
      {canManage && (
        <div className="mt-3">
          <PersonPicker
            onlyWithAccess={false}
            excludeIds={band.members.map((m) => m.personId)}
            placeholder={t('bands.addMember')}
            onSelect={(person) => setMember.mutate({ personId: person.id, instrument: null, isLeader: false })}
          />
        </div>
      )}
      <ErrorMessage error={setMember.error ?? removeMember.error} />
    </Card>
  )
}

function MemberRow({
  member,
  isMe,
  canManage,
  onSave,
  onRemove,
}: {
  member: BandMember
  isMe: boolean
  canManage: boolean
  onSave: (instrument: string | null, isLeader: boolean) => void
  onRemove: () => void
}) {
  const { t } = useTranslation()
  const [instrument, setInstrument] = useState(member.instrument ?? '')

  return (
    <li className="flex items-center gap-3 py-2">
      <Avatar firstName={member.firstName} lastName={member.lastName} />
      <div className="min-w-0 flex-1">
        <p className="flex items-center gap-1.5 truncate text-sm font-medium">
          {fullName(member)}
          {isMe && <span className="text-xs text-slate-400">({t('common.you')})</span>}
          {member.isLeader && <Badge color="amber">{t('bands.leader')}</Badge>}
        </p>
        {canManage ? (
          <input
            value={instrument}
            onChange={(e) => setInstrument(e.target.value)}
            onBlur={() => instrument !== (member.instrument ?? '') && onSave(instrument || null, member.isLeader)}
            placeholder={t('bands.instrument')}
            className="w-full border-0 bg-transparent p-0 text-xs text-slate-500 placeholder:text-slate-300 focus:ring-0"
          />
        ) : (
          member.instrument && <p className="text-xs text-slate-500">{member.instrument}</p>
        )}
      </div>
      {canManage && (
        <>
          <button
            type="button"
            onClick={() => onSave(member.instrument, !member.isLeader)}
            title={member.isLeader ? t('bands.unmakeLeader') : t('bands.makeLeader')}
            className={member.isLeader ? 'rounded p-1.5 text-amber-500 hover:bg-amber-50' : 'rounded p-1.5 text-slate-300 hover:bg-slate-100 hover:text-amber-500'}
          >
            <Crown size={16} />
          </button>
          <button type="button" onClick={onRemove} title={t('common.remove')} className="rounded p-1.5 text-slate-300 hover:bg-rose-50 hover:text-rose-600">
            <X size={16} />
          </button>
        </>
      )}
    </li>
  )
}

function BandForm({ band, onClose }: { band?: Band; onClose: () => void }) {
  const { t } = useTranslation()
  const [name, setName] = useState(band?.name ?? '')
  const [note, setNote] = useState(band?.note ?? '')
  const save = useApiMutation(
    () => (band ? api.put(`/api/bands/${band.id}`, { name, note: note || null }) : api.post('/api/bands', { name, note: note || null })),
    bandQueries,
  )
  const remove = useApiMutation(() => api.delete(`/api/bands/${band!.id}`), bandQueries)

  return (
    <Modal
      title={band ? t('bands.edit') : t('bands.add')}
      onClose={onClose}
      footer={
        <>
          {band && (
            <Button
              variant="danger"
              className="mr-auto"
              onClick={async () => {
                if (!confirm(t('bands.deleteConfirm', { name: band.name }))) return
                await remove.mutateAsync(undefined)
                onClose()
              }}
            >
              <Trash2 size={16} />
            </Button>
          )}
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={!name.trim() || save.isPending}
            onClick={async () => {
              await save.mutateAsync(undefined)
              onClose()
            }}
          >
            {t('common.save')}
          </Button>
        </>
      }
    >
      <div className="space-y-3">
        <Field label={t('bands.name')}>
          <Input value={name} onChange={(e) => setName(e.target.value)} autoFocus />
        </Field>
        <Field label={t('bands.note')}>
          <Input value={note} onChange={(e) => setNote(e.target.value)} />
        </Field>
        <ErrorMessage error={save.error ?? remove.error} />
      </div>
    </Modal>
  )
}
