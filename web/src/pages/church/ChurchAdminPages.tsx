import { ArrowDown, ArrowUp, Blocks, Check, EyeOff, Inbox, Link2, Pencil, Plus, RefreshCw, Trash2, UserPlus, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation, useChurchSettings, useJoinRequests, useRoleRequests, useScheduleColumns, useServiceTypes } from '../../api/hooks'
import { allModules, type ChurchModule, type ColumnInput, type JoinRequest, type ScheduleColumn } from '../../api/types'
import { useAppAbility, useAuth } from '../../auth/authContext'
import { RequireAbility } from '../../auth/guards'
import { PersonPicker } from '../../components/PersonPicker'
import { Avatar, Badge, Button, Card, CopyButton, Empty, ErrorMessage, Field, Input, Modal, PageHeader, Select, Spinner, Toggle, cx } from '../../components/ui'
import { formatDateTime, fullName } from '../../lib/labels'
import { colorKeys, paletteFor } from '../../lib/palette'
import { RoleRequests } from './RoleRequests'

export function ChurchSettingsPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const { reload } = useAuth()
  const settings = useChurchSettings(ability.can('manage', 'Church'))
  const [name, setName] = useState<string | null>(null)
  const [city, setCity] = useState<string | null>(null)
  const save = useApiMutation(() => api.put('/api/church', { name: name ?? settings.data?.name, city: (city ?? settings.data?.city) || null }), [['church-settings']])
  const regenerate = useApiMutation(() => api.post('/api/church/invite-code'), [['church-settings']])

  const link = settings.data ? `${location.origin}/join/${settings.data.inviteCode}` : ''

  return (
    <RequireAbility allowed={ability.can('manage', 'Church')}>
      <div className="mx-auto max-w-2xl space-y-5">
        <PageHeader title={t('church.settingsTitle')} />
        {settings.isLoading && <Spinner />}
        {settings.data && (
          <>
            <Card title={<span className="flex items-center gap-2"><Link2 size={18} className="text-indigo-600" />{t('church.inviteTitle')}</span>}>
              <p className="mb-3 text-sm text-slate-600">{t('church.inviteText')}</p>
              <div className="flex flex-wrap items-center gap-2">
                <code className="min-w-0 flex-1 truncate rounded-lg bg-slate-100 px-3 py-2 text-sm">{link}</code>
                <CopyButton text={link} variant="primary" />
              </div>
              <div className="mt-3 flex flex-wrap gap-2">
                <CopyButton text={t('church.inviteMessage', { church: settings.data.name, link })} label={t('church.copyMessage')} />
                <Button variant="ghost" onClick={() => confirm(t('church.regenerateConfirm')) && regenerate.mutate(undefined)}>
                  <RefreshCw size={16} /> {t('church.regenerate')}
                </Button>
              </div>
            </Card>

            <ModulesCard modules={settings.data.modules} />

            <Card title={t('church.basics')}>
              <div className="space-y-4">
                <Field label={t('fields.churchName')}>
                  <Input value={name ?? settings.data.name} onChange={(e) => setName(e.target.value)} />
                </Field>
                <Field label={t('fields.city')}>
                  <Input value={city ?? settings.data.city ?? ''} onChange={(e) => setCity(e.target.value)} />
                </Field>
                <ErrorMessage error={save.error} />
                <div className="flex justify-end">
                  <Button
                    onClick={async () => {
                      await save.mutateAsync(undefined)
                      await reload()
                    }}
                    disabled={save.isPending || (name === null && city === null)}
                  >
                    {save.isSuccess && name === null ? <Check size={16} /> : null}
                    {t('common.save')}
                  </Button>
                </div>
              </div>
            </Card>
          </>
        )}
      </div>
    </RequireAbility>
  )
}

