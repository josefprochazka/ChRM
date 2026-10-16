import type { ReactNode } from 'react'
import { Navigate, Outlet, useLocation } from 'react-router'
import { Spinner } from '../components/ui'
import { useAuth } from './authContext'

/** Bez přihlášení se nezobrazí nic kromě přihlašovacích stránek. */
export function RequireAuth() {
  const { me, isLoading } = useAuth()
  const location = useLocation()

  if (isLoading) return <Spinner />
  if (!me) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  return <Outlet />
}

/** Stránka jen pro uživatele s danou schopností – jinak informace místo obsahu. */
export function RequireAbility({ allowed, children }: { allowed: boolean; children: ReactNode }) {
  if (!allowed) {
    return <p className="rounded-lg bg-amber-50 p-4 text-amber-900">Na tuto stránku nemáte oprávnění.</p>
  }
  return <>{children}</>
}
