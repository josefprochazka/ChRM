import { subject } from '@casl/ability'
import { useAppAbility, useAuth } from './authContext'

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

/** Vede uživatel tuto konkrétní skupinku? (nebo je admin) */
export function useCanLeadGroup(groupId: string | undefined): boolean {
  const ability = useAppAbility()
  return groupId !== undefined && ability.can('lead', subject('Group', { id: groupId }))
}
