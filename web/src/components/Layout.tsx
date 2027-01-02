import {
  BookOpen,
  CalendarDays,
  CalendarHeart,
  ChevronDown,
  Church,
  Compass,
  Columns3,
  FileUp,
  Globe,
  Guitar,
  Hand,
  Home,
  Inbox,
  LogOut,
  Menu,
  MessagesSquare,
  Music,
  NotebookPen,
  Plus,
  ScrollText,
  Settings,
  Shield,
  ShieldCheck,
  Tags,
  UserCog,
  Users,
  UsersRound,
  X,
  type LucideIcon,
} from 'lucide-react'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, NavLink, Outlet, useNavigate } from 'react-router'
import { useAppAbility, useAuth } from '../auth/authContext'
import { currentLanguage, setLanguage } from '../i18n'
import { api } from '../api/client'
import { fullName, myNickname } from '../lib/labels'
import { stopViewAs, viewAs } from '../lib/viewAs'
import type { Unread } from '../api/types'
import { useChatUnread } from '../api/hooks'
import { UnreadBadge } from './UnreadBadge'
import { PrivacyNotice } from './PrivacyNotice'
import { PushSync } from './PushCard'
import { Avatar, cx } from './ui'
import { ViewAsBanner } from './ViewAsBanner'

interface NavItem {
  to: string
  label: string
  icon: LucideIcon
  badge?: number
  unread?: Unread
  soon?: boolean
  end?: boolean
}

interface NavGroup {
  key: string
  label: ReactNode
  icon: LucideIcon
  items: NavItem[]
}

/** Strom navigace – skládá se podle schopností (co uživatel nesmí, to nevidí; server to stejně odmítne). */
function useNavigation(): { home: NavItem; groups: NavGroup[]; bottom: NavItem[] } {
  const { t } = useTranslation()
  const { me, church } = useAuth()
  const ability = useAppAbility()
  const unread = useChatUnread()

  const home: NavItem = { to: '/', label: t('nav.home'), icon: Home, end: true }
  const groups: NavGroup[] = []

  if (church) {
    // Co člověk nesmí, to v menu nevidí. Bez role a služby zbude jen přehled.
    const items: NavItem[] = [{ to: '/church', label: t('nav.overview'), icon: Church, end: true }]
    if (ability.can('read', 'Schedule')) {
      items.push({ to: '/schedule', label: t('nav.schedule'), icon: CalendarDays })
      items.push({ to: '/my', label: t('nav.myDuties'), icon: CalendarHeart })
    }
    if (ability.can('read', 'Song')) items.push({ to: '/songs', label: t('nav.songs'), icon: Music })
    if (ability.can('read', 'Band')) items.push({ to: '/bands', label: t('nav.bands'), icon: Guitar })
    if (ability.can('read', 'Group')) items.push({ to: '/groups', label: t('nav.groups'), icon: UsersRound })
    // Role a štítky jsou záložka v Lidech; kdo smí jen ty, jde rovnou na ni.
    if (ability.can('read', 'Person')) items.push({ to: '/people', label: t('nav.people'), icon: Users })
    else if (ability.can('read', 'Team')) items.push({ to: '/people/who', label: t('nav.people'), icon: Users })
    if (!ability.can('manage', 'Access')) items.push({ to: '/ask', label: t('nav.ask'), icon: Hand })
    if (ability.can('read', 'Elders')) items.push({ to: '/elders', label: t('nav.elders'), icon: NotebookPen })
    // Šalomounovo sloupoví vždy poslední (Josef 2027-01-02). Je pro všechny v kostele, i pro nečleny bez role.
    items.push({ to: '/forum', label: t('nav.forum'), icon: MessagesSquare, unread: unread?.common })
    groups.push({ key: 'church', label: church.churchName, icon: Church, items })

    const admin: NavItem[] = []
    if (ability.can('manage', 'Access')) {
      admin.push({ to: '/church/requests', label: t('nav.joinRequests'), icon: Inbox, badge: church.pendingJoinRequests + church.pendingRoleRequests })
      admin.push({ to: '/admin', label: t('nav.access'), icon: UserCog })
    } else {
      // Správu přístupů má jen správce; ostatní uvidí jen to, co jim povolil.
      if (ability.can('manage', 'ServiceType')) admin.push({ to: '/admin/services', label: t('admin.tabServices'), icon: Tags })
      if (ability.can('import', 'Person')) admin.push({ to: '/admin/import', label: t('admin.tabImport'), icon: FileUp })
      if (ability.can('read', 'Audit')) admin.push({ to: '/admin/audit', label: t('admin.tabAudit'), icon: ScrollText })
    }
    if (ability.can('manage', 'Church')) admin.push({ to: '/church/settings', label: t('nav.churchSettings'), icon: Settings })
    if (ability.can('setup', 'Schedule')) {
      admin.push({ to: '/church/columns', label: t('nav.columns'), icon: Columns3 })
      admin.push({ to: '/church/import', label: t('nav.import'), icon: FileUp })
    }
    if (admin.length) groups.push({ key: 'admin', label: t('nav.admin'), icon: ShieldCheck, items: admin })
  }

  groups.push({
    key: 'personal',
    label: t('nav.personal'),
    icon: BookOpen,
    items: [
      // Čtení Bible je jen jako dlaždice na úvodní stránce (Josef 2026-12-21: v menu zbytečně dvakrát).
      { to: '/navod', label: t('nav.guide'), icon: Compass },
      { to: '/settings', label: t('nav.settings'), icon: Settings },
      ...(me?.isPlatformAdmin ? [{ to: '/platform', label: t('nav.platform'), icon: Shield }] : []),
    ],
  })

  // Spodní lišta na mobilu: nejvýš 4 položky + Menu. Hudebník tu má hned Písně.
  const bottom: NavItem[] = church
    ? [
        home,
        ...(ability.can('read', 'Schedule')
          ? [
              { to: '/schedule', label: t('nav.scheduleShort'), icon: CalendarDays },
              { to: '/my', label: t('nav.myShort'), icon: CalendarHeart },
            ]
          : []),
        ...(ability.can('read', 'Song') ? [{ to: '/songs', label: t('nav.songs'), icon: Music }] : []),
        ...(ability.can('read', 'Band') ? [{ to: '/bands', label: t('nav.bands'), icon: Guitar }] : []),
        ...(ability.can('read', 'Elders') ? [{ to: '/elders', label: t('nav.elders'), icon: NotebookPen }] : []),
      ].slice(0, 4)
    : [home, { to: '/settings', label: t('nav.settings'), icon: Settings }]

  return { home, groups, bottom }
}

