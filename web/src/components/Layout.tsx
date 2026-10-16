import { NavLink, Outlet, useNavigate } from 'react-router'
import { useAppAbility, useAuth } from '../auth/authContext'
import { useCanViewSection } from '../auth/abilityHooks'
import { fullName, roleLabel } from '../lib/labels'

const linkClass = ({ isActive }: { isActive: boolean }) =>
  `rounded-lg px-3 py-2 text-sm font-medium ${isActive ? 'bg-indigo-50 text-indigo-700' : 'text-slate-600 hover:bg-slate-100'}`

export function Layout() {
  const { me, logout } = useAuth()
  const ability = useAppAbility()
  const canSeeMusic = useCanViewSection('music')
  const navigate = useNavigate()

  const handleLogout = async () => {
    await logout()
    navigate('/login')
  }

  // Menu se skládá podle schopností z CASL – co uživatel nesmí, to nevidí (server to stejně odmítne).
  return (
    <div className="min-h-screen bg-slate-50">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-2 px-4 py-3">
          <NavLink to="/" className="mr-4 text-lg font-bold text-indigo-700">
            ChRM
          </NavLink>
          <nav className="flex flex-1 flex-wrap gap-1">
            <NavLink to="/" end className={linkClass}>
              Přehled
            </NavLink>
            {ability.can('read', 'Person') && (
              <NavLink to="/people" className={linkClass}>
                Lidé
              </NavLink>
            )}
            <NavLink to="/groups" className={linkClass}>
              Skupinky
            </NavLink>
            {canSeeMusic && (
              <NavLink to="/music" className={linkClass}>
                Hudba
              </NavLink>
            )}
            {ability.can('manage', 'Access') && (
              <NavLink to="/admin" className={linkClass}>
                Admin
              </NavLink>
            )}
          </nav>
          {me && (
            <div className="flex items-center gap-3 text-sm">
              <span className="text-slate-600">
                {fullName(me)} <span className="text-slate-400">· {me.roles.filter((r) => r !== 'Clen').map((r) => roleLabel[r]).join(', ') || 'Člen'}</span>
              </span>
              <button type="button" onClick={handleLogout} className="text-indigo-700 hover:underline">
                Odhlásit
              </button>
            </div>
          )}
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6">
        <Outlet />
      </main>
    </div>
  )
}
