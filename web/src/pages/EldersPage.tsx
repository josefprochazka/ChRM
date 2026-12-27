import { useQuery } from '@tanstack/react-query'
import { FileText, NotebookPen, Plus } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router'
import { api } from '../api/client'
import { useApiMutation } from '../api/hooks'
import type { ElderNoteListItem } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { Button, Card, Empty, ErrorMessage, PageHeader, Spinner } from '../components/ui'
import { formatDateTime, formatLongDate, fullName, todayIso } from '../lib/labels'
import { emptyDoc } from '../lib/noteDoc'

/** Zápisy ze staršovstva – vidí jen role Starší, Vikář a správce (server to hlídá znovu). Klik otevře dokument. */
export function EldersPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const allowed = useAppAbility().can('read', 'Elders')
  const notes = useQuery({ queryKey: ['elder-notes'], queryFn: () => api.get<ElderNoteListItem[]>('/api/elders/notes'), enabled: allowed })
  const create = useApiMutation(
    () => api.post<{ id: string }>('/api/elders/notes', { meetingOn: todayIso(), title: t('elders.defaultTitle'), body: JSON.stringify(emptyDoc) }),
    [['elder-notes']],
  )

  return (
    <RequireAbility allowed={allowed}>
      <div className="mx-auto max-w-3xl space-y-4">
        <PageHeader
          title={t('elders.title')}
          subtitle={t('elders.subtitle')}
          actions={
            <Button disabled={create.isPending} onClick={async () => navigate(`/elders/${(await create.mutateAsync(undefined)).id}`)}>
              <Plus size={16} /> {t('elders.add')}
            </Button>
          }
        />
        {notes.isLoading && <Spinner />}
        <ErrorMessage error={notes.error ?? create.error} />
        {notes.data?.length === 0 && (
          <Card className="text-center">
            <NotebookPen className="mx-auto mb-2 text-emerald-600" size={32} />
            <Empty>{t('elders.none')}</Empty>
          </Card>
        )}
        {!!notes.data?.length && (
          <Card className="p-0">
            <ul className="divide-y divide-slate-100">
              {notes.data.map((note) => (
                <li key={note.id}>
                  <Link to={`/elders/${note.id}`} className="flex items-center gap-3 px-4 py-3 hover:bg-slate-50">
                    <FileText size={22} className="shrink-0 text-indigo-500" />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate font-medium">{note.title}</span>
                      <span className="block text-xs text-slate-500">
                        {formatLongDate(note.meetingOn)} · {fullName(note.author)}
                        {note.updatedAt && ` · ${t('elders.updated', { date: formatDateTime(note.updatedAt) })}`}
                      </span>
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          </Card>
        )}
      </div>
    </RequireAbility>
  )
}
