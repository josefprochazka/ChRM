import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, Outlet, useLocation } from 'react-router'
import { Spinner } from '../components/ui'
import { useAuth } from './authContext'

/** Bez přihlášení se nezobrazí nic kromě přihlašovacích stránek. */
export function RequireSignedIn() {
  const { me, isLoading } = useAuth()
  const location = useLocation()

  if (isLoading) return <Spinner />
  if (!me) return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  return <Outlet />
}

/** Stránky kostela – bez otevřeného kostela vede cesta na uvítání (založit / přidat se). */
export function RequireChurch() {
  const { church } = useAuth()
  if (!church) return <Navigate to="/welcome" replace />
  return <Outlet />
}

/** Stránka jen pro uživatele s danou schopností – jinak informace místo obsahu. */
export function RequireAbility({ allowed, children }: { allowed: boolean; children: ReactNode }) {
  const { t } = useTranslation()
  const { church } = useAuth()
  if (!allowed) {
    return (
      <div className="rounded-xl bg-amber-50 p-4 text-amber-900">
        <p>{t('common.noPermission')}</p>
        {church && !church.permissions.includes('access.manage') && (
          <Link to="/ask" className="mt-3 inline-flex min-h-11 items-center rounded-xl bg-white px-4 font-semibold shadow-sm hover:shadow">
            {t('ask.cta')}
          </Link>
        )}
      </div>
    )
  }
  return <>{children}</>
}
