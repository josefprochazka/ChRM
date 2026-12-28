import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../api/client'
import { elderKeys, useMyElderTasks } from '../api/elders'
import { useApiMutation } from '../api/hooks'
import { formatDate } from '../lib/labels'
import { Card, ErrorMessage } from './ui'

/** Moje nevyřešené úkoly ze staršovstva na přehledu kostela. Vykresluje se jen staršímu, vikáři a správci. */
export function MyElderTasks() {
  const { t } = useTranslation()
  const tasks = useMyElderTasks()
  const done = useApiMutation((id: string) => api.put(`/api/elders/tasks/${id}`, { done: true }), [elderKeys.tasks])
  if (!tasks.data?.length) return null
  return (
    <Card
      title={<>{t('elders.myTasks')} <span className="font-normal text-slate-400">{tasks.data.length}</span></>}
      actions={<Link to="/elders/tasks" className="text-sm text-indigo-700 hover:underline">{t('elders.allTasksLink')}</Link>}
    >
      <ul className="space-y-2">
        {tasks.data.map((task) => (
          <li key={task.id}>
            <label className="flex cursor-pointer items-start gap-3 text-sm">
              <input
                type="checkbox"
                className="mt-0.5 h-5 w-5 shrink-0 accent-emerald-600"
                checked={done.isPending && done.variables === task.id}
                disabled={done.isPending}
                aria-label={`${t('elders.solved')}: ${task.text}`}
                onChange={() => done.mutate(task.id)}
              />
              <span className="min-w-0 whitespace-pre-line">
                {task.text}
                <span className="block text-xs text-slate-500">
                  {formatDate(task.date)}
                  {task.who.everyone && ` · ${t('elders.everyone')}`}
                </span>
              </span>
            </label>
          </li>
        ))}
      </ul>
      <ErrorMessage error={done.error} />
    </Card>
  )
}
