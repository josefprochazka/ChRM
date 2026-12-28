import { ArrowDown, ArrowUp, CalendarClock, CalendarPlus, ChevronDown, ChevronRight, Plus, Trash2 } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { elderKeys, useElderAgenda } from '../../api/elders'
import { useApiMutation } from '../../api/hooks'
import type { ElderAgendaItem, ElderMeeting, ElderWho } from '../../api/types'
import { AutoText } from '../../components/AutoText'
import { WhoPicker } from '../../components/WhoPicker'
import { Button, Card, Empty, ErrorMessage, Field, Input, Spinner, cx } from '../../components/ui'
import { formatMinutes, itemStarts, parseMinutes, splitMeetings } from '../../lib/elders'
import { addDaysIso, formatDate, formatDayMonth, formatLongDate, todayIso } from '../../lib/labels'

type ItemPatch = Partial<{ topic: string; who: ElderWho; comment: string; minutes: number; done: boolean; decision: string }>

const page = 10

/** V Zamyšlení se vybírá jeden ze starších. */
const isDevotion = (topic: string | null) => /^(zamyšlení|devotion)/i.test(topic ?? '')

/** Agenda setkání: nejbližší setkání otevřené, pod ním další, proběhlá a témata na příště. */
export function AgendaTab() {
  const { t } = useTranslation()
  const [take, setTake] = useState(page)
  const agenda = useElderAgenda(take)
  const actions = useAgendaActions()

  if (agenda.isLoading) return <Spinner />
  if (!agenda.data) return <ErrorMessage error={agenda.error} />
  const { meetings, backlog, hasMore } = agenda.data
  const { current, later, past } = splitMeetings(meetings, todayIso())
  const targets = [...(current ? [current] : []), ...later]
  const shared = { targets, actions }

  return (
    <div className="space-y-5">
      <NewMeeting latest={meetings[0]?.date} open={!current} />
      <ErrorMessage error={actions.error ?? agenda.error} />

      {current && <MeetingCard key={current.id} meeting={current} initiallyOpen current {...shared} />}

      <Card title={t('elders.backlog')}>
        <p className="-mt-2 mb-2 text-sm text-slate-500">{t('elders.backlogText')}</p>
        <ul className="divide-y divide-slate-100">
          {backlog.map((item) => (
            <li key={item.id} className="flex items-start gap-1 py-0.5">
              <AutoText value={item.topic} label={t('elders.topic')} placeholder={t('elders.topicPlaceholder')} onSave={(topic) => actions.patch(item.id, { topic })} />
              {current && (
                <Button variant="ghost" className="shrink-0 px-2 py-1" onClick={() => actions.move(item.id, current.id)}>
                  <CalendarPlus size={15} /> {t('elders.toMeeting', { date: formatDayMonth(current.date) })}
                </Button>
              )}
              <DeleteItem item={item} actions={actions} />
            </li>
          ))}
        </ul>
        <Button variant="ghost" disabled={actions.busy} onClick={() => actions.add(null)}>
          <Plus size={16} /> {t('elders.addTopic')}
        </Button>
      </Card>

      {later.length > 0 && <Section title={t('elders.laterMeetings')} meetings={later} {...shared} />}
      {past.length > 0 && <Section title={t('elders.pastMeetings')} meetings={past} {...shared} />}
      {hasMore && (
        <div className="text-center">
          <Button variant="secondary" disabled={agenda.isFetching && agenda.isPlaceholderData} onClick={() => setTake(take + 20)}>
            {t('elders.loadOlder')}
          </Button>
        </div>
      )}
    </div>
  )
}

