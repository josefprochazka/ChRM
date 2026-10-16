import { subject } from '@casl/ability'
import { useAppAbility } from './authContext'

/** Sekce podle služby (např. „music“ jen pro hudebníky). */
export function useCanViewSection(key: string): boolean {
  const ability = useAppAbility()
  return ability.can('view', subject('Section', { key }))
}

/** Vede uživatel tuto konkrétní skupinku? (nebo je admin) */
export function useCanLeadGroup(groupId: string | undefined): boolean {
  const ability = useAppAbility()
  return groupId !== undefined && ability.can('lead', subject('Group', { id: groupId }))
}
