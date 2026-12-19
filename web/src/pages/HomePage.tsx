import { ArrowRight, BookOpen, CalendarDays, CalendarHeart, Hand, Hourglass, Inbox, MessageSquareQuote, NotebookPen, Users, UsersRound, type LucideIcon } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate } from 'react-router'
import { useMySchedule, useSchedule } from '../api/hooks'
import { useAppAbility, useAuth } from '../auth/authContext'
import { Card, cx } from '../components/ui'
import { addDaysIso, formatLongDate, fullName, relativeDay, shortName, todayIso } from '../lib/labels'
import { paletteFor } from '../lib/palette'

function nextSunday(): string {
  const today = todayIso()
  const day = new Date(`${today}T12:00:00`).getDay()
  return addDaysIso(today, (7 - day) % 7)
}

function Tile({ to, icon: Icon, title, text, soon, badge, tone = 'indigo' }: { to: string; icon: LucideIcon; title: string; text: string; soon?: boolean; badge?: number; tone?: 'indigo' | 'violet' | 'emerald' | 'amber' | 'sky' | 'rose' }) {
  const { t } = useTranslation()
  const tones = {
    indigo: 'bg-indigo-50 text-indigo-600',
    violet: 'bg-violet-50 text-violet-600',
    emerald: 'bg-emerald-50 text-emerald-600',
    amber: 'bg-amber-50 text-amber-600',
    sky: 'bg-sky-50 text-sky-600',
    rose: 'bg-rose-50 text-rose-600',
  }
  return (
    <Link
      to={to}
      className={cx(
        'group relative flex gap-3 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm transition hover:-translate-y-0.5 hover:shadow-md',
        soon && 'opacity-70',
      )}
    >
      <span className={cx('flex h-11 w-11 shrink-0 items-center justify-center rounded-xl', tones[tone])}>
        <Icon size={22} />
      </span>
      <span className="min-w-0">
        <span className="flex items-center gap-2 font-semibold text-slate-900">
          {title}
          {soon && <span className="rounded-full bg-slate-100 px-1.5 py-0.5 text-[10px] font-medium text-slate-500">{t('common.soon')}</span>}
          {!!badge && <span className="rounded-full bg-rose-500 px-1.5 py-0.5 text-[10px] font-bold text-white">{badge}</span>}
        </span>
        <span className="block text-sm text-slate-500">{text}</span>
      </span>
    </Link>
  )
}

function ThisSunday() {
  const { t } = useTranslation()
  const { church } = useAuth()
  const sunday = nextSunday()
  const schedule = useSchedule(sunday, sunday)
  const day = schedule.data?.days.find((d) => d.date === sunday)
  const columns = schedule.data?.columns ?? []
  const filled = columns.filter((c) => day?.cells.some((cell) => cell.columnId === c.id && (cell.people.length || cell.text)))

  return (
    <Card
      title={
        <span>
          {sunday === todayIso() ? t('home.today') : t('home.thisSunday')}
          <span className="ml-2 text-sm font-normal text-slate-500">{formatLongDate(sunday)}</span>
        </span>
      }
      actions={
        <Link to="/schedule" className="text-sm text-indigo-700 hover:underline">
          {t('home.wholeSchedule')}
        </Link>
      }
    >
      {day?.title && <p className="mb-2 font-medium text-violet-700">{day.title}</p>}
      {filled.length === 0 ? (
        <p className="text-sm text-slate-500">{t('home.nothingYet')}</p>
      ) : (
        <dl className="grid gap-x-4 gap-y-2 sm:grid-cols-2">
          {filled.map((column) => {
            const cell = day!.cells.find((c) => c.columnId === column.id)!
            return (
              <div key={column.id} className="flex min-w-0 items-baseline gap-2">
                <span className={cx('mt-1 h-2 w-2 shrink-0 rounded-full', paletteFor(column.color).dot)} />
                <dt className="shrink-0 text-sm text-slate-500">{column.name}</dt>
                <dd className="min-w-0 truncate text-sm font-medium">
                  {[...cell.people.map((p) => (p.id === church?.personId ? t('common.you') : shortName(p))), cell.text].filter(Boolean).join(', ')}
                </dd>
              </div>
            )
          })}
        </dl>
      )}
    </Card>
  )
}