/** Moduly kostela – vypnutý modul nikdo nevidí, data zůstanou. */
function ModulesCard({ modules }: { modules: ChurchModule[] }) {
  const { t } = useTranslation()
  const { reload } = useAuth()
  const save = useApiMutation((next: ChurchModule[]) => api.put('/api/church/modules', { modules: next }), [['church-settings']])

  const toggle = async (module: ChurchModule, on: boolean) => {
    await save.mutateAsync(on ? [...modules, module] : modules.filter((m) => m !== module))
    await reload()
  }

  return (
    <Card title={<span className="flex items-center gap-2"><Blocks size={18} className="text-indigo-600" />{t('modules.title')}</span>}>
      <p className="mb-3 text-sm text-slate-600">{t('modules.text')}</p>
      <div className="divide-y divide-slate-100">
        {allModules.map((module) => (
          <div key={module} className="py-1.5">
            <Toggle
              checked={modules.includes(module)}
              disabled={save.isPending}
              onChange={(on) => void toggle(module, on)}
              label={
                <span>
                  <span className="block font-medium text-slate-900">{t(`modules.${module}`)}</span>
                  <span className="block text-xs text-slate-500">{t(`modules.${module}Text`)}</span>
                </span>
              }
            />
          </div>
        ))}
      </div>
      <ErrorMessage error={save.error} />
    </Card>
  )
}

function JoinRequestCard({ request }: { request: JoinRequest }) {
  const { t } = useTranslation()
  const { reload } = useAuth()
  const [linkTo, setLinkTo] = useState<{ id: string; firstName: string; lastName: string } | null>(
    request.suggestedPerson ? { id: request.suggestedPerson.personId, firstName: request.suggestedPerson.firstName, lastName: request.suggestedPerson.lastName } : null,
  )
  const [picking, setPicking] = useState(false)
  const approve = useApiMutation(() => api.post(`/api/church/join-requests/${request.id}/approve`, { existingPersonId: linkTo?.id ?? null }), [['join-requests'], ['people'], ['admin-users']])
  const reject = useApiMutation(() => api.post(`/api/church/join-requests/${request.id}/reject`), [['join-requests']])

  const done = async (action: () => Promise<unknown>) => {
    await action()
    await reload()
  }

  return (
    <Card>
      <div className="flex flex-wrap items-start gap-3">
        <Avatar firstName={request.firstName} lastName={request.lastName} size="lg" />
        <div className="min-w-0 flex-1">
          <p className="font-semibold">{fullName(request)}</p>
          <p className="text-sm text-slate-500">{request.email}</p>
          <p className="text-xs text-slate-400">{formatDateTime(request.createdAt)}</p>
          {request.message && <p className="mt-2 rounded-xl bg-slate-50 px-3 py-2 text-sm text-slate-700">„{request.message}“</p>}
        </div>
      </div>
      <div className="mt-4 space-y-2 rounded-xl border border-slate-100 p-3">
        <p className="text-sm font-medium text-slate-700">{t('requests.linkQuestion')}</p>
        {linkTo ? (
          <p className="flex flex-wrap items-center gap-2 text-sm">
            <Badge color="indigo">{fullName(linkTo)}</Badge>
            {request.suggestedPerson?.personId === linkTo.id && (
              <span className={request.suggestedPerson.claimed ? 'text-xs font-medium text-emerald-700' : 'text-xs text-slate-500'}>
                {request.suggestedPerson.claimed ? t('requests.matchClaimed') : request.suggestedPerson.byEmail ? t('requests.matchEmail') : t('requests.matchName')}
              </span>
            )}
            <button type="button" onClick={() => setLinkTo(null)} className="text-xs text-slate-500 hover:underline">
              {t('requests.newPersonInstead')}
            </button>
          </p>
        ) : picking ? (
          <PersonPicker placeholder={t('editor.search')} onSelect={(person) => { setLinkTo(person); setPicking(false) }} />
        ) : (
          <p className="flex flex-wrap items-center gap-2 text-sm text-slate-600">
            {t('requests.willCreate')}
            <button type="button" onClick={() => setPicking(true)} className="text-indigo-700 hover:underline">
              {t('requests.pickExisting')}
            </button>
          </p>
        )}
      </div>
      <ErrorMessage error={approve.error ?? reject.error} />
      <div className="mt-3 flex justify-end gap-2">
        <Button variant="ghost" className="text-rose-700 hover:bg-rose-50" onClick={() => confirm(t('requests.rejectConfirm')) && done(() => reject.mutateAsync(undefined))}>
          <X size={16} /> {t('requests.reject')}
        </Button>
        <Button onClick={() => done(() => approve.mutateAsync(undefined))} disabled={approve.isPending}>
          <UserPlus size={16} /> {t('requests.approve')}
        </Button>
      </div>
    </Card>
  )
}

