import { Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { elderKeys, useElderPeople, useElderTasks } from '../../api/elders'
import { useApiMutation } from '../../api/hooks'
import type { ElderTask, ElderWho } from '../../api/types'
import { useAuth } from '../../auth/authContext'
import { AutoText } from '../../components/AutoText'
import { WhoPicker } from '../../components/WhoPicker'
import { Button, Card, Empty, ErrorMessage, Input, Spinner, Textarea, Toggle, cx } from '../../components/ui'
import { isFor, nobody } from '../../lib/elders'
import { rosterName, todayIso } from '../../lib/labels'

type TaskPatch = Partial<Omit<ElderTask, 'id'>>

/** Úkoly ze staršovstva: filtr podle staršího, ve výchozím stavu jen nevyřešené. */
export function TasksTab() {
  const { t } = useTranslation()
  const { church } = useAuth()
  const tasks = useElderTasks()
  const people = useElderPeople()
  const [person, setPerson] = useState<string | null>(null)
  const [onlyOpen, setOnlyOpen] = useState(true)
  const patch = useApiMutation((v: { id: string; body: TaskPatch }) => api.put(`/api/elders/tasks/${v.id}`, v.body), [elderKeys.tasks])
  const remove = useApiMutation((id: string) => api.delete(`/api/elders/tasks/${id}`), [elderKeys.tasks])

  if (tasks.isLoading) return <Spinner />
  const all = tasks.data ?? []
  const assigned = new Set(all.flatMap((task) => task.who.personIds))
  const me = church?.personId
  const filters = (people.data ?? [])
    .filter((p) => (p.isElder && !p.isArchived) || assigned.has(p.id))
    .sort((a, b) => Number(b.id === me) - Number(a.id === me))
  const open = (id: string | null) => all.filter((task) => !task.done && (id === null || isFor(task.who, id))).length
  const shown = all.filter((task) => (!onlyOpen || !task.done) && (person === null || isFor(task.who, person)))

  return (
    <div className="mx-auto max-w-5xl space-y-4">
      <NewTask />
      <div className="flex flex-wrap items-center gap-1.5" role="group" aria-label={t('elders.filter')}>
        {[{ id: null, label: t('elders.allTasks') }, ...filters.map((p) => ({ id: p.id, label: p.id === me ? t('elders.mine') : rosterName(p) }))].map((f) => (
          <button
            key={f.id ?? 'all'}
            type="button"
            aria-pressed={person === f.id}
            onClick={() => setPerson(f.id)}
            className={cx('rounded-full border px-3 py-1.5 text-sm', person === f.id ? 'border-indigo-600 bg-indigo-600 text-white' : 'border-slate-300 bg-white text-slate-700 hover:bg-slate-50')}
          >
            {f.label} <span className="opacity-60">{open(f.id)}</span>
          </button>
        ))}
        <div className="ml-auto">
          <Toggle checked={onlyOpen} onChange={setOnlyOpen} label={t('elders.onlyOpen')} />
        </div>
      </div>
      <ErrorMessage error={patch.error ?? remove.error ?? tasks.error} />
      <Card className="p-2">
        {shown.length === 0 && <Empty>{t('elders.noTasks')}</Empty>}
        <ul className="divide-y divide-slate-100">
          {shown.map((task) => (
            <li key={task.id} className={cx('flex flex-wrap items-start gap-x-2 px-1 py-2 sm:flex-nowrap', task.done && 'bg-emerald-50/60')}>
              <input
                type="checkbox"
                className="mt-1 h-5 w-5 shrink-0 accent-emerald-600"
                checked={task.done}
                aria-label={t('elders.solved')}
                onChange={(e) => patch.mutate({ id: task.id, body: { done: e.target.checked } })}
              />
              <div className="min-w-0 flex-1">
                <AutoText value={task.text} label={t('elders.task')} className={cx('font-medium', task.done && 'text-slate-500')} onSave={(text) => (text ? patch.mutateAsync({ id: task.id, body: { text } }) : Promise.reject(new Error('empty')))} />
                <AutoText value={task.note} label={t('elders.note')} placeholder={t('elders.addNote')} className="text-slate-600" onSave={(note) => patch.mutateAsync({ id: task.id, body: { note } })} />
              </div>
              <div className="order-last flex w-full items-center justify-between pl-7 sm:order-none sm:w-40 sm:shrink-0 sm:flex-col sm:items-start sm:pl-0">
                <WhoPicker value={task.who} everyone label={t('elders.who')} onChange={(who) => patch.mutate({ id: task.id, body: { who } })} />
                <input
                  type="date"
                  aria-label={t('elders.date')}
                  className="rounded-md bg-transparent px-2 text-xs text-slate-500 hover:bg-slate-100"
                  defaultValue={task.date}
                  key={task.date}
                  onBlur={(e) => e.target.value && e.target.value !== task.date && patch.mutate({ id: task.id, body: { date: e.target.value } })}
                />
              </div>
              <button
                type="button"
                title={t('elders.delete')}
                aria-label={t('elders.delete')}
                className="shrink-0 rounded-md p-1.5 text-rose-600 hover:bg-rose-50"
                onClick={() => confirm(t('elders.deleteTaskConfirm')) && remove.mutate(task.id)}
              >
                <Trash2 size={15} />
              </button>
            </li>
          ))}
        </ul>
      </Card>
    </div>
  )
}

function NewTask() {
  const { t } = useTranslation()
  const [text, setText] = useState('')
  const [who, setWho] = useState<ElderWho>(nobody)
  const [date, setDate] = useState(todayIso())
  const add = useApiMutation(() => api.post('/api/elders/tasks', { date, who, text }), [elderKeys.tasks])
  return (
    <Card title={t('elders.newTask')}>
      <Textarea rows={2} value={text} maxLength={5000} onChange={(e) => setText(e.target.value)} placeholder={t('elders.taskPlaceholder')} aria-label={t('elders.task')} />
      <div className="mt-2 flex flex-wrap items-center gap-2">
        <WhoPicker value={who} everyone label={t('elders.who')} placeholder={t('elders.who')} className="border border-slate-300" onChange={setWho} />
        <Input type="date" className="w-auto!" value={date} aria-label={t('elders.date')} onChange={(e) => setDate(e.target.value)} />
        <Button
          className="ml-auto"
          disabled={!text.trim() || !date || add.isPending}
          onClick={async () => {
            await add.mutateAsync(undefined)
            setText('')
            setWho(nobody)
          }}
        >
          <Plus size={16} /> {t('elders.addTask')}
        </Button>
      </div>
      <ErrorMessage error={add.error} />
    </Card>
  )
}
