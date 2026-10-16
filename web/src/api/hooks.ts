import { useMutation, useQuery, useQueryClient, type QueryKey } from '@tanstack/react-query'
import { api, query } from './client'
import type {
  AdminUser,
  AttendanceOverview,
  AuditEntry,
  CareAssignment,
  GroupDetail,
  GroupListItem,
  Note,
  PagedResult,
  PermissionOverview,
  PersonDetail,
  PersonFilter,
  PersonListItem,
  PersonRef,
  ServiceType,
  WeekAttendance,
} from './types'

// Ukázka: TanStack Query – cache, stav načítání a invalidace po změně na jednom místě.

export const usePeople = (filter: PersonFilter, enabled = true) =>
  useQuery({
    queryKey: ['people', filter],
    queryFn: () => api.get<PagedResult<PersonListItem>>(`/api/people${query({ ...filter })}`),
    enabled,
    placeholderData: (previous) => previous,
  })

export const usePerson = (id: string | undefined, enabled = true) =>
  useQuery({ queryKey: ['person', id], queryFn: () => api.get<PersonDetail>(`/api/people/${id}`), enabled: !!id && enabled })

export const useServiceTypes = (includeInactive = false) =>
  useQuery({
    queryKey: ['service-types', includeInactive],
    queryFn: () => api.get<ServiceType[]>(`/api/service-types${query({ includeInactive })}`),
    staleTime: 5 * 60_000,
  })

export const useGroups = (filter: { search?: string; leaderPersonId?: string; includeArchived?: boolean } = {}) =>
  useQuery({ queryKey: ['groups', filter], queryFn: () => api.get<GroupListItem[]>(`/api/groups${query(filter)}`) })

export const useGroup = (id: string | undefined) =>
  useQuery({ queryKey: ['group', id], queryFn: () => api.get<GroupDetail>(`/api/groups/${id}`), enabled: !!id })

export const useWeekAttendance = (groupId: string, week: string, enabled: boolean) =>
  useQuery({
    queryKey: ['attendance-week', groupId, week],
    queryFn: () => api.get<WeekAttendance>(`/api/groups/${groupId}/attendance/week${query({ week })}`),
    enabled,
  })

export const useAttendanceOverview = (groupId: string, from: string, to: string, enabled: boolean) =>
  useQuery({
    queryKey: ['attendance-overview', groupId, from, to],
    queryFn: () => api.get<AttendanceOverview>(`/api/groups/${groupId}/attendance${query({ from, to })}`),
    enabled,
  })

export const useNotes = (personId: string | undefined, enabled = true) =>
  useQuery({ queryKey: ['notes', personId], queryFn: () => api.get<Note[]>(`/api/people/${personId}/notes`), enabled: !!personId && enabled })

export const useCaregivers = (personId: string | undefined, enabled = true) =>
  useQuery({
    queryKey: ['caregivers', personId],
    queryFn: () => api.get<CareAssignment[]>(`/api/people/${personId}/caregivers`),
    enabled: !!personId && enabled,
  })

export const useMyPeople = () => useQuery({ queryKey: ['my-people'], queryFn: () => api.get<PersonRef[]>('/api/me/people') })

export const useMusicians = (enabled: boolean) =>
  useQuery({ queryKey: ['musicians'], queryFn: () => api.get<PersonRef[]>('/api/sections/music/musicians'), enabled })

export const useAdminUsers = (enabled = true) =>
  useQuery({ queryKey: ['admin-users'], queryFn: () => api.get<AdminUser[]>('/api/admin/users'), enabled })

export const usePermissionOverview = () =>
  useQuery({ queryKey: ['admin-permissions'], queryFn: () => api.get<PermissionOverview>('/api/admin/permissions') })

export const useAudit = (page: number) =>
  useQuery({
    queryKey: ['audit', page],
    queryFn: () => api.get<PagedResult<AuditEntry>>(`/api/admin/audit${query({ page, pageSize: 50 })}`),
    placeholderData: (previous) => previous,
  })

/** Mutace, která po úspěchu zneplatní uvedené dotazy (data se načtou znovu). */
export function useApiMutation<TVariables, TResult = unknown>(fn: (variables: TVariables) => Promise<TResult>, invalidate: QueryKey[]) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: async () => {
      await Promise.all(invalidate.map((queryKey) => queryClient.invalidateQueries({ queryKey })))
    },
  })
}
