import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation } from '../api/hooks'
import type { ServiceType } from '../api/types'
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

/** Nový štítek, nebo nová role. Jen pro správce. */
export function TagForm({ role, onClose }: { role?: boolean; onClose: (created?: ServiceType) => void }) {
  const { t } = useTranslation()
  const [name, setName] = useState('')
  const [color, setColor] = useState(role ? 'teal' : 'pink')
  const code = toCode(name)
  const create = useApiMutation(
    () => api.post<ServiceType>('/api/service-types', { code: role ? `role-${code}` : code, name: name.trim(), description: null, kind: role ? 'Role' : 'Service', color }),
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
        <ColorPicker value={color} onChange={setColor} />
        {name.trim() && <Tag name={name.trim()} color={color} />}
        <p className="text-sm text-slate-500">{t(role ? 'tags.roleNote' : 'tags.tagNote')}</p>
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
