import { useTranslation } from 'react-i18next'
import { NavLink } from 'react-router'
import { useAppAbility } from '../auth/authContext'
import { cx } from './ui'

/** Záložky stránky Lidé: seznam a „Role a štítky“. Kdo smí jen jedno, záložky nevidí. */
export function PeopleTabs() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  if (!ability.can('read', 'Person') || !ability.can('read', 'Team')) return null
  const tab = ({ isActive }: { isActive: boolean }) =>
    cx('flex min-h-11 flex-1 items-center justify-center rounded-lg px-3 text-center text-sm font-medium', isActive ? 'bg-white text-indigo-700 shadow-sm' : 'text-slate-600')
  return (
    <nav className="mb-4 flex max-w-md rounded-xl bg-slate-200/70 p-1">
      <NavLink to="/people" end className={tab}>
        {t('people.tabList')}
      </NavLink>
      <NavLink to="/people/who" className={tab}>
        {t('nav.who')}
      </NavLink>
    </nav>
  )
}
