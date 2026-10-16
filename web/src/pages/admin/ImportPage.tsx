import { useState } from 'react'
import { api } from '../../api/client'
import { useApiMutation } from '../../api/hooks'
import type { ImportResult, ImportRowStatus } from '../../api/types'
import { Badge, Button, Card, ErrorMessage } from '../../components/ui'
import { importStatusLabel } from '../../lib/labels'

const statusColor: Record<ImportRowStatus, 'green' | 'indigo' | 'gray' | 'amber' | 'rose'> = {
  Create: 'green',
  Update: 'indigo',
  Unchanged: 'gray',
  PossibleDuplicate: 'amber',
  DuplicateInFile: 'amber',
  Invalid: 'rose',
}

/** Import lidí z CSV (export z Google Sheets): nejdřív náhled, potom import. Lze opakovat bez duplicit. */
export function ImportPage() {
  const [file, setFile] = useState<File | null>(null)
  const [result, setResult] = useState<ImportResult | null>(null)

  const send = (url: string) => {
    const form = new FormData()
    form.append('file', file!)
    return api.post<ImportResult>(url, form)
  }
  const preview = useApiMutation(() => send('/api/import/people/preview'), [])
  const commit = useApiMutation(() => send('/api/import/people'), [['people'], ['admin-users']])

  return (
    <div className="space-y-4">
      <Card title="Import lidí z CSV">
        <p className="mb-3 text-sm text-slate-600">
          V Google Sheets: Soubor → Stáhnout → CSV. Sloupce <b>Jméno</b>, <b>Příjmení</b>, volitelně <b>E-mail</b>, <b>Člen</b> (člen/nečlen) a{' '}
          <b>První návštěva</b> (např. 15.3.2025). Lidé se párují podle e-mailu – opakovaný import nevytvoří duplicity a nic nepřepíše, jen
          doplní chybějící údaje.
        </p>
        <div className="flex flex-wrap items-center gap-3">
          <input
            type="file"
            accept=".csv,text/csv"
            onChange={(e) => {
              setFile(e.target.files?.[0] ?? null)
              setResult(null)
            }}
            className="text-sm"
          />
          <Button variant="secondary" disabled={!file || preview.isPending} onClick={async () => setResult(await preview.mutateAsync(undefined))}>
            Náhled
          </Button>
          <Button
            disabled={!file || !result || result.committed || commit.isPending}
            onClick={async () => setResult(await commit.mutateAsync(undefined))}
          >
            Importovat
          </Button>
        </div>
        <div className="mt-3">
          <ErrorMessage error={preview.error ?? commit.error} />
        </div>
      </Card>

      {result && (
        <Card title={result.committed ? 'Import dokončen' : 'Náhled importu'}>
          <p className="mb-3 text-sm">
            Nových: <b>{result.created}</b> · doplněných: <b>{result.updated}</b> · beze změny: <b>{result.unchanged}</b> · přeskočených:{' '}
            <b>{result.skipped}</b>
          </p>
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase text-slate-500">
              <tr>
                <th className="py-2">Řádek</th>
                <th>Jméno</th>
                <th>Výsledek</th>
                <th>Poznámka</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {result.rows.map((row) => (
                <tr key={row.rowNumber}>
                  <td className="py-1 text-slate-500">{row.rowNumber}</td>
                  <td>{row.name ?? '—'}</td>
                  <td>
                    <Badge color={statusColor[row.status]}>{importStatusLabel[row.status]}</Badge>
                  </td>
                  <td className="text-slate-600">{row.message}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}
    </div>
  )
}