function useAgendaActions() {
  const keys = [elderKeys.agenda]
  const patch = useApiMutation((v: { id: string; body: ItemPatch }) => api.put(`/api/elders/items/${v.id}`, v.body), keys)
  const add = useApiMutation((meetingId: string | null) => api.post('/api/elders/items', { meetingId }), keys)
  const move = useApiMutation((v: { id: string; meetingId: string | null; position?: number }) => api.post(`/api/elders/items/${v.id}/move`, { meetingId: v.meetingId, position: v.position }), keys)
  const remove = useApiMutation((id: string) => api.delete(`/api/elders/items/${id}`), keys)
  const editMeeting = useApiMutation((m: { id: string; date: string; startMinutes: number }) => api.put(`/api/elders/meetings/${m.id}`, { date: m.date, startMinutes: m.startMinutes }), keys)
  const removeMeeting = useApiMutation((id: string) => api.delete(`/api/elders/meetings/${id}`), keys)
  return {
    patch: (id: string, body: ItemPatch) => patch.mutateAsync({ id, body }),
    add: (meetingId: string | null) => add.mutate(meetingId),
    move: (id: string, meetingId: string | null, position?: number) => move.mutate({ id, meetingId, position }),
    remove: (id: string) => remove.mutate(id),
    editMeeting: (id: string, date: string, startMinutes: number) => editMeeting.mutate({ id, date, startMinutes }),
    removeMeeting: (id: string) => removeMeeting.mutate(id),
    busy: add.isPending || move.isPending,
    error: patch.error ?? add.error ?? move.error ?? remove.error ?? editMeeting.error ?? removeMeeting.error,
  }
}

type Actions = ReturnType<typeof useAgendaActions>

function NewMeeting({ latest, open: initiallyOpen }: { latest?: string; open: boolean }) {
  const { t } = useTranslation()
  const [opened, setOpened] = useState(false)
  const [chosen, setChosen] = useState<string | null>(null)
  const [time, setTime] = useState('20:00')
  const create = useApiMutation((v: { date: string; startMinutes: number }) => api.post('/api/elders/meetings', v), [elderKeys.agenda])

  // Setkání bývají po týdnu ve stejný den, tak se nabídne další po tom posledním.
  let next = latest ? addDaysIso(latest, 7) : todayIso()
  while (next < todayIso()) next = addDaysIso(next, 7)
  const date = chosen ?? next
  const start = parseMinutes(time)

  if (!opened && !initiallyOpen) {
    return (
      <div className="flex justify-end">
        <Button onClick={() => setOpened(true)}>
          <Plus size={16} /> {t('elders.newMeeting')}
        </Button>
      </div>
    )
  }
  return (
    <Card title={t('elders.newMeeting')}>
      <div className="flex flex-wrap items-end gap-3">
        <Field label={t('elders.date')}>
          <Input type="date" value={date} onChange={(e) => setChosen(e.target.value)} />
        </Field>
        <Field label={t('elders.start')}>
          <Input type="time" value={time} onChange={(e) => setTime(e.target.value)} />
        </Field>
        <Button
          disabled={!date || start === null || create.isPending}
          onClick={async () => {
            await create.mutateAsync({ date, startMinutes: start! })
            setOpened(false)
            setChosen(null)
          }}
        >
          {t('elders.createMeeting')}
        </Button>
        {opened && !initiallyOpen && (
          <Button variant="ghost" onClick={() => setOpened(false)}>
            {t('common.cancel')}
          </Button>
        )}
      </div>
      <p className="mt-2 text-sm text-slate-500">{t('elders.newMeetingText')}</p>
      <ErrorMessage error={create.error} />
    </Card>
  )
}

function Section({ title, meetings, ...shared }: { title: string; meetings: ElderMeeting[]; targets: ElderMeeting[]; actions: Actions }) {
  return (
    <section className="space-y-2">
      <h2 className="text-sm font-semibold text-slate-500">{title}</h2>
      {meetings.map((m) => (
        <MeetingCard key={m.id} meeting={m} {...shared} />
      ))}
    </section>
  )
}

