import { useQuery } from '@tanstack/react-query'
import { NotebookPen, Pencil, Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation } from '../api/hooks'
import type { ElderNote } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { Button, Card, Empty, ErrorMessage, Field, Input, Modal, PageHeader, Spinner, Textarea } from '../components/ui'
import { formatLongDate, fullName, todayIso } from '../lib/labels'

interface Draft {
  id?: string
  meetingOn: string
  title: string
  body: string
}

/** Zápisky ze staršovstva – vidí jen role Starší a admin (server to hlídá znovu). */
export function EldersPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const allowed = ability.can('read', 'Elders')
  const notes = useQuery({ queryKey: ['elder-notes'], queryFn: () => api.get<ElderNote[]>('/api/elders/notes'), enabled: allowed })
  const [draft, setDraft] = useState<Draft | null>(null)
  const [open, setOpen] = useState<string | null>(null)

  const save = useApiMutation(
    (d: Draft) => {
      const body = { meetingOn: d.meetingOn, title: d.title, body: d.body }
      return d.id ? api.put(`/api/elders/notes/${d.id}`, body) : api.post('/api/elders/notes', body)
    },
    [['elder-notes']],
  )
  const remove = useApiMutation((id: string) => api.delete(`/api/elders/notes/${id}`), [['elder-notes']])

  const submit = async () => {
    if (!draft) return
    await save.mutateAsync(draft)
    setDraft(null)
  }

  return (
    <RequireAbility allowed={allowed}>
      <div className="mx-auto max-w-3xl space-y-4">
        <PageHeader
          title={t('elders.title')}
          subtitle={t('elders.subtitle')}
          actions={
            <Button onClick={() => { save.reset(); setDraft({ meetingOn: todayIso(), title: '', body: '' }) }}>
              <Plus size={16} /> {t('elders.add')}
            </Button>
          }
        />
        {notes.isLoading && <Spinner />}
        <ErrorMessage error={notes.error ?? remove.error} />
        {notes.data?.length === 0 && (
          <Card className="text-center">
            <NotebookPen className="mx-auto mb-2 text-emerald-600" size={32} />
            <Empty>{t('elders.none')}</Empty>
          </Card>
        )}
        {notes.data?.map((note) => (
          <Card key={note.id}>
            <button type="button" className="w-full text-left" onClick={() => setOpen(open === note.id ? null : note.id)}>
              <p className="text-xs font-medium tracking-wide text-emerald-700 uppercase">{formatLongDate(note.meetingOn)}</p>
              <p className="text-lg font-semibold">{note.title}</p>
              <p className="text-xs text-slate-500">{t('elders.author', { name: fullName(note.author) })}</p>
            </button>
            {open === note.id && (
              <div className="mt-3 space-y-3">
                <p className="text-sm whitespace-pre-wrap text-slate-800">{note.body}</p>
                <div className="flex gap-2">
                  <Button variant="secondary" onClick={() => { save.reset(); setDraft({ id: note.id, meetingOn: note.meetingOn, title: note.title, body: note.body }) }}>
                    <Pencil size={15} /> {t('elders.edit')}
                  </Button>
                  <Button variant="ghost" className="text-rose-700 hover:bg-rose-50" onClick={() => confirm(t('elders.deleteConfirm')) && remove.mutate(note.id)}>
                    <Trash2 size={15} /> {t('elders.delete')}
                  </Button>
                </div>
              </div>
            )}
          </Card>
        ))}
      </div>

      {draft && (
        <Modal
          title={draft.id ? t('elders.edit') : t('elders.add')}
          onClose={() => setDraft(null)}
          wide
          footer={
            <>
              <Button variant="secondary" onClick={() => setDraft(null)}>
                {t('common.cancel')}
              </Button>
              <Button onClick={submit} disabled={save.isPending || !draft.title.trim() || !draft.body.trim()}>
                {t('common.save')}
              </Button>
            </>
          }
        >
          <div className="space-y-3">
            <Field label={t('elders.meetingOn')}>
              <Input type="date" value={draft.meetingOn} onChange={(e) => setDraft({ ...draft, meetingOn: e.target.value })} />
            </Field>
            <Field label={t('elders.noteTitle')}>
              <Input value={draft.title} maxLength={200} onChange={(e) => setDraft({ ...draft, title: e.target.value })} placeholder={t('elders.titlePlaceholder')} />
            </Field>
            <Field label={t('elders.body')}>
              <Textarea rows={12} value={draft.body} onChange={(e) => setDraft({ ...draft, body: e.target.value })} />
            </Field>
            <ErrorMessage error={save.error} />
          </div>
        </Modal>
      )}
    </RequireAbility>
  )
}
