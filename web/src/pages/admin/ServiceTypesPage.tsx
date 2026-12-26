import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation, useServiceTypes } from '../../api/hooks'
import type { ServiceType } from '../../api/types'
import { Tag } from '../../components/Tag'
import { ColorPicker, TagForm } from '../../components/TagForm'
import { Badge, Button, Card, ErrorMessage, Input, Spinner } from '../../components/ui'

export function ServiceTypesPage() {
  const { t } = useTranslation()
  const serviceTypes = useServiceTypes(true)
  const [adding, setAdding] = useState(false)

  return (
    <>
      <Card title={t('admin.servicesTitle')} actions={<Button onClick={() => setAdding(true)}>{t('tags.newTag')}</Button>}>
        {serviceTypes.isLoading ? (
          <Spinner />
        ) : (
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase text-slate-500">
              <tr>
                <th className="py-2">{t('admin.serviceName')}</th>
                <th>{t('admin.serviceKind')}</th>
                <th className="text-right">{t('admin.servicePeople')}</th>
                <th />
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {serviceTypes.data?.map((s) => (
                <ServiceTypeRow key={s.id} serviceType={s} />
              ))}
            </tbody>
          </table>
        )}
      </Card>
      {adding && <TagForm onClose={() => setAdding(false)} />}
    </>
  )
}

function ServiceTypeRow({ serviceType }: { serviceType: ServiceType }) {
  const { t } = useTranslation()
  const [editing, setEditing] = useState(false)
  const [name, setName] = useState(serviceType.name)
  const [color, setColor] = useState(serviceType.color)
  const update = useApiMutation(
    (patch: { name?: string; isActive?: boolean; color?: string }) =>
      api.put(`/api/service-types/${serviceType.id}`, {
        name: patch.name ?? serviceType.name,
        description: serviceType.description,
        isActive: patch.isActive ?? serviceType.isActive,
        color: patch.color ?? serviceType.color,
      }),
    [['service-types'], ['people'], ['teams'], ['admin-users'], ['admin-permissions']],
  )

  return (
    <tr className={serviceType.isActive ? undefined : 'opacity-50'}>
      <td className="py-2">
        {editing ? (
          <div className="space-y-2">
            <Input value={name} onChange={(e) => setName(e.target.value)} />
            <ColorPicker value={color} onChange={setColor} />
            <Button
              onClick={async () => {
                await update.mutateAsync({ name, color })
                setEditing(false)
              }}
            >
              {t('common.save')}
            </Button>
          </div>
        ) : (
          <>
            <Tag name={serviceType.name} color={serviceType.color} /> {!serviceType.isActive && <Badge>{t('admin.inactive')}</Badge>}
          </>
        )}
        <ErrorMessage error={update.error} />
      </td>
      <td className="text-xs text-slate-500">{t(`teams.${serviceType.kind}`)}</td>
      <td className="text-right">{serviceType.peopleCount}</td>
      <td className="space-x-2 text-right text-xs">
        {!editing && (
          <button type="button" className="text-indigo-700 hover:underline" onClick={() => setEditing(true)}>
            {t('admin.rename')}
          </button>
        )}
        <button type="button" className="text-indigo-700 hover:underline" onClick={() => update.mutate({ isActive: !serviceType.isActive })}>
          {serviceType.isActive ? t('admin.deactivate') : t('admin.activate')}
        </button>
      </td>
    </tr>
  )
}
