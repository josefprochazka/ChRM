import { useMusicians } from '../api/hooks'
import { useCanViewSection } from '../auth/abilityHooks'
import { RequireAbility } from '../auth/guards'
import { Card, Empty, ErrorMessage, PageHeader, Spinner } from '../components/ui'
import { fullName } from '../lib/labels'

/** Ukázka sekce omezené na službu (štítek „hudebnik“), ne na roli. */
export function MusicPage() {
  const canView = useCanViewSection('music')
  const musicians = useMusicians(canView)

  return (
    <RequireAbility allowed={canView}>
      <PageHeader title="Hudební sekce" subtitle="Vidí jen lidé se službou Hudebník (a admin)" />
      <Card title="Hudebníci">
        {musicians.isLoading ? (
          <Spinner />
        ) : musicians.error ? (
          <ErrorMessage error={musicians.error} />
        ) : (musicians.data ?? []).length === 0 ? (
          <Empty>Zatím nikdo nemá službu Hudebník.</Empty>
        ) : (
          <ul className="divide-y divide-slate-100 text-sm">
            {musicians.data!.map((m) => (
              <li key={m.id} className="py-2">
                {fullName(m)}
              </li>
            ))}
          </ul>
        )}
      </Card>
    </RequireAbility>
  )
}
