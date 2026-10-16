import { AbilityProvider } from '@casl/react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useMemo, type ReactNode } from 'react'
import { ApiError, api, refreshCsrfToken } from '../api/client'
import type { Me } from '../api/types'
import { defineAbilityFor } from './ability'
import { AuthContext, type AuthState } from './authContext'

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()

  const meQuery = useQuery({
    queryKey: ['me'],
    queryFn: async () => {
      try {
        return await api.get<Me>('/api/me')
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null
        throw error
      }
    },
    staleTime: 60_000,
  })

  const me = meQuery.data ?? null
  const ability = useMemo(() => defineAbilityFor(me), [me])

  const reload = useCallback(async () => {
    await refreshCsrfToken()
    queryClient.clear()
    await queryClient.fetchQuery({ queryKey: ['me'], queryFn: () => api.get<Me>('/api/me').catch(() => null) })
  }, [queryClient])

  const login = useCallback(
    async (email: string, password: string) => {
      await api.post('/api/auth/login', { email, password })
      await reload()
    },
    [reload],
  )

  const logout = useCallback(async () => {
    await api.post('/api/auth/logout')
    await refreshCsrfToken()
    queryClient.clear()
    queryClient.setQueryData(['me'], null)
  }, [queryClient])

  const value = useMemo<AuthState>(
    () => ({ me, isLoading: meQuery.isLoading, login, logout, reload }),
    [me, meQuery.isLoading, login, logout, reload],
  )

  return (
    <AuthContext value={value}>
      <AbilityProvider value={ability}>{children}</AbilityProvider>
    </AuthContext>
  )
}