function SideLink({ item, onNavigate }: { item: NavItem; onNavigate?: () => void }) {
  const { t } = useTranslation()
  return (
    <NavLink
      to={item.to}
      end={item.end}
      onClick={onNavigate}
      className={({ isActive }) =>
        cx(
          'group flex items-center gap-2.5 rounded-lg px-2.5 py-1.5 text-sm transition',
          isActive ? 'bg-indigo-50 font-semibold text-indigo-700 shadow-[inset_3px_0_0_var(--color-emerald-600)]' : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900',
        )
      }
    >
      <item.icon size={17} className="shrink-0 opacity-80" />
      <span className="min-w-0 flex-1 truncate">{item.label}</span>
      {item.soon && <span className="rounded-full bg-slate-100 px-1.5 py-0.5 text-[10px] font-medium text-slate-500">{t('common.soon')}</span>}
      {!!item.badge && <span className="rounded-full bg-rose-500 px-1.5 py-0.5 text-[10px] font-bold text-white">{item.badge}</span>}
      <UnreadBadge unread={item.unread} />
    </NavLink>
  )
}

function NavTree({ onNavigate }: { onNavigate?: () => void }) {
  const { t } = useTranslation()
  const { home, groups } = useNavigation()
  const [collapsed, setCollapsed] = useState<Record<string, boolean>>(() => JSON.parse(localStorage.getItem('chrm.nav') ?? '{}'))

  const toggle = (key: string) => {
    const next = { ...collapsed, [key]: !collapsed[key] }
    setCollapsed(next)
    localStorage.setItem('chrm.nav', JSON.stringify(next))
  }

  return (
    <nav className="space-y-4">
      <SideLink item={home} onNavigate={onNavigate} />
      {groups.map((group) => (
        <div key={group.key}>
          <button
            type="button"
            onClick={() => toggle(group.key)}
            className="flex w-full items-center gap-2 px-2.5 pb-1 text-left text-[11px] font-semibold tracking-wider text-slate-400 uppercase hover:text-slate-600"
          >
            <span className="min-w-0 flex-1 truncate">{group.label}</span>
            <ChevronDown size={14} className={cx('transition', collapsed[group.key] && '-rotate-90')} />
          </button>
          {!collapsed[group.key] && (
            <div className="ml-1 space-y-0.5 border-l border-slate-200 pl-2">
              {group.items.map((item) => (
                <SideLink key={item.to} item={item} onNavigate={onNavigate} />
              ))}
            </div>
          )}
        </div>
      ))}
      <Link to="/about" onClick={onNavigate} className="block px-2.5 py-2 text-xs text-slate-400 hover:text-slate-600">
        {t('about.title')}
      </Link>
    </nav>
  )
}