function MeetingCard({ meeting, targets, actions, current, initiallyOpen = false }: { meeting: ElderMeeting; targets: ElderMeeting[]; actions: Actions; current?: boolean; initiallyOpen?: boolean }) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(initiallyOpen)
  const starts = itemStarts(meeting.startMinutes, meeting.items)
  const topics = meeting.items.map((i) => i.topic).filter((topic) => topic && !isDevotion(topic))

  return (
    <section className={cx('rounded-2xl border bg-white shadow-sm', current ? 'border-indigo-300 ring-2 ring-indigo-100' : 'border-slate-200')}>
      <header className="flex flex-wrap items-center gap-x-3 gap-y-1 px-3 py-2">
        <button type="button" aria-expanded={open} onClick={() => setOpen(!open)} className="flex min-w-0 flex-1 basis-60 items-center gap-2 py-1 text-left">
          {open ? <ChevronDown size={18} className="shrink-0 text-slate-400" /> : <ChevronRight size={18} className="shrink-0 text-slate-400" />}
          <span className="min-w-0">
            <span className="block font-semibold">
              {formatLongDate(meeting.date)} {meeting.date.slice(0, 4)}
              {current && <span className="ml-2 rounded-full bg-indigo-100 px-2 py-0.5 text-xs font-medium text-indigo-800">{t('elders.nearest')}</span>}
            </span>
            {!open && <span className="block truncate text-xs text-slate-500">{topics.join(' · ')}</span>}
          </span>
        </button>
        {open && (
          <div className="flex items-center gap-1 text-sm">
            <Input
              type="date"
              aria-label={t('elders.date')}
              className="w-auto! py-1"
              defaultValue={meeting.date}
              key={`d${meeting.date}`}
              onBlur={(e) => e.target.value && e.target.value !== meeting.date && actions.editMeeting(meeting.id, e.target.value, meeting.startMinutes)}
            />
            <Input
              type="time"
              aria-label={t('elders.start')}
              className="w-auto! py-1"
              defaultValue={formatMinutes(meeting.startMinutes)}
              key={`t${meeting.startMinutes}`}
              onBlur={(e) => {
                const start = parseMinutes(e.target.value)
                if (start !== null && start !== meeting.startMinutes) actions.editMeeting(meeting.id, meeting.date, start)
              }}
            />
            <Button
              variant="ghost"
              className="px-2 text-rose-700 hover:bg-rose-50"
              title={t('elders.deleteMeeting')}
              aria-label={t('elders.deleteMeeting')}
              onClick={() => confirm(t('elders.deleteMeetingConfirm', { date: formatDate(meeting.date) })) && actions.removeMeeting(meeting.id)}
            >
              <Trash2 size={16} />
            </Button>
          </div>
        )}
      </header>
      {open && (
        <div className="border-t border-slate-100 px-2 pb-2">
          <div className={cx('hidden border-b border-slate-100 px-1 py-1.5 text-xs font-medium text-slate-500 lg:grid', columns)}>
            <span>{t('elders.time')}</span>
            <span className="pl-2">{t('elders.topic')}</span>
            <span className="pl-2">{t('elders.who')}</span>
            <span className="pl-2">{t('elders.comment')}</span>
            <span>{t('elders.minutes')}</span>
            <span>{t('elders.done')}</span>
            <span className="pl-2">{t('elders.decision')}</span>
          </div>
          {meeting.items.length === 0 && <Empty>{t('elders.noItems')}</Empty>}
          <ol className="divide-y divide-slate-100">
            {meeting.items.map((item, index) => (
              <ItemRow key={item.id} item={item} index={index} start={starts[index]} meeting={meeting} targets={targets} actions={actions} />
            ))}
          </ol>
          <div className="mt-1 flex items-center justify-between gap-2">
            <Button variant="ghost" disabled={actions.busy} onClick={() => actions.add(meeting.id)}>
              <Plus size={16} /> {t('elders.addItem')}
            </Button>
            <span className="px-2 text-sm text-slate-500">{t('elders.end', { time: formatMinutes(starts[starts.length - 1]) })}</span>
          </div>
        </div>
      )}
    </section>
  )
}

const columns = 'lg:grid-cols-[3.25rem_minmax(7rem,1.1fr)_8rem_minmax(7rem,1.4fr)_3.75rem_3rem_minmax(7rem,1.4fr)_8.5rem]'

