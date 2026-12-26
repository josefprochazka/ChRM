import { CalendarPlus, CalendarX2, Check, Hand, RefreshCw, Undo2, UserMinus } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useLocation } from 'react-router'
import { api } from '../../api/client'
import { useApiMutation, useMySchedule } from '../../api/hooks'
import type { MyDuty } from '../../api/types'
import { Button, Card, CopyButton, Empty, ErrorMessage, PageHeader, Spinner, cx } from '../../components/ui'
import { formatDayMonth, formatLongDate, formatWeekday, fullName, relativeDay, todayIso } from '../../lib/labels'
import { paletteFor } from '../../lib/palette'

const invalidate = [['my-schedule'], ['schedule']]

function DutyRow({ duty }: { duty: MyDuty }) {
  const { t } = useTranslation()
  const decline = useApiMutation((declined: boolean) => api.post('/api/schedule/my/decline', { date: duty.date, columnId: duty.columnId, declined }), invalidate)
  const withdraw = useApiMutation(() => api.post('/api/schedule/my/withdraw', { date: duty.date, columnId: duty.columnId }), invalidate)

  return (
    <li className={cx('flex flex-wrap items-center gap-3 py-3', duty.declined && 'opacity-70')}>
      <div className="flex w-16 shrink-0 flex-col items-center rounded-xl bg-slate-50 py-1.5">
        <span className="text-[11px] text-slate-500 uppercase">{formatWeekday(duty.date)}</span>
        <span className="text-base leading-tight font-bold whitespace-nowrap">{formatDayMonth(duty.date)}</span>
      </div>
      <div className="min-w-0 flex-1">
        <p className="flex flex-wrap items-center gap-2">
          <span className={cx('rounded-md px-2 py-0.5 text-sm font-semibold', paletteFor(duty.color).chip, duty.declined && 'line-through')}>{duty.band ? t('my.band', { band: duty.band }) : duty.columnName}</span>
          <span className="text-sm text-slate-500">{relativeDay(duty.date)}</span>
        </p>
        {duty.dayTitle && <p className="text-sm text-emerald-700">{duty.dayTitle}</p>}
        {duty.text && <p className="text-sm text-slate-600">{duty.text}</p>}
        {duty.with.length > 0 && <p className="text-sm text-slate-500">{t('my.with', { names: duty.with.map(fullName).join(', ') })}</p>}
        {duty.band && <p className="text-sm text-slate-500">{t('my.bandInfo')}</p>}
        {duty.declined && <p className="text-sm font-medium text-rose-700">{t('my.declinedInfo')}</p>}
      </div>
      <div className="flex w-full justify-end gap-2 sm:w-auto">
        {duty.band ? null : duty.declined ? (
          <Button variant="secondary" onClick={() => decline.mutate(false)} disabled={decline.isPending}>
            <Undo2 size={16} /> {t('my.canAfterAll')}
          </Button>
        ) : (
          <>
            {duty.canWithdraw && (
              <Button variant="ghost" onClick={() => confirm(t('my.withdrawConfirm')) && withdraw.mutate(undefined)} disabled={withdraw.isPending}>
                <UserMinus size={16} /> {t('my.withdraw')}
              </Button>
            )}
            <Button variant="secondary" onClick={() => decline.mutate(true)} disabled={decline.isPending}>
              <CalendarX2 size={16} /> {t('my.cannot')}
            </Button>
          </>
        )}
      </div>
      <div className="w-full">
        <ErrorMessage error={decline.error ?? withdraw.error} />
      </div>
    </li>
  )
}

function CalendarLink() {
  const { t } = useTranslation()
  const [token, setToken] = useState<string | null>(null)
  const [error, setError] = useState<unknown>(null)
  const load = async (reset: boolean) => {
    setError(null)
    try {
      setToken((await api.post<{ token: string }>(`/api/schedule/my/calendar?reset=${reset}`)).token)
    } catch (e) {
      setError(e)
    }
  }
  const url = token ? `${location.origin}/cal/${token}.ics` : ''

  return (
    <Card title={t('my.calendarTitle')}>
      <p className="mb-3 text-sm text-slate-600">{t('my.calendarText')}</p>
      {!token ? (
        <Button onClick={() => load(false)}>
          <CalendarPlus size={16} /> {t('my.calendarGet')}
        </Button>
      ) : (
        <div className="space-y-3">
          <div className="flex flex-wrap gap-2">
            <a href={url.replace(/^https?:/, 'webcal:')} className="inline-flex">
              <Button>
                <CalendarPlus size={16} /> {t('my.calendarAdd')}
              </Button>
            </a>
            <CopyButton text={url} label={t('my.calendarCopy')} />
            <Button variant="ghost" onClick={() => confirm(t('my.calendarResetConfirm')) && load(true)}>
              <RefreshCw size={16} /> {t('my.calendarReset')}
            </Button>
          </div>
          <p className="text-xs text-slate-500">{t('my.calendarHelp')}</p>
        </div>
      )}
      <ErrorMessage error={error} />
    </Card>
  )
}

