import { CheckCircle2, ClipboardPaste, FileSpreadsheet, Sparkles } from 'lucide-react'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { useApiMutation, useScheduleCandidates } from '../../api/hooks'
import type { ScheduleImportResult } from '../../api/types'
import { useAppAbility } from '../../auth/authContext'
import { RequireAbility } from '../../auth/guards'
import { Badge, Button, Card, ErrorMessage, FilePicker, PageHeader, Select, Textarea, Toggle, cx } from '../../components/ui'
import { formatDate, fullName } from '../../lib/labels'

/** Průvodce přenosem rozpisu ze sheetu: 1) vložit / nahrát, 2) náhled, 3) import. */
export function ScheduleImportPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const [mode, setMode] = useState<'paste' | 'file'>('file')
  const [text, setText] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [createMissing, setCreateMissing] = useState(false)
  const [skipColumns, setSkipColumns] = useState(true)
  const [preview, setPreview] = useState<ScheduleImportResult | null>(null)
  const [result, setResult] = useState<ScheduleImportResult | null>(null)
  const [error, setError] = useState<unknown>(null)
  const [busy, setBusy] = useState(false)

  const queryClient = useQueryClient()
  const candidates = useScheduleCandidates((preview?.unknownNames.length ?? 0) > 0)
  const assign = useApiMutation((v: { name: string; personId: string }) => api.post('/api/schedule/import/alias', v), [['people'], ['person'], ['schedule']])

  const send = async (commit: boolean) => {
    setError(null)
    setBusy(true)
    try {
      let response: ScheduleImportResult
      if (mode === 'paste') {
        response = await api.post<ScheduleImportResult>(`/api/schedule/import/paste${commit ? '' : '/preview'}`, { text, createMissingPeople: createMissing, skipNewColumns: skipColumns })
      } else {
        const form = new FormData()
        form.append('file', file!)
        form.append('createMissingPeople', String(createMissing))
        form.append('skipNewColumns', String(skipColumns))
        response = await api.post<ScheduleImportResult>(`/api/schedule/import/file${commit ? '' : '/preview'}`, form)
      }
      if (commit) {
        setResult(response)
        await Promise.all([['schedule'], ['my-schedule'], ['songs'], ['song'], ['people']].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
      }
      else setPreview(response)
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  const ready = mode === 'paste' ? text.trim().length > 0 : !!file

  if (result) {
    return (
      <div className="mx-auto max-w-xl py-10 text-center">
        <CheckCircle2 size={48} className="mx-auto text-emerald-500" />
        <h1 className="mt-3 text-2xl font-bold">{t('import.done')}</h1>
        <p className="mt-2 text-slate-600">{t('import.doneText', { cells: result.filledCells, changes: result.changes.length, songs: result.songDays })}</p>
        <Link to="/schedule" className="mt-6 inline-block">
          <Button>{t('import.openSchedule')}</Button>
        </Link>
      </div>
    )
  }

  return (
    <RequireAbility allowed={ability.can('setup', 'Schedule')}>
      <div className="mx-auto max-w-3xl space-y-5">
        <PageHeader title={t('import.title')} subtitle={t('import.subtitle')} />

        <Card>
          <div className="mb-4 flex gap-2">
            <Button variant={mode === 'paste' ? 'primary' : 'secondary'} onClick={() => { setMode('paste'); setPreview(null) }}>
              <ClipboardPaste size={16} /> {t('import.paste')}
            </Button>
            <Button variant={mode === 'file' ? 'primary' : 'secondary'} onClick={() => { setMode('file'); setPreview(null) }}>
              <FileSpreadsheet size={16} /> {t('import.file')}
            </Button>
          </div>

          {mode === 'paste' ? (
            <div className="space-y-2">
              <ol className="list-decimal space-y-0.5 pl-5 text-sm text-slate-600">
                <li>{t('import.step1')}</li>
                <li>{t('import.step2')}</li>
                <li>{t('import.step3')}</li>
              </ol>
              <Textarea
                rows={8}
                value={text}
                onChange={(e) => { setText(e.target.value); setPreview(null) }}
                placeholder={t('import.pastePlaceholder')}
                className="font-mono text-xs"
              />
            </div>
          ) : (
            <div className="space-y-2">
              <p className="text-sm text-slate-600">{t('import.fileText')}</p>
              <FilePicker accept=".xlsx,.csv,.tsv,.txt" file={file} onChange={(f) => { setFile(f); setPreview(null) }} />
            </div>
          )}

          <div className="mt-4 border-t border-slate-100 pt-3">
            <Toggle checked={createMissing} onChange={(v) => { setCreateMissing(v); setPreview(null) }} label={t('import.createMissing')} />
            <p className="text-xs text-slate-500">{t('import.createMissingHint')}</p>
            <Toggle checked={skipColumns} onChange={(v) => { setSkipColumns(v); setPreview(null) }} label={t('import.skipColumns')} />
          </div>

          <ErrorMessage error={error} />
          <div className="mt-4 flex justify-end">
            <Button onClick={() => send(false)} disabled={!ready || busy}>
              <Sparkles size={16} /> {t('import.preview')}
            </Button>
          </div>
        </Card>

        {preview && (
          <Card title={t('import.previewTitle')}>
            <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
              {[
                [t('import.cells'), preview.filledCells],
                [t('import.changed'), preview.changes.length],
                [t('import.songDays'), preview.songDays],
                [t('import.unchanged'), preview.unchangedCells],
                [t('import.matched'), preview.matchedPeople],
                [t('import.skipped'), preview.skippedCells],
              ].map(([label, value]) => (
                <div key={label as string} className="rounded-xl bg-slate-50 p-3 text-center">
                  <p className="text-2xl font-bold">{value}</p>
                  <p className="text-xs text-slate-500">{label}</p>
                </div>
              ))}
            </div>

            {preview.filledCells + preview.changes.length + preview.songDays === 0 && <p className="mt-4 text-sm text-slate-600">{t('import.nothingNew')}</p>}

            {preview.changes.length > 0 && (
              <>
                <h3 className="mt-5 mb-2 text-sm font-semibold">{t('import.changes')}</h3>
                <ul className="max-h-72 space-y-1 overflow-y-auto text-sm">
                  {preview.changes.map((c) => (
                    <li key={`${c.date}|${c.column}`}>
                      <span className="text-slate-500">{formatDate(c.date)} · {c.column}:</span> <span className="text-slate-400 line-through">{c.old || t('import.changeEmpty')}</span> →{' '}
                      <span className="font-medium">{c.new || t('import.changeEmpty')}</span>
                    </li>
                  ))}
                </ul>
              </>
            )}

            <h3 className="mt-5 mb-2 text-sm font-semibold">{t('import.columns')}</h3>
            <ul className="grid gap-1 sm:grid-cols-2">
              {preview.columns.map((c) => (
                <li key={c.header} className="flex items-center gap-2 text-sm">
                  <span className="truncate text-slate-500">{c.header}</span>→<span className="font-medium">{c.columnName}</span>
                  {c.isNew && <Badge color={c.isSkipped ? 'gray' : 'amber'}>{t(c.isSkipped ? 'import.skippedColumn' : 'import.newColumn')}</Badge>}
                </li>
              ))}
            </ul>

            {preview.newPeople.length > 0 && (
              <>
                <h3 className="mt-5 mb-2 text-sm font-semibold">{t('import.newPeople')}</h3>
                <p className="flex flex-wrap gap-1">{preview.newPeople.map((n) => <Badge key={n} color="green">{n}</Badge>)}</p>
              </>
            )}
            {preview.unknownNames.length > 0 && (
              <>
                <h3 className="mt-5 mb-1 text-sm font-semibold">{t('import.unknown')}</h3>
                <p className="mb-2 text-xs text-slate-500">{t('import.unknownHint')}</p>
                <ul className="grid gap-2 sm:grid-cols-2">
                  {preview.unknownNames.map((name) => (
                    <li key={name} className="flex items-center gap-2 text-sm">
                      <span className="w-24 shrink-0 truncate font-medium" title={name}>{name}</span>
                      <Select
                        value=""
                        aria-label={`${t('import.whoIs')} ${name}`}
                        disabled={busy || assign.isPending}
                        onChange={async (e) => {
                          await assign.mutateAsync({ name, personId: e.target.value })
                          await send(false)
                        }}
                      >
                        <option value="">{t('import.keepText')}</option>
                        {(candidates.data ?? []).map((p) => <option key={p.id} value={p.id}>{fullName(p)}</option>)}
                      </Select>
                    </li>
                  ))}
                </ul>
                <ErrorMessage error={assign.error} />
              </>
            )}
            {preview.warnings.length > 0 && (
              <ul className={cx('mt-4 space-y-1 rounded-xl bg-amber-50 p-3 text-sm text-amber-900')}>
                {preview.warnings.map((w) => <li key={w}>{w}</li>)}
              </ul>
            )}
            <p className="mt-4 text-xs text-slate-500">{t('import.safe')}</p>
            <div className="mt-4 flex justify-end">
              <Button onClick={() => send(true)} disabled={busy || preview.days === 0}>
                {t('import.run')}
              </Button>
            </div>
          </Card>
        )}
      </div>
    </RequireAbility>
  )
}
