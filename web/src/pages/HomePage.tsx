import { ArrowRight, BookOpen, CalendarDays, CalendarHeart, Church, ExternalLink, Eye, EyeOff, Gamepad2, Guitar, Hand, Inbox, type LucideIcon, MessageSquareQuote, MessagesSquare, Music, NotebookPen, Settings2, Smile, Users, UsersRound } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate } from 'react-router'
import { useMySchedule, useSchedule } from '../api/hooks'
import { useAppAbility, useAuth } from '../auth/authContext'
import { GuideLink } from '../components/GuideLink'
import { InstallAppCard } from '../components/InstallApp'
import { Button, Card, Toggle, cx } from '../components/ui'
import { addDaysIso, formatLongDate, fullName, peopleNotInText, relativeDay, rosterName, todayIso } from '../lib/labels'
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
    violet: 'bg-emerald-50 text-emerald-700',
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
      {day?.title && <p className="mb-2 font-medium text-emerald-700">{day.title}</p>}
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
                  {[...peopleNotInText(cell.people, cell.text).map((p) => (p.id === church?.personId ? t('common.you') : rosterName(p))), cell.text].filter(Boolean).join(', ')}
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
      <Link to="/my" className="rounded-2xl bg-gradient-to-br from-indigo-600 to-emerald-600 p-5 text-white shadow-md transition hover:shadow-lg">
        <p className="text-sm text-white/80">{t('home.nextDuty')}</p>
        {next ? (
          <>
            <p className="mt-1 text-xl font-bold">{next.band ? t('my.band', { band: next.band }) : next.columnName}</p>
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

/** Samostatné aplikace, na které rozcestník odkazuje (zatím běží zvlášť, časem budou přímo tady). */
const externalApps = {
  commentary: 'https://josefprochazka.github.io/bible-ai-commentary/',
  reading: 'https://josefprochazka.github.io/bible-ai-commentary/#plan',
} as const

type AppKey = 'church' | 'reading' | 'commentary' | 'devodash'
const hiddenKey = 'chrm.apps.hidden'

function useHiddenApps() {
  const [hidden, setHidden] = useState<AppKey[]>(() => JSON.parse(localStorage.getItem(hiddenKey) ?? '[]') as AppKey[])
  const toggle = (key: AppKey, show: boolean) => {
    const next = show ? hidden.filter((k) => k !== key) : [...hidden, key]
    localStorage.setItem(hiddenKey, JSON.stringify(next))
    setHidden(next)
  }
  return { hidden, toggle }
}

function AppTile({ app, icon: Icon, title, text, to, href, soon, gradient }: { app: AppKey; icon: LucideIcon; title: string; text: string; to?: string; href?: string; soon?: boolean; gradient: string }) {
  const { t } = useTranslation()
  const body = (
    <>
      <span className={cx('flex h-14 w-14 shrink-0 items-center justify-center rounded-2xl bg-gradient-to-br text-white shadow-md', gradient)}>
        <Icon size={28} />
      </span>
      <span className="min-w-0 flex-1">
        <span className="flex items-center gap-2 text-lg font-semibold text-slate-900">
          {title}
          {soon && <span className="rounded-full bg-slate-100 px-1.5 py-0.5 text-[10px] font-medium text-slate-500">{t('common.soon')}</span>}
        </span>
        <span className="block text-sm text-slate-500">{text}</span>
        {href && (
          <span className="mt-0.5 flex items-center gap-1 text-xs text-slate-400">
            <ExternalLink size={12} /> {t('apps.external')}
          </span>
        )}
      </span>
      <ArrowRight size={20} className="shrink-0 text-slate-300 transition group-hover:translate-x-0.5 group-hover:text-indigo-500" />
    </>
  )
  const className = cx(
    'group flex items-center gap-4 rounded-3xl border border-slate-200 bg-white p-4 shadow-sm transition hover:-translate-y-0.5 hover:shadow-md active:scale-[0.99]',
    soon && 'pointer-events-none opacity-60',
  )
  return href ? (
    <a key={app} href={href} target="_blank" rel="noreferrer noopener" className={className}>
      {body}
    </a>
  ) : (
    <Link key={app} to={to ?? '/'} className={className}>
      {body}
    </Link>
  )
}

/**
 * Rozcestník – první obrazovka (hlavně na mobilu): Můj kostel, Čtecí plán, Komentáře, DevoDash.
 * Kdo chce jen kostel (např. hudebník), ostatní si skryje – pak se rovnou otevře kostel.
 */
export function HomePage() {
  const { t } = useTranslation()
  const { me, church } = useAuth()
  const { hidden, toggle } = useHiddenApps()
  const [customize, setCustomize] = useState(false)

  const apps: { key: AppKey; tile: ReactNode; label: string }[] = [
    {
      key: 'church',
      label: t('apps.church'),
      tile: (
        <AppTile app="church" icon={Church} title={t('apps.church')} text={church?.churchName ?? t('apps.churchText')} to={church ? '/church' : '/welcome'} gradient="from-indigo-500 to-emerald-600" />
      ),
    },
    {
      key: 'reading',
      label: t('apps.reading'),
      tile: <AppTile app="reading" icon={BookOpen} title={t('apps.reading')} text={t('apps.readingText')} href={externalApps.reading} gradient="from-amber-400 to-orange-500" />,
    },
    {
      key: 'commentary',
      label: t('apps.commentary'),
      tile: <AppTile app="commentary" icon={MessageSquareQuote} title={t('apps.commentary')} text={t('apps.commentaryText')} href={externalApps.commentary} gradient="from-sky-500 to-indigo-600" />,
    },
    {
      key: 'devodash',
      label: t('apps.devodash'),
      tile: <AppTile app="devodash" icon={Gamepad2} title={t('apps.devodash')} text={t('apps.devodashText')} soon gradient="from-emerald-500 to-emerald-700" />,
    },
  ]
  const visible = apps.filter((a) => !hidden.includes(a.key))

  // Jen kostel (ostatní skryté) → rovnou do kostela, bez zbytečného kliknutí.
  if (church && visible.length === 1 && visible[0].key === 'church' && !customize) return <ChurchHomePage />

  return (
    <div className="mx-auto max-w-xl space-y-5">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">{t('home.hello', { name: me?.firstName })}</h1>
        <p className="text-slate-500">{t('apps.title')}</p>
      </div>

      <GuideLink />

      <div className="space-y-3">{(visible.length ? visible : apps.slice(0, 1)).map((a) => <div key={a.key}>{a.tile}</div>)}</div>

      <InstallAppCard compact />

      <div className="text-center">
        <Button variant="ghost" onClick={() => setCustomize(!customize)}>
          <Settings2 size={16} /> {t('apps.customize')}
        </Button>
      </div>
      {customize && (
        <Card>
          <p className="mb-2 text-sm text-slate-600">{t('apps.customizeText')}</p>
          {apps.map((a) => (
            <Toggle
              key={a.key}
              checked={!hidden.includes(a.key)}
              onChange={(show) => toggle(a.key, show)}
              label={
                <span className="flex items-center gap-2">
                  {hidden.includes(a.key) ? <EyeOff size={15} className="text-slate-400" /> : <Eye size={15} className="text-indigo-500" />}
                  {a.label}
                </span>
              }
            />
          ))}
        </Card>
      )}
    </div>
  )
}

/** Přehled kostela: příští služba, tahle neděle, dlaždice modulů. */
export function ChurchHomePage() {
  const { t } = useTranslation()
  const { church } = useAuth()
  const ability = useAppAbility()
  if (!church) return <Navigate to="/welcome" replace />

  // Uvnitř kostela, ale bez role i služby – admin ještě nerozhodl, co uvidí.
  const waiting = church.permissions.length === 0 && church.sections.length === 0
  const has = (module: string) => church.modules.includes(module as never)
  const canSchedule = ability.can('read', 'Schedule')
  const requestsTile = ability.can('manage', 'Access') && (
    <Tile to="/church/requests" icon={Inbox} title={t('nav.joinRequests')} text={t('home.requestsText')} badge={church.pendingJoinRequests + church.pendingRoleRequests} tone="rose" />
  )

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">{church.churchName}</h1>
      </div>

      <GuideLink onlyNew={!waiting} />

      {waiting && (
        <Card className="flex items-start gap-4 border-amber-200 bg-amber-50">
          <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl bg-white text-amber-600">
            <Smile size={24} />
          </span>
          <div>
            <p className="font-semibold text-amber-900">{t('home.waitingTitle')}</p>
            <p className="text-sm text-amber-900/80">{t('home.waitingText')}</p>
            <Link to="/ask" className="mt-3 inline-flex min-h-11 items-center gap-2 rounded-xl bg-indigo-600 px-4 font-semibold text-white hover:bg-indigo-700">
              {t('ask.title')} <ArrowRight size={17} />
            </Link>
          </div>
        </Card>
      )}

      {waiting && <Tile to="/forum" icon={MessagesSquare} title={t('nav.forum')} text={t('home.forumText')} tone="sky" />}

      {/* Na počítači jsou žádosti schované v menu pod Správou – připomenout, jen když někdo opravdu čeká. */}
      {canSchedule && church.pendingJoinRequests + church.pendingRoleRequests > 0 && requestsTile && <div className="hidden lg:block">{requestsTile}</div>}

      {canSchedule && <NextDuty />}
      {canSchedule && <ThisSunday />}

      {/* Dlaždice nahrazují menu na mobilu a tabletu. Na počítači je menu vlevo (bez rozpisu by tam ale stránka byla prázdná). */}
      {!waiting && (
        <section className={cx('space-y-3', canSchedule && 'lg:hidden')}>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {ability.can('read', 'Song') && <Tile to="/songs" icon={Music} title={t('nav.songs')} text={t('home.songsText')} tone="violet" />}
            {ability.can('read', 'Band') && <Tile to="/bands" icon={Guitar} title={t('nav.bands')} text={t('home.bandsText')} tone="amber" />}
            {ability.can('read', 'Group') && <Tile to="/groups" icon={UsersRound} title={t('nav.groups')} text={t('home.groupsText')} tone="emerald" />}
            {ability.can('read', 'Schedule') && <Tile to="/schedule" icon={CalendarDays} title={t('nav.schedule')} text={t('home.scheduleText')} />}
            {!ability.can('manage', 'Access') && <Tile to="/ask" icon={Hand} title={t('nav.ask')} text={t('home.askText')} tone="emerald" />}
            {ability.can('read', 'Schedule') && <Tile to="/my" icon={CalendarHeart} title={t('nav.myDuties')} text={t('home.myText')} tone="violet" />}
            <Tile to="/forum" icon={MessagesSquare} title={t('nav.forum')} text={t('home.forumText')} tone="sky" />
            {has('people') && ability.can('read', 'Person') && <Tile to="/people" icon={Users} title={t('nav.people')} text={t('home.peopleText')} tone="sky" />}
            {ability.can('read', 'Elders') && <Tile to="/elders" icon={NotebookPen} title={t('nav.elders')} text={t('home.eldersText')} tone="emerald" />}
            {requestsTile}
          </div>
        </section>
      )}
    </div>
  )
}

/** Čtecí plán a komentáře zatím běží jako samostatná appka – odsud se do ní přejde. */
export function ExternalAppPage({ kind }: { kind: 'reading' | 'commentary' }) {
  const { t } = useTranslation()
  const Icon = kind === 'reading' ? BookOpen : MessageSquareQuote
  return (
    <div className="mx-auto flex max-w-md flex-col items-center gap-4 py-16 text-center">
      <span className="flex h-16 w-16 items-center justify-center rounded-2xl bg-amber-50 text-amber-600">
        <Icon size={32} />
      </span>
      <h1 className="text-2xl font-bold">{t(`apps.${kind}`)}</h1>
      <p className="text-slate-600">{t(`apps.${kind}Text`)}</p>
      <a href={externalApps[kind]} target="_blank" rel="noreferrer noopener" className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-4 py-2.5 font-medium text-white hover:bg-indigo-700">
        <ExternalLink size={17} /> {t('apps.open')}
      </a>
      <p className="text-sm text-slate-500">{t('soon.aiKey')}</p>
    </div>
  )
}