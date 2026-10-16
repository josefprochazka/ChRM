import { useAbility } from '@casl/react'
import { createContext, useContext } from 'react'
import type { Me } from '../api/types'
import type { AppAbility } from './ability'

export interface AuthState {
  me: Me | null
  isLoading: boolean
  login: (email: string, password: string) => Promise<void>
  logout: () => Promise<void>
  reload: () => Promise<void>
}

export const AuthContext = createContext<AuthState | null>(null)

export function useAuth(): AuthState {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used inside <AuthProvider>')
  return context
}

/** Vlastní hook nad CASL – typovaná ability aktuálního uživatele. */
export const useAppAbility = () => useAbility<AppAbility>()
