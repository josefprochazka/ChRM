import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { useApiMutation } from '../../api/hooks'
import type { ImportResult, ImportRowStatus } from '../../api/types'
import { Badge, Button, Card, ErrorMessage, FilePicker, Success } from '../../components/ui'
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
  const { t } = useTranslation()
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
      <Card title={t('admin.importTitle')}>
        <p className="mb-3 text-sm text-slate-600">
          {t('admin.importText1')} <b>{t('admin.importText2')}</b> {t('admin.importText3')}
        </p>
        <div className="flex flex-wrap items-center gap-3">
          <FilePicker
            accept=".csv,text/csv"
            file={file}
            onChange={(f) => {
              setFile(f)
              setResult(null)
              preview.reset()
              commit.reset()
            }}
          />
          <Button variant="secondary" disabled={!file || preview.isPending} onClick={async () => setResult(await preview.mutateAsync(undefined))}>
            {t('admin.preview')}
          </Button>
          <Button
            disabled={!file || !result || result.committed || commit.isPending}
            onClick={async () => setResult(await commit.mutateAsync(undefined))}
          >
            {t('admin.import')}
          </Button>
        </div>
        <div className="mt-3 space-y-2">
          <ErrorMessage error={preview.error ?? commit.error} />
          {result?.committed && <Success>{t('admin.importDoneText', { created: result.created, updated: result.updated })}</Success>}
        </div>
      </Card>

      {result && (
        <Card title={result.committed ? t('admin.importDone') : t('admin.importPreview')}>
          <p className="mb-3 text-sm">
            {t('admin.importCounts', { created: result.created, updated: result.updated, unchanged: result.unchanged, skipped: result.skipped })}
          </p>
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase text-slate-500">
              <tr>
                <th className="py-2">{t('admin.row')}</th>
                <th>{t('people.name')}</th>
                <th>{t('admin.result')}</th>
                <th>{t('admin.note')}</th>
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