export function MySchedulePage() {
  const { t } = useTranslation()
  const mine = useMySchedule()
  const { hash } = useLocation()
  const unavailable = useApiMutation(
    ({ date, value }: { date: string; value: boolean }) => api.put('/api/schedule/my/unavailable', { date, unavailable: value, note: null }),
    invalidate,
  )
  const signUp = useApiMutation((slot: { date: string; columnId: string }) => api.post('/api/schedule/my/signup', slot), invalidate)

  useEffect(() => {
    if (hash === '#open' && mine.data) document.getElementById('open')?.scrollIntoView({ behavior: 'smooth' })
  }, [hash, mine.data])

  if (mine.isLoading) return <Spinner />
  if (!mine.data) return <ErrorMessage error={mine.error} />

  const today = todayIso()
  const upcoming = mine.data.duties.filter((d) => d.date >= today)
  const away = new Set(mine.data.unavailableDates)

  return (
    <div className="mx-auto max-w-3xl space-y-5">
      <PageHeader title={t('my.title')} subtitle={t('my.subtitle')} />

      <Card title={t('my.upcoming')}>
        {upcoming.length === 0 ? <Empty>{t('my.noDuties')}</Empty> : <ul className="divide-y divide-slate-100">{upcoming.map((d) => <DutyRow key={`${d.date}-${d.columnId}`} duty={d} />)}</ul>}
      </Card>

      <div id="open">
        <Card title={<span className="flex items-center gap-2"><Hand size={18} className="text-amber-600" /> {t('my.openTitle')}</span>}>
          {mine.data.openSlots.length === 0 ? (
            <Empty>{t('my.noOpen')}</Empty>
          ) : (
            <>
              <p className="mb-2 text-sm text-slate-600">{t('my.openText')}</p>
              <ul className="divide-y divide-slate-100">
                {mine.data.openSlots.map((slot) => (
                  <li key={`${slot.date}-${slot.columnId}`} className="flex items-center gap-3 py-2.5">
                    <span className={cx('h-2.5 w-2.5 rounded-full', paletteFor(slot.color).dot)} />
                    <span className="min-w-0 flex-1">
                      <span className="font-medium">{slot.columnName}</span>
                      <span className="block text-sm text-slate-500 first-letter:uppercase">{formatLongDate(slot.date)}</span>
                    </span>
                    <Button onClick={() => signUp.mutate({ date: slot.date, columnId: slot.columnId })} disabled={signUp.isPending}>
                      <Check size={16} /> {t('my.signUp')}
                    </Button>
                  </li>
                ))}
              </ul>
            </>
          )}
          <ErrorMessage error={signUp.error} />
        </Card>
      </div>

      <Card title={t('my.awayTitle')}>
        <p className="mb-3 text-sm text-slate-600">{t('my.awayText')}</p>
        <div className="flex flex-wrap gap-2">
          {mine.data.upcomingSundays.map((date) => {
            const off = away.has(date)
            return (
              <button
                key={date}
                type="button"
                onClick={() => unavailable.mutate({ date, value: !off })}
                className={cx(
                  'flex flex-col items-center rounded-xl border px-3 py-1.5 text-sm transition',
                  off ? 'border-rose-300 bg-rose-50 text-rose-800' : 'border-slate-200 bg-white hover:border-indigo-300',
                )}
              >
                <span className="font-semibold">{formatDayMonth(date)}</span>
                <span className="text-[11px]">{off ? t('my.away') : t('my.here')}</span>
              </button>
            )
          })}
        </div>
        <ErrorMessage error={unavailable.error} />
      </Card>

      <CalendarLink />
    </div>
  )
}