function useClickOutside(onClose: () => void) {
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const handler = (event: MouseEvent) => ref.current && !ref.current.contains(event.target as Node) && onClose()
    document.addEventListener('mousedown', handler)
    return () => document.removeEventListener('mousedown', handler)
  }, [onClose])
  return ref
}

/** Přepínač kostelů – jako přepínání skupin na Facebooku. */
function ChurchSwitcher() {
  const { t } = useTranslation()
  const { me, church, switchChurch } = useAuth()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const ref = useClickOutside(() => setOpen(false))
  if (!me) return null

  return (
    <div ref={ref} className="relative min-w-0">
      <button
        type="button"
        onClick={() => setOpen(!open)}
        className="flex max-w-full min-w-0 items-center gap-2 rounded-xl px-2 py-1.5 text-left hover:bg-slate-100"
      >
        <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-gradient-to-br from-emerald-600 to-indigo-500 text-white">
          <Church size={17} />
        </span>
        <span className="min-w-0">
          <span className="block truncate text-sm font-semibold text-slate-900">{church?.churchName ?? t('nav.noChurch')}</span>
          <span className="block truncate text-[11px] text-slate-500">{me.churches.length > 1 ? t('nav.switchChurch') : 'ChRM'}</span>
        </span>
        <ChevronDown size={15} className="shrink-0 text-slate-400" />
      </button>
      {open && (
        <div className="absolute left-0 z-40 mt-1 w-72 rounded-xl border border-slate-200 bg-white p-1.5 shadow-lg">
          {me.churches.map((c) => (
            <button
              key={c.id}
              type="button"
              onClick={async () => {
                setOpen(false)
                if (!c.isCurrent) {
                  await switchChurch(c.id)
                  navigate('/')
                }
              }}
              className={cx('flex w-full items-center gap-2 rounded-lg px-2.5 py-2 text-left text-sm hover:bg-slate-50', c.isCurrent && 'bg-indigo-50')}
            >
              <Church size={16} className="text-indigo-500" />
              <span className="min-w-0 flex-1">
                <span className="block truncate font-medium">{c.name}</span>
                {c.city && <span className="block truncate text-xs text-slate-500">{c.city}</span>}
              </span>
            </button>
          ))}
          <button
            type="button"
            onClick={() => {
              setOpen(false)
              navigate('/welcome')
            }}
            className="mt-1 flex w-full items-center gap-2 rounded-lg border-t border-slate-100 px-2.5 py-2 text-left text-sm text-indigo-700 hover:bg-indigo-50"
          >
            <Plus size={16} /> {t('nav.addChurch')}
          </button>
        </div>
      )}
    </div>
  )
}

export function LanguageSwitch({ compact }: { compact?: boolean }) {
  const { me } = useAuth()
  const { i18n } = useTranslation()
  const next = currentLanguage() === 'cs' ? 'en' : 'cs'
  const change = async () => {
    await setLanguage(next)
    if (me && !viewAs) await api.put('/api/account/language', { language: next }).catch(() => undefined)
  }
  return (
    <button
      type="button"
      onClick={change}
      className="flex items-center gap-1 rounded-lg px-2 py-1.5 text-xs font-semibold text-slate-600 hover:bg-slate-100"
      title={next === 'en' ? 'English' : 'Čeština'}
    >
      <Globe size={15} />
      {compact ? next.toUpperCase() : i18n.language.toUpperCase()}
    </button>
  )
}