export function JoinRequestsPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const requests = useJoinRequests(ability.can('manage', 'Access'))
  const roleRequests = useRoleRequests(ability.can('manage', 'Access'))
  const settings = useChurchSettings(ability.can('manage', 'Church'))
  const link = settings.data ? `${location.origin}/join/${settings.data.inviteCode}` : ''

  return (
    <RequireAbility allowed={ability.can('manage', 'Access')}>
      <div className="mx-auto max-w-2xl space-y-4">
        <PageHeader title={t('requests.title')} subtitle={t('requests.subtitle')} />
        {(requests.isLoading || roleRequests.isLoading) && <Spinner />}
        <ErrorMessage error={requests.error ?? roleRequests.error} />
        {!!roleRequests.data?.length && <RoleRequests requests={roleRequests.data} />}
        {requests.data?.length === 0 && roleRequests.data?.length === 0 && (
          <Card className="flex flex-col items-center gap-3 py-8 text-center">
            <Inbox size={32} className="text-slate-300" />
            <p className="text-slate-600">{t('requests.none')}</p>
            {link && <CopyButton text={link} label={t('requests.copyInvite')} />}
          </Card>
        )}
        {!!requests.data?.length && <h2 className="pt-2 font-semibold">{`${t('requests.joinTitle')} (${requests.data.length})`}</h2>}
        {requests.data?.map((request) => <JoinRequestCard key={request.id} request={request} />)}
      </div>
    </RequireAbility>
  )
}

const emptyColumn: ColumnInput = { name: '', hint: null, color: 'sky', kind: 'People', serviceTypeId: null, allowSelfSignup: true, isActive: true }

function ColumnDialog({ column, onClose }: { column: ScheduleColumn | null; onClose: () => void }) {
  const { t } = useTranslation()
  const services = useServiceTypes()
  const [value, setValue] = useState<ColumnInput>(column ? { ...column } : emptyColumn)
  const save = useApiMutation(
    () => (column ? api.put(`/api/schedule/columns/${column.id}`, value) : api.post('/api/schedule/columns', value)),
    [['schedule-columns'], ['schedule']],
  )
  const set = <K extends keyof ColumnInput>(key: K, v: ColumnInput[K]) => setValue((current) => ({ ...current, [key]: v }))

  return (
    <Modal
      title={column ? t('columns.edit') : t('columns.add')}
      onClose={onClose}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={!value.name.trim() || save.isPending}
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
      <div className="space-y-4">
        <Field label={t('columns.name')}>
          <Input value={value.name} onChange={(e) => set('name', e.target.value)} placeholder={t('columns.namePlaceholder')} />
        </Field>
        <Field label={t('columns.hint')}>
          <Input value={value.hint ?? ''} onChange={(e) => set('hint', e.target.value || null)} placeholder={t('columns.hintPlaceholder')} />
        </Field>
        <div>
          <p className="mb-1 text-sm font-medium text-slate-700">{t('columns.color')}</p>
          <div className="flex flex-wrap gap-2">
            {colorKeys.map((key) => (
              <button
                key={key}
                type="button"
                onClick={() => set('color', key)}
                className={cx('h-8 w-8 rounded-full ring-offset-2', paletteFor(key).dot, value.color === key && 'ring-2 ring-slate-900')}
                aria-label={key}
              />
            ))}
          </div>
        </div>
        <Field label={t('columns.kind')}>
          <Select value={value.kind} onChange={(e) => set('kind', e.target.value as ColumnInput['kind'])}>
            <option value="People">{t('columns.kindPeople')}</option>
            <option value="Text">{t('columns.kindText')}</option>
          </Select>
        </Field>
        {value.kind === 'People' && (
          <>
            <Field label={t('columns.service')}>
              <Select value={value.serviceTypeId ?? ''} onChange={(e) => set('serviceTypeId', e.target.value || null)}>
                <option value="">{t('columns.noService')}</option>
                {services.data?.filter((s) => s.kind !== 'Role').map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name}
                  </option>
                ))}
              </Select>
            </Field>
            <Toggle checked={value.allowSelfSignup} onChange={(v) => set('allowSelfSignup', v)} label={t('columns.selfSignup')} disabled={!value.serviceTypeId} />
          </>
        )}
        <Toggle checked={value.isActive} onChange={(v) => set('isActive', v)} label={t('columns.active')} />
        <ErrorMessage error={save.error} />
      </div>
    </Modal>
  )
}

