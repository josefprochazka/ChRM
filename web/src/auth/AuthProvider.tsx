import { AbilityProvider } from '@casl/react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, type ReactNode } from 'react'
import { ApiError, api, refreshCsrfToken } from '../api/client'
import type { Me } from '../api/types'
import { currentLanguage, setLanguage } from '../i18n'
import { disablePush, showUnread } from '../lib/push'
import { viewAs } from '../lib/viewAs'
import { defineAbilityFor } from './ability'
import { AuthContext, type AuthState } from './authContext'

const fetchMe = async (): Promise<Me | null> => {
  try {
    return await api.get<Me>('/api/account')
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) return null
    throw error
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const meQuery = useQuery({ queryKey: ['me'], queryFn: fetchMe, staleTime: 60_000 })

  const me = meQuery.data ?? null
  const ability = useMemo(() => defineAbilityFor(me?.church ?? null), [me])

  // Jazyk účtu má přednost (přihlášení z jiného zařízení).
  useEffect(() => {
    if (me && !viewAs && me.language !== currentLanguage()) void setLanguage(me.language)
  }, [me])

  /** Po přihlášení, přepnutí kostela apod. – všechno načíst znovu (data jiného kostela nesmí zůstat v cache). */
  const reload = useCallback(async () => {
    await refreshCsrfToken()
    // Účet nechat v cache (sleduje ho AuthProvider), všechno ostatní zahodit.
    queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== 'me' })
    queryClient.setQueryData(['me'], await fetchMe())
  }, [queryClient])

  const login = useCallback(
    async (email: string, password: string) => {
      await api.post('/api/auth/login', { email, password })
      await reload()
    },
    [reload],
  )

  const logout = useCallback(async () => {
    // Na odhlášený telefon už zprávy nechodí. Když se to nepovede, odhlášení to nezastaví.
    await disablePush().catch(() => undefined)
    await showUnread(0, 0).catch(() => undefined)
    await api.post('/api/auth/logout')
    await refreshCsrfToken()
    queryClient.clear()
    queryClient.setQueryData(['me'], null)
  }, [queryClient])

  const switchChurch = useCallback(
    async (churchId: string) => {
      await api.post('/api/churches/switch', { churchId })
      await reload()
    },
    [reload],
  )

  const value = useMemo<AuthState>(
    () => ({ me, church: me?.church ?? null, isLoading: meQuery.isLoading, login, logout, reload, switchChurch }),
    [me, meQuery.isLoading, login, logout, reload, switchChurch],
  )

  return (
    <AuthContext value={value}>
      <AbilityProvider value={ability}>{children}</AbilityProvider>
    </AuthContext>
  )
}