function UserMenu() {
  const { t } = useTranslation()
  const { me, logout } = useAuth()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const ref = useClickOutside(() => setOpen(false))
  if (!me) return null

  return (
    <div ref={ref} className="relative">
      <button type="button" onClick={() => setOpen(!open)} className="rounded-full ring-indigo-200 hover:ring-4" aria-label={t('nav.account')}>
        <Avatar firstName={me.firstName} lastName={me.lastName} />
      </button>
      {open && (
        <div className="absolute right-0 z-40 mt-2 w-60 rounded-xl border border-slate-200 bg-white p-1.5 shadow-lg">
          <div className="border-b border-slate-100 px-2.5 pt-1 pb-2">
            <p className="truncate text-sm font-semibold">{fullName({ ...me, shownAs: myNickname(me.church) })}</p>
            <p className="truncate text-xs text-slate-500">{me.email}</p>
          </div>
          <button
            type="button"
            onClick={() => {
              setOpen(false)
              navigate('/settings')
            }}
            className="flex w-full items-center gap-2 rounded-lg px-2.5 py-2 text-left text-sm hover:bg-slate-50"
          >
            <Settings size={16} /> {t('nav.settings')}
          </button>
          <button
            type="button"
            onClick={async () => {
              if (viewAs) return stopViewAs()
              await logout()
              navigate('/login')
            }}
            className="flex w-full items-center gap-2 rounded-lg px-2.5 py-2 text-left text-sm text-rose-700 hover:bg-rose-50"
          >
            <LogOut size={16} /> {viewAs ? t('viewAs.stop') : t('nav.logout')}
          </button>
        </div>
      )}
    </div>
  )
}

export function Layout() {
  const { t } = useTranslation()
  const { church } = useAuth()
  const { bottom } = useNavigation()
  const [drawer, setDrawer] = useState(false)
  const newMessages = useChatUnread()?.common.count ?? 0


  return (
    <div className="min-h-screen bg-slate-50 print:bg-white">
      {/* Horní lišta */}
      <header className="sticky top-0 z-30 print:hidden border-b border-slate-200 bg-white/90 backdrop-blur">
        <div className="flex h-14 items-center gap-2 px-3 lg:px-4">
          <div className="min-w-0 flex-1 lg:w-64 lg:flex-none">
            <ChurchSwitcher />
          </div>
          <div className="hidden flex-1 lg:block" />
          <LanguageSwitch />
          <UserMenu />
        </div>
      </header>

      <div className="flex">
        {/* Strom vlevo (počítač) */}
        <aside className="sticky top-14 hidden h-[calc(100vh-3.5rem)] w-64 shrink-0 overflow-y-auto border-r border-slate-200 bg-white px-3 py-4 lg:block print:hidden">
          <NavTree />
        </aside>

        <main className="min-w-0 flex-1 px-3 pt-4 pb-24 sm:px-5 lg:px-8 lg:pt-6 lg:pb-10 print:p-0">
          <Outlet />
        </main>
      </div>

      {/* Spodní lišta (mobil) */}
      <nav className="fixed inset-x-0 bottom-0 z-30 print:hidden border-t border-slate-200 bg-white/95 pb-[env(safe-area-inset-bottom)] backdrop-blur lg:hidden">
        <div className="flex">
          {bottom.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              className={({ isActive }) =>
                cx('flex flex-1 flex-col items-center gap-0.5 py-2 text-[11px] font-medium', isActive ? 'text-indigo-700' : 'text-slate-500')
              }
            >
              <item.icon size={21} />
              {item.label}
            </NavLink>
          ))}
          <button type="button" onClick={() => setDrawer(true)} className="flex flex-1 flex-col items-center gap-0.5 py-2 text-[11px] font-medium text-slate-500">
            <Menu size={21} />
            {t('nav.menu')}
            {!!church && church.pendingJoinRequests + church.pendingRoleRequests + newMessages > 0 && <span className="absolute mt-0.5 ml-6 h-2 w-2 rounded-full bg-rose-500" />}
          </button>
        </div>
      </nav>

      {/* Celý strom jako zásuvka (mobil) */}
      {drawer && (
        <div className="fixed inset-0 z-40 bg-slate-900/40 lg:hidden" onClick={() => setDrawer(false)}>
          <div className="absolute inset-y-0 right-0 w-80 max-w-[85vw] overflow-y-auto bg-white p-4 shadow-xl" onClick={(e) => e.stopPropagation()}>
            <div className="mb-4 flex items-center justify-between">
              <span className="text-lg font-bold text-emerald-700">ChRM</span>
              <button type="button" onClick={() => setDrawer(false)} className="rounded-lg p-1 text-slate-500 hover:bg-slate-100" aria-label={t('common.close')}>
                <X size={22} />
              </button>
            </div>
            <NavTree onNavigate={() => setDrawer(false)} />
          </div>
        </div>
      )}

      {church?.privacyNoticePending && !viewAs && <PrivacyNotice />}
      <ViewAsBanner />
      <PushSync />
    </div>
  )
}