export function ColumnsPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const columns = useScheduleColumns()
  const [editing, setEditing] = useState<ScheduleColumn | null | 'new'>(null)
  const reorder = useApiMutation((ids: string[]) => api.put('/api/schedule/columns/order', { columnIds: ids }), [['schedule-columns'], ['schedule']])
  const remove = useApiMutation((id: string) => api.delete(`/api/schedule/columns/${id}`), [['schedule-columns'], ['schedule']])

  const move = (index: number, delta: number) => {
    const ids = (columns.data ?? []).map((c) => c.id)
    const [item] = ids.splice(index, 1)
    ids.splice(index + delta, 0, item)
    reorder.mutate(ids)
  }

  return (
    <RequireAbility allowed={ability.can('setup', 'Schedule')}>
      <div className="mx-auto max-w-3xl space-y-4">
        <PageHeader
          title={t('columns.title')}
          subtitle={t('columns.subtitle')}
          actions={
            <Button onClick={() => setEditing('new')}>
              <Plus size={16} /> {t('columns.add')}
            </Button>
          }
        />
        {columns.isLoading && <Spinner />}
        <ErrorMessage error={reorder.error ?? remove.error} />
        <Card className="p-0">
          {columns.data?.length === 0 && <Empty>{t('columns.none')}</Empty>}
          <ul className="divide-y divide-slate-100">
            {columns.data?.map((column, index) => (
              <li key={column.id} className={cx('flex items-center gap-3 px-4 py-3', !column.isActive && 'opacity-50')}>
                <span className={cx('h-4 w-4 shrink-0 rounded-full', paletteFor(column.color).dot)} />
                <div className="min-w-0 flex-1">
                  <p className="flex items-center gap-2 font-medium">
                    {column.name}
                    {!column.isActive && <EyeOff size={14} className="text-slate-400" />}
                  </p>
                  <p className="text-xs text-slate-500">
                    {column.kind === 'People' ? t('columns.kindPeople') : t('columns.kindText')}
                    {column.serviceTypeName && ` · ${column.serviceTypeName}`}
                    {column.allowSelfSignup && ` · ${t('columns.selfSignupShort')}`}
                    {column.hint && ` · ${column.hint}`}
                  </p>
                </div>
                <div className="flex items-center">
                  <Button variant="ghost" className="px-2" disabled={index === 0} onClick={() => move(index, -1)} aria-label={t('columns.up')}>
                    <ArrowUp size={16} />
                  </Button>
                  <Button variant="ghost" className="px-2" disabled={index === (columns.data?.length ?? 0) - 1} onClick={() => move(index, 1)} aria-label={t('columns.down')}>
                    <ArrowDown size={16} />
                  </Button>
                  <Button variant="ghost" className="px-2" onClick={() => setEditing(column)} aria-label={t('common.edit')}>
                    <Pencil size={16} />
                  </Button>
                  <Button
                    variant="ghost"
                    className="px-2 text-rose-600 hover:bg-rose-50"
                    aria-label={t('common.remove')}
                    onClick={() => confirm(column.entryCount ? t('columns.deleteFilled', { count: column.entryCount }) : t('columns.deleteConfirm')) && remove.mutate(column.id)}
                  >
                    <Trash2 size={16} />
                  </Button>
                </div>
              </li>
            ))}
          </ul>
        </Card>
        {editing && <ColumnDialog column={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      </div>
    </RequireAbility>
  )
}
