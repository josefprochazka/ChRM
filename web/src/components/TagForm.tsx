import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation } from '../api/hooks'
import type { ServiceKind, ServiceType } from '../api/types'
import { colorKeys, paletteFor } from '../lib/palette'
import { Tag } from './Tag'
import { Button, ErrorMessage, Field, Input, Modal, cx } from './ui'

/** „Vedoucí kávy“ → „vedouci-kavy“ – stálý klíč, uživatel ho nevidí. */
const toCode = (name: string) =>
  name
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 40)

/** Nový štítek (služba, vedení), nebo nová role. Jen pro správce. */
export function TagForm({ role, onClose }: { role?: boolean; onClose: (created?: ServiceType) => void }) {
  const { t } = useTranslation()
  const [name, setName] = useState('')
  const [kind, setKind] = useState<ServiceKind>(role ? 'Role' : 'Leadership')
  const [color, setColor] = useState(role ? 'teal' : 'pink')
  const code = toCode(name)
  const create = useApiMutation(
    () => api.post<ServiceType>('/api/service-types', { code: role ? `role-${code}` : code, name: name.trim(), description: null, kind, color }),
    [['service-types'], ['teams'], ['admin-permissions']],
  )

  return (
    <Modal
      title={t(role ? 'tags.newRole' : 'tags.newTag')}
      onClose={() => onClose()}
      footer={
        <>
          <Button variant="ghost" onClick={() => onClose()}>
            {t('common.cancel')}
          </Button>
          <Button disabled={!code || create.isPending} onClick={async () => onClose(await create.mutateAsync(undefined))}>
            {t('common.add')}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <Field label={t('tags.name')}>
          <Input autoFocus value={name} maxLength={100} placeholder={t(role ? 'tags.rolePlaceholder' : 'tags.tagPlaceholder')} onChange={(e) => setName(e.target.value)} />
        </Field>
        {!role && (
          <div className="grid grid-cols-2 gap-2">
            {(['Leadership', 'Service'] as const).map((k) => (
              <button
                key={k}
                type="button"
                aria-pressed={kind === k}
                onClick={() => setKind(k)}
                className={cx('rounded-xl border p-3 text-left text-sm', kind === k ? 'border-indigo-600 bg-indigo-50' : 'border-slate-200 hover:bg-slate-50')}
              >
                <b className="block">{t(`teams.${k}`)}</b>
                <span className="text-xs text-slate-500">{t(`tags.hint${k}`)}</span>
              </button>
            ))}
          </div>
        )}
        <ColorPicker value={color} onChange={setColor} />
        {name.trim() && <Tag name={name.trim()} color={color} />}
        {role && <p className="text-sm text-slate-500">{t('tags.roleNote')}</p>}
        <ErrorMessage error={create.error} />
      </div>
    </Modal>
  )
}

export function ColorPicker({ value, onChange }: { value: string; onChange: (color: string) => void }) {
  return (
    <div className="flex flex-wrap gap-2">
      {colorKeys.map((color) => (
        <button
          key={color}
          type="button"
          aria-label={color}
          aria-pressed={value === color}
          onClick={() => onChange(color)}
          className={cx('h-6 w-6 rounded-full', paletteFor(color).dot, value === color && 'ring-2 ring-slate-900 ring-offset-2')}
        />
      ))}
    </div>
  )
}