function ItemRow({ item, index, start, meeting, targets, actions }: { item: ElderAgendaItem; index: number; start: number; meeting: ElderMeeting; targets: ElderMeeting[]; actions: Actions }) {
  const { t } = useTranslation()
  const save = (body: ItemPatch) => actions.patch(item.id, body)
  const quiet = (body: ItemPatch) => void save(body).catch(() => undefined) // chybu ukáže stránka

  return (
    <li className={cx('grid grid-cols-[3.25rem_1fr_auto] items-start gap-x-1 px-1 py-1.5', columns, item.done && 'bg-emerald-50/60')}>
      <span className="py-1.5 text-sm text-slate-500 tabular-nums">{formatMinutes(start)}</span>
      <AutoText value={item.topic} multiline={false} label={t('elders.topic')} placeholder={t('elders.topicPlaceholder')} className="font-medium" onSave={(topic) => save({ topic })} />
      <label className="order-none flex justify-center p-1.5 lg:order-1 lg:col-start-6 lg:row-start-1">
        <input type="checkbox" className="h-5 w-5 accent-emerald-600" checked={item.done} aria-label={t('elders.done')} onChange={(e) => quiet({ done: e.target.checked })} />
      </label>
      <div className="col-span-2 col-start-2 flex items-center gap-2 lg:col-span-1 lg:col-start-3 lg:row-start-1">
        <WhoPicker value={item.who} label={t('elders.who')} single={isDevotion(item.topic)} everyone onChange={(who) => quiet({ who })} />
        <span className="flex items-center gap-1 text-sm text-slate-500 lg:hidden">
          <MinutesInput item={item} onSave={(minutes) => quiet({ minutes })} /> min
        </span>
      </div>
      <div className="col-span-2 col-start-2 lg:col-span-1 lg:col-start-4 lg:row-start-1">
        <AutoText value={item.comment} label={t('elders.comment')} placeholder={t('elders.comment')} onSave={(comment) => save({ comment })} />
      </div>
      <div className="hidden lg:col-start-5 lg:row-start-1 lg:block">
        <MinutesInput item={item} onSave={(minutes) => quiet({ minutes })} />
      </div>
      <div className="col-span-2 col-start-2 lg:col-span-1 lg:col-start-7 lg:row-start-1">
        <AutoText value={item.decision} label={t('elders.decision')} placeholder={t('elders.decision')} onSave={(decision) => save({ decision })} />
      </div>
      <div className="col-span-2 col-start-2 flex items-center justify-end lg:col-span-1 lg:col-start-8 lg:row-start-1">
        <IconButton label={t('columns.up')} disabled={index === 0 || actions.busy} onClick={() => actions.move(item.id, meeting.id, index - 1)}>
          <ArrowUp size={15} />
        </IconButton>
        <IconButton label={t('columns.down')} disabled={index === meeting.items.length - 1 || actions.busy} onClick={() => actions.move(item.id, meeting.id, index + 1)}>
          <ArrowDown size={15} />
        </IconButton>
        <span className="relative shrink-0 rounded-md p-1.5 text-slate-500 focus-within:ring-2 focus-within:ring-indigo-300 hover:bg-slate-100">
          <CalendarClock size={15} />
          <select
          value=""
          aria-label={t('elders.moveTo')}
          title={t('elders.moveTo')}
          className="absolute inset-0 h-full w-full cursor-pointer opacity-0"
          onChange={(e) => actions.move(item.id, e.target.value === 'backlog' ? null : e.target.value)}
        >
          <option value="" disabled>
            {t('elders.moveTo')}
          </option>
          <option value="backlog">{t('elders.toBacklog')}</option>
          {targets.filter((m) => m.id !== meeting.id).map((m) => (
            <option key={m.id} value={m.id}>
              {formatDate(m.date)}
            </option>
          ))}
          </select>
        </span>
        <DeleteItem item={item} actions={actions} />
      </div>
    </li>
  )
}

function MinutesInput({ item, onSave }: { item: ElderAgendaItem; onSave: (minutes: number) => void }) {
  const { t } = useTranslation()
  return (
    <Input
      type="number"
      min={0}
      max={600}
      step={5}
      aria-label={t('elders.minutes')}
      className="w-14! px-1.5! py-1! text-right"
      defaultValue={item.minutes ?? ''}
      key={item.minutes ?? 'none'}
      onBlur={(e) => {
        const minutes = Math.min(600, Math.max(0, Math.round(Number(e.target.value) || 0)))
        if (minutes !== (item.minutes ?? 0)) onSave(minutes)
      }}
    />
  )
}

function DeleteItem({ item, actions }: { item: ElderAgendaItem; actions: Actions }) {
  const { t } = useTranslation()
  const empty = !item.topic && !item.comment && !item.decision
  return (
    <IconButton label={t('elders.delete')} danger onClick={() => (empty || confirm(t('elders.deleteItemConfirm'))) && actions.remove(item.id)}>
      <Trash2 size={15} />
    </IconButton>
  )
}

const IconButton = ({ label, danger, disabled, onClick, children }: { label: string; danger?: boolean; disabled?: boolean; onClick: () => void; children: ReactNode }) => (
  <button
    type="button"
    title={label}
    aria-label={label}
    disabled={disabled}
    onClick={onClick}
    className={cx('shrink-0 rounded-md p-1.5 disabled:opacity-30', danger ? 'text-rose-600 hover:bg-rose-50' : 'text-slate-500 hover:bg-slate-100')}
  >
    {children}
  </button>
)