function NextDuty() {
  const { t } = useTranslation()
  const mine = useMySchedule()
  const upcoming = mine.data?.duties.filter((d) => d.date >= todayIso() && !d.declined) ?? []
  const next = upcoming[0]
  const open = mine.data?.openSlots.length ?? 0

  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <Link to="/my" className="rounded-2xl bg-gradient-to-br from-indigo-600 to-violet-600 p-5 text-white shadow-md transition hover:shadow-lg">
        <p className="text-sm text-white/80">{t('home.nextDuty')}</p>
        {next ? (
          <>
            <p className="mt-1 text-xl font-bold">{next.columnName}</p>
            <p className="text-white/90">
              {formatLongDate(next.date)} · {relativeDay(next.date)}
            </p>
            {next.with.length > 0 && <p className="mt-2 text-sm text-white/80">{t('home.with', { names: next.with.map(fullName).join(', ') })}</p>}
            {upcoming.length > 1 && <p className="mt-3 text-sm text-white/80">{t('home.moreDuties', { count: upcoming.length - 1 })}</p>}
          </>
        ) : (
          <p className="mt-1 text-lg font-semibold">{mine.isLoading ? '…' : t('home.noDuty')}</p>
        )}
      </Link>
      <Link
        to="/my#open"
        className={cx(
          'flex flex-col justify-between rounded-2xl border p-5 shadow-sm transition hover:shadow-md',
          open ? 'border-amber-200 bg-amber-50' : 'border-slate-200 bg-white',
        )}
      >
        <div>
          <p className="flex items-center gap-2 text-sm text-slate-600">
            <Hand size={16} /> {t('home.openSlots')}
          </p>
          <p className="mt-1 text-xl font-bold text-slate-900">{open ? t('home.openCount', { count: open }) : t('home.allCovered')}</p>
        </div>
        {open > 0 && (
          <p className="mt-3 flex items-center gap-1 text-sm font-medium text-amber-800">
            {t('home.signUp')} <ArrowRight size={15} />
          </p>
        )}
      </Link>
    </div>
  )
}

export function HomePage() {
  const { t } = useTranslation()
  const { me, church } = useAuth()
  const ability = useAppAbility()
  if (!church) return <Navigate to="/welcome" replace />

  // Uvnitř kostela, ale bez role i služby – admin ještě nerozhodl, co uvidí.
  const waiting = church.permissions.length === 0 && church.sections.length === 0

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">{t('home.hello', { name: me?.firstName })}</h1>
        <p className="text-slate-500">{church.churchName}</p>
      </div>

      {waiting && (
        <Card className="flex items-start gap-4 border-amber-200 bg-amber-50">
          <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl bg-white text-amber-600">
            <Hourglass size={24} />
          </span>
          <div>
            <p className="font-semibold text-amber-900">{t('home.waitingTitle')}</p>
            <p className="text-sm text-amber-900/80">{t('home.waitingText')}</p>
          </div>
        </Card>
      )}

      {ability.can('read', 'Schedule') && <NextDuty />}
      {ability.can('read', 'Schedule') && <ThisSunday />}

      {!waiting && (
        <section className="space-y-3">
          <h2 className="text-sm font-semibold tracking-wider text-slate-400 uppercase">{church.churchName}</h2>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {ability.can('read', 'Schedule') && <Tile to="/schedule" icon={CalendarDays} title={t('nav.schedule')} text={t('home.scheduleText')} />}
            {ability.can('read', 'Schedule') && <Tile to="/my" icon={CalendarHeart} title={t('nav.myDuties')} text={t('home.myText')} tone="violet" />}
            {ability.can('read', 'Person') && <Tile to="/people" icon={Users} title={t('nav.people')} text={t('home.peopleText')} tone="sky" />}
            {ability.can('read', 'Person') && <Tile to="/groups" icon={UsersRound} title={t('nav.groups')} text={t('home.groupsText')} tone="emerald" />}
            {ability.can('read', 'Elders') && <Tile to="/elders" icon={NotebookPen} title={t('nav.elders')} text={t('home.eldersText')} tone="emerald" />}
            {ability.can('manage', 'Access') && (
              <Tile to="/church/requests" icon={Inbox} title={t('nav.joinRequests')} text={t('home.requestsText')} badge={church.pendingJoinRequests} tone="rose" />
            )}
          </div>
        </section>
      )}

      <section className="space-y-3">
        <h2 className="text-sm font-semibold tracking-wider text-slate-400 uppercase">{t('nav.personal')}</h2>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          <Tile to="/reading" icon={BookOpen} title={t('nav.reading')} text={t('home.readingText')} soon tone="amber" />
          <Tile to="/commentary" icon={MessageSquareQuote} title={t('nav.commentary')} text={t('home.commentaryText')} soon tone="amber" />
        </div>
      </section>
    </div>
  )
}

export function ComingSoonPage({ kind }: { kind: 'reading' | 'commentary' }) {
  const { t } = useTranslation()
  const Icon = kind === 'reading' ? BookOpen : MessageSquareQuote
  return (
    <div className="mx-auto flex max-w-md flex-col items-center gap-4 py-16 text-center">
      <span className="flex h-16 w-16 items-center justify-center rounded-2xl bg-amber-50 text-amber-600">
        <Icon size={32} />
      </span>
      <h1 className="text-2xl font-bold">{t(`nav.${kind}`)}</h1>
      <p className="text-slate-600">{t(`soon.${kind}`)}</p>
      <p className="text-sm text-slate-500">{t('soon.aiKey')}</p>
      <Link to="/settings" className="text-sm font-medium text-indigo-700 hover:underline">
        {t('soon.toSettings')}
      </Link>
    </div>
  )
}
