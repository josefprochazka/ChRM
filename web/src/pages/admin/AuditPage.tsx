import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useAudit } from '../../api/hooks'
import { Button, Card, ErrorMessage, Spinner } from '../../components/ui'
import { auditActionLabel, formatDateTime, fullName } from '../../lib/labels'

export function AuditPage() {
  const { t } = useTranslation()
  const [page, setPage] = useState(1)
  const audit = useAudit(page)

  if (audit.isLoading) return <Spinner />
  if (audit.error) return <ErrorMessage error={audit.error} />
  const data = audit.data!

  return (
    <Card title={t('admin.auditTitle')}>
      <table className="w-full text-left text-sm">
        <thead className="text-xs uppercase text-slate-500">
          <tr>
            <th className="py-2">{t('admin.when')}</th>
            <th>{t('admin.who')}</th>
            <th>{t('admin.what')}</th>
            <th>{t('admin.whom')}</th>
            <th>{t('admin.detail')}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {data.items.map((entry) => (
            <tr key={entry.id}>
              <td className="whitespace-nowrap py-1 text-slate-500">{formatDateTime(entry.occurredAt)}</td>
              <td>{entry.actor ? fullName(entry.actor) : t('admin.system')}</td>
              <td>{auditActionLabel[entry.action] ?? entry.action}</td>
              <td>{entry.target ? fullName(entry.target) : '—'}</td>
              <td className="font-mono text-xs text-slate-500">{entry.details}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {data.totalPages > 1 && (
        <div className="mt-3 flex items-center justify-end gap-2 text-sm">
          <Button variant="secondary" disabled={page === 1} onClick={() => setPage((p) => p - 1)}>
            {t('admin.newer')}
          </Button>
          <span>
            {page} / {data.totalPages}
          </span>
          <Button variant="secondary" disabled={page >= data.totalPages} onClick={() => setPage((p) => p + 1)}>
            {t('admin.older')}
          </Button>
        </div>
      )}
    </Card>
  )
}
