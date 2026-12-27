import { subject } from '@casl/ability'
import { useAppAbility, useAuth } from './authContext'
import { songBanRoles } from '../lib/roles'

/** Sekce podle služby (např. „music“ jen pro hudebníky). */
export function useCanViewSection(key: string): boolean {
  const ability = useAppAbility()
  return ability.can('view', subject('Section', { key }))
}

/** Přidávat a odebírat členy smí správce a každý vedoucí skupinky, i v ostatních skupinkách. */
export function useCanEditGroupMembers(): boolean {
  const ability = useAppAbility()
  const { church } = useAuth()
  return ability.can('manage', 'Group') || !!church?.ledGroupIds.length
}

/** Štítek „Nehrát“ u písní vidí a mění jen hudebník, starší, vikář a správce (hlídá i server). */
export function useCanSeeSongBans(): boolean {
  const { church } = useAuth()
  return !!church?.roles.some((r) => songBanRoles.some((allowed) => allowed === r))
}
