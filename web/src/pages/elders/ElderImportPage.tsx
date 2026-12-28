import { useQueryClient } from '@tanstack/react-query'
import { Sparkles } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { elderKeys, useElderPeople } from '../../api/elders'
import type { ElderImportResult } from '../../api/types'
import { Button, Card, ErrorMessage, FilePicker, Select, Success } from '../../components/ui'
import { nameWithNickname } from '../../lib/labels'

/** Převod sheetu staršovstva: soubor → náhled a „kdo je kdo“ → převést. */
export function ElderImportPage() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const people = (useElderPeople().data ?? []).filter((p) => !p.isArchived)
  const [file, setFile] = useState<File | null>(null)
  const [aliases, setAliases] = useState<Record<string, string>>({})
  const [result, setResult] = useState<ElderImportResult | null>(null)
  const [error, setError] = useState<unknown>(null)
  const [busy, setBusy] = useState(false)

  const send = async (commit: boolean) => {
    setBusy(true)
    setError(null)
    try {
      const form = new FormData()
      form.append('file', file!)
      form.append('aliases', JSON.stringify(Object.fromEntries(Object.entries(aliases).filter(([, id]) => id))))
      form.append('commit', String(commit))
      setResult(await api.post<ElderImportResult>('/api/elders/import', form))
      if (commit) await Promise.all(Object.values(elderKeys).map((queryKey) => queryClient.invalidateQueries({ queryKey })))
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  const summary = result && t('elders.import.summary', { ...result })
  const nothing = !!result && result.meetings + result.topics + result.cases + result.tasks === 0

  if (result?.committed) {
    return (
      <div className="mx-auto max-w-2xl space-y-4">
        <Success>{t('elders.import.done')} {summary}</Success>
        <Link to="/elders" className="inline-block"><Button>{t('elders.import.open')}</Button></Link>
      </div>
    )
  }

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <Card title={t('elders.import.title')}>
        <p className="mb-3 text-sm text-slate-600">{t('elders.import.text')}</p>
        <FilePicker accept=".xlsx" file={file} onChange={(f) => { setFile(f); setResult(null); setAliases({}) }} />
        <div className="mt-4 flex justify-end">
          <Button disabled={!file || busy} onClick={() => void send(false)}><Sparkles size={16} /> {t('elders.import.preview')}</Button>
        </div>
        <ErrorMessage error={error} />
      </Card>

      {result && (
        <Card title={t('elders.import.previewTitle')}>
          <p className="text-sm">{nothing ? t('elders.import.nothing') : summary}</p>
          {result.skipped > 0 && <p className="mt-1 text-sm text-slate-500">{t('elders.import.skipped', { count: result.skipped })}</p>}
          {result.warnings.length > 0 && (
            <ul className="mt-3 space-y-1 rounded-lg bg-amber-50 p-3 text-sm text-amber-900">{result.warnings.map((w) => <li key={w}>{w}</li>)}</ul>
          )}
          {result.unknownNames.length > 0 && !nothing && (
            <div className="mt-4">
              <h3 className="text-sm font-semibold">{t('elders.import.whoIsWho')}</h3>
              <p className="mb-2 text-sm text-slate-500">{t('elders.import.whoIsWhoText')}</p>
              <ul className="space-y-1.5">
                {result.unknownNames.map((name) => (
                  <li key={name} className="grid grid-cols-[8rem_1fr] items-center gap-2 text-sm">
                    <span className="truncate font-medium">{name}</span>
                    <Select value={aliases[name] ?? ''} aria-label={name} onChange={(e) => setAliases({ ...aliases, [name]: e.target.value })}>
                      <option value="">{t('elders.import.keepText')}</option>
                      <optgroup label={t('elders.eldersGroup')}>{people.filter((p) => p.isElder).map((p) => <option key={p.id} value={p.id}>{nameWithNickname(p)}</option>)}</optgroup>
                      <optgroup label={t('elders.othersGroup')}>{people.filter((p) => !p.isElder).map((p) => <option key={p.id} value={p.id}>{nameWithNickname(p)}</option>)}</optgroup>
                    </Select>
                  </li>
                ))}
              </ul>
            </div>
          )}
          {!nothing && <div className="mt-4 flex justify-end"><Button disabled={busy} onClick={() => void send(true)}>{t('elders.import.run')}</Button></div>}
        </Card>
      )}
    </div>
  )
}
