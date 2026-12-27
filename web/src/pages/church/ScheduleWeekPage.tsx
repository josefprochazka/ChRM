import { useQueryClient } from '@tanstack/react-query'
import { ArrowRight, CheckCircle2, Sparkles } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../../api/client'
import type { ScheduleImportResult } from '../../api/types'
import { useAppAbility } from '../../auth/authContext'
import { RequireAbility } from '../../auth/guards'
import { UnknownNames } from '../../components/UnknownNames'
import { Badge, Button, Card, ErrorMessage, PageHeader, Textarea, Toggle, cx } from '../../components/ui'
import { formatLongDate } from '../../lib/labels'

const headerKey = 'chrm.sheet.header'
const stateColor = { New: 'green', Changed: 'amber', Same: 'gray', Kept: 'indigo', Songs: 'gray' } as const

/**
 * Jeden týden ze starého sheetu (jen správce), dokud se nepřejde úplně sem. Vloží se jeden řádek;
 * nadpisy sloupců si prohlížeč zapamatuje z prvního vložení. Ostatních týdnů se to nedotkne.
 */
export function ScheduleWeekPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const queryClient = useQueryClient()
  const [header, setHeader] = useState(() => localStorage.getItem(headerKey) ?? '')
  const [editHeader, setEditHeader] = useState(!header)
  const [row, setRow] = useState('')
  const [overwrite, setOverwrite] = useState(false)
  const [preview, setPreview] = useState<ScheduleImportResult | null>(null)
  const [done, setDone] = useState<string | null>(null)
  const [error, setError] = useState<unknown>(null)
  const [busy, setBusy] = useState(false)

  const send = async (commit: boolean, replace = overwrite) => {
    setError(null)
    setBusy(true)
    try {
      const result = await api.post<ScheduleImportResult>('/api/schedule/import/week', { header: header || null, row, overwrite: replace, commit })
      if (header) {
        localStorage.setItem(headerKey, header)
        setEditHeader(false)
      }
      if (commit) {
        await Promise.all([['schedule'], ['my-schedule'], ['songs'], ['song']].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
        setDone(result.weekCells[0]?.date ?? '')
      } else setPreview(result)
    } catch (e) {
      setPreview(null)
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  if (done !== null) {
    return (
      <div className="mx-auto max-w-xl py-10 text-center">
        <CheckCircle2 size={48} className="mx-auto text-emerald-500" />
        <h1 className="mt-3 text-2xl font-bold">{t('week.done', { date: done && formatLongDate(done) })}</h1>
        <p className="mt-2 text-slate-600">{t('week.doneText')}</p>
        <div className="mt-6 flex flex-wrap justify-center gap-2">
          <Link to="/schedule">
            <Button>{t('import.openSchedule')}</Button>
          </Link>
          <Button
            variant="secondary"
            onClick={() => {
              setDone(null)
              setPreview(null)
              setRow('')
              setOverwrite(false)
            }}
          >
            {t('week.another')}
          </Button>
        </div>
      </div>
    )
  }

  const cells = preview?.weekCells ?? []
  const differs = overwrite || cells.some((c) => c.state === 'Kept' && c.sheet)

  return (
    <RequireAbility allowed={ability.can('manage', 'Access')}>
      <div className="mx-auto max-w-3xl space-y-5">
        <PageHeader title={t('week.title')} subtitle={t('week.subtitle')} />

        <Card>
          {editHeader ? (
            <label className="mb-4 block">
              <span className="mb-1 block text-sm font-semibold">{t('week.header')}</span>
              <span className="mb-2 block text-sm text-slate-600">{t('week.headerHint')}</span>
              <Textarea rows={2} value={header} onChange={(e) => { setHeader(e.target.value); setPreview(null) }} placeholder={t('import.pastePlaceholder')} className="font-mono text-xs" />
            </label>
          ) : (
            <p className="mb-4 text-sm text-slate-500">
              {t('week.headerSaved')}{' '}
              <button type="button" className="text-indigo-700 hover:underline" onClick={() => setEditHeader(true)}>
                {t('week.headerChange')}
              </button>
            </p>
          )}
          <label className="block">
            <span className="mb-1 block text-sm font-semibold">{t('week.row')}</span>
            <span className="mb-2 block text-sm text-slate-600">{t('week.rowHint')}</span>
            <Textarea rows={3} value={row} onChange={(e) => { setRow(e.target.value); setPreview(null) }} className="font-mono text-xs" />
          </label>
          <ErrorMessage error={error} />
          <div className="mt-4 flex justify-end">
            <Button onClick={() => send(false)} disabled={!row.trim() || busy}>
              <Sparkles size={16} /> {t('import.preview')}
            </Button>
          </div>
        </Card>

        {preview && (
          <Card title={cells[0] ? formatLongDate(cells[0].date) + ' ' + cells[0].date.slice(0, 4) : t('import.previewTitle')}>
            {cells.length === 0 && <p className="text-sm text-slate-600">{t('import.nothingNew')}</p>}
            <ul className="divide-y divide-slate-100">
              {cells.map((c) => (
                <li key={c.column} className="flex flex-wrap items-center gap-x-3 gap-y-1 py-2 text-sm">
                  <span className="w-full shrink-0 text-xs text-slate-500 sm:w-40 sm:text-sm">{c.column}</span>
                  <span className="flex min-w-0 flex-1 flex-wrap items-center gap-1.5">
                    {c.state === 'Changed' && (
                      <>
                        <span className="text-slate-400 line-through">{c.current}</span>
                        <ArrowRight size={14} className="text-slate-400" />
                      </>
                    )}
                    <span className={cx('font-medium', c.state === 'Same' && 'text-slate-500')}>{c.state === 'Songs' && preview.songDays === 0 ? t('week.songsRecorded') : (c.state === 'Kept' ? c.current : c.sheet) || t('import.changeEmpty')}</span>
                    {c.state === 'Kept' && c.sheet && <span className="text-slate-500">({t('week.inSheet', { text: c.sheet })})</span>}
                  </span>
                  <Badge color={stateColor[c.state]}>{t(c.state === 'Songs' && preview.songDays > 0 ? 'week.state.New' : `week.state.${c.state}`)}</Badge>
                </li>
              ))}
            </ul>

            {differs && (
              <div className="mt-3 rounded-xl border border-slate-200 p-3">
                <Toggle
                  checked={overwrite}
                  disabled={busy}
                  label={t('week.overwrite')}
                  onChange={(value) => {
                    setOverwrite(value)
                    void send(false, value)
                  }}
                />
              </div>
            )}
            {preview.songDays > 0 && <p className="mt-3 text-sm text-slate-600">{t('week.songs')}</p>}
            <UnknownNames names={preview.unknownNames} disabled={busy} onAssigned={() => send(false)} />
            {preview.warnings.length > 0 && (
              <ul className="mt-4 space-y-1 rounded-xl bg-amber-50 p-3 text-sm text-amber-900">
                {preview.warnings.map((w) => <li key={w}>{w}</li>)}
              </ul>
            )}
            <p className="mt-4 text-xs text-slate-500">{t('week.safe')}</p>
            <div className="mt-3 flex justify-end">
              <Button onClick={() => send(true)} disabled={busy || cells.length === 0}>
                {t('week.run')}
              </Button>
            </div>
          </Card>
        )}
      </div>
    </RequireAbility>
  )
}
