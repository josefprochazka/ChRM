import { useState } from 'react'
import { api } from '../../api/client'
import { useApiMutation, useServiceTypes } from '../../api/hooks'
import type { ServiceType } from '../../api/types'
import { Badge, Button, Card, ErrorMessage, Field, Input, Spinner } from '../../components/ui'

export function ServiceTypesPage() {
  const serviceTypes = useServiceTypes(true)
  const [code, setCode] = useState('')
  const [name, setName] = useState('')
  const create = useApiMutation(() => api.post('/api/service-types', { code, name, description: null }), [['service-types']])

  return (
    <div className="grid gap-4 lg:grid-cols-3">
      <Card title="Služby" className="lg:col-span-2">
        {serviceTypes.isLoading ? (
          <Spinner />
        ) : (
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase text-slate-500">
              <tr>
                <th className="py-2">Název</th>
                <th>Kód</th>
                <th className="text-right">Lidí</th>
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
      <Card title="Nová služba">
        <form
          className="space-y-3"
          onSubmit={async (e) => {
            e.preventDefault()
            await create.mutateAsync(undefined)
            setCode('')
            setName('')
          }}
        >
          <Field label="Název (např. Zvukař)">
            <Input value={name} onChange={(e) => setName(e.target.value)} />
          </Field>
          <Field label="Kód – stálý klíč pro oprávnění (např. zvukar)">
            <Input value={code} onChange={(e) => setCode(e.target.value.toLowerCase())} pattern="[a-z0-9]+(-[a-z0-9]+)*" />
          </Field>
          <ErrorMessage error={create.error} />
          <Button type="submit" disabled={!code || !name || create.isPending}>
            Přidat
          </Button>
        </form>
      </Card>
    </div>
  )
}

function ServiceTypeRow({ serviceType }: { serviceType: ServiceType }) {
  const [editing, setEditing] = useState(false)
  const [name, setName] = useState(serviceType.name)
  const update = useApiMutation(
    (patch: { name?: string; isActive?: boolean }) =>
      api.put(`/api/service-types/${serviceType.id}`, {
        name: patch.name ?? serviceType.name,
        description: serviceType.description,
        isActive: patch.isActive ?? serviceType.isActive,
      }),
    [['service-types'], ['people']],
  )

  return (
    <tr className={serviceType.isActive ? undefined : 'opacity-50'}>
      <td className="py-2">
        {editing ? (
          <div className="flex gap-2">
            <Input value={name} onChange={(e) => setName(e.target.value)} />
            <Button
              onClick={async () => {
                await update.mutateAsync({ name })
                setEditing(false)
              }}
            >
              Uložit
            </Button>
          </div>
        ) : (
          <>
            {serviceType.name} {!serviceType.isActive && <Badge>neaktivní</Badge>}
          </>
        )}
        <ErrorMessage error={update.error} />
      </td>
      <td className="font-mono text-xs text-slate-500">{serviceType.code}</td>
      <td className="text-right">{serviceType.peopleCount}</td>
      <td className="space-x-2 text-right text-xs">
        {!editing && (
          <button type="button" className="text-indigo-700 hover:underline" onClick={() => setEditing(true)}>
            přejmenovat
          </button>
        )}
        <button type="button" className="text-indigo-700 hover:underline" onClick={() => update.mutate({ isActive: !serviceType.isActive })}>
          {serviceType.isActive ? 'deaktivovat' : 'aktivovat'}
        </button>
      </td>
    </tr>
  )
}
