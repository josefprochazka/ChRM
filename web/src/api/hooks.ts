import { useMutation, useQuery, useQueryClient, type QueryKey } from '@tanstack/react-query'
import { useAuth } from '../auth/authContext'
import { api, query } from './client'
import type {
  AdminUser,
  ChatUnread,
  Band,
  BandRotation,
  SongDetail,
  SongListItem,
  AuditEntry,
  ChurchSettings,
  JoinRequest,
  RoleOption,
  RoleRequest,
  MySchedule,
  PlatformOverview,
  Schedule,
  ScheduleCandidate,
  ScheduleColumn,
  ScheduleSong,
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
  Team,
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

/** Starší, vedoucí a služby i s lidmi. */
export const useTeams = () => useQuery({ queryKey: ['teams'], queryFn: () => api.get<Team[]>('/api/service-types/teams') })

export const useGroups = (filter: { search?: string; leaderPersonId?: string; includeArchived?: boolean } = {}, enabled = true) =>
  useQuery({ queryKey: ['groups', filter], queryFn: () => api.get<GroupListItem[]>(`/api/groups${query(filter)}`), enabled })

export const useGroup = (id: string | undefined) =>
  useQuery({ queryKey: ['group', id], queryFn: () => api.get<GroupDetail>(`/api/groups/${id}`), enabled: !!id })

export const useNotes = (personId: string | undefined, enabled = true) =>
  useQuery({ queryKey: ['notes', personId], queryFn: () => api.get<Note[]>(`/api/people/${personId}/notes`), enabled: !!personId && enabled })

export const useCaregivers = (personId: string | undefined, enabled = true) =>
  useQuery({
    queryKey: ['caregivers', personId],
    queryFn: () => api.get<CareAssignment[]>(`/api/people/${personId}/caregivers`),
    enabled: !!personId && enabled,
  })

export const useMyPeople = () => useQuery({ queryKey: ['my-people'], queryFn: () => api.get<PersonRef[]>('/api/me/people') })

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

// --- Kostel a rozpis ---

export const useSchedule = (from?: string, to?: string) =>
  useQuery({
    queryKey: ['schedule', from, to],
    queryFn: () => api.get<Schedule>(`/api/schedule${query({ from, to })}`),
    placeholderData: (previous) => previous,
  })

export const useScheduleCandidates = (enabled: boolean) =>
  useQuery({ queryKey: ['schedule-candidates'], queryFn: () => api.get<ScheduleCandidate[]>('/api/schedule/candidates'), enabled, staleTime: 60_000 })

/** Písně k výběru do buňky rozpisu. */
export const useScheduleSongs = () =>
  useQuery({ queryKey: ['schedule-songs'], queryFn: () => api.get<ScheduleSong[]>('/api/schedule/songs'), staleTime: 60_000 })

export const useMySchedule = () => useQuery({ queryKey: ['my-schedule'], queryFn: () => api.get<MySchedule>('/api/schedule/my') })

export const useScheduleColumns = () =>
  useQuery({ queryKey: ['schedule-columns'], queryFn: () => api.get<ScheduleColumn[]>('/api/schedule/columns') })

export const useChurchSettings = (enabled = true) =>
  useQuery({ queryKey: ['church-settings'], queryFn: () => api.get<ChurchSettings>('/api/church'), enabled })

export const useRoleOptions = () => useQuery({ queryKey: ['role-options'], queryFn: () => api.get<RoleOption[]>('/api/role-requests/my') })

export const useRoleRequests = (enabled = true) =>
  useQuery({ queryKey: ['role-requests'], queryFn: () => api.get<RoleRequest[]>('/api/role-requests'), enabled })

export const useJoinRequests = (enabled = true) =>
  useQuery({ queryKey: ['join-requests'], queryFn: () => api.get<JoinRequest[]>('/api/church/join-requests'), enabled })

export const usePlatform = () => useQuery({ queryKey: ['platform'], queryFn: () => api.get<PlatformOverview>('/api/platform/churches') })

// --- Písně a kapely ---

export const useSongs = (enabled = true) => useQuery({ queryKey: ['songs'], queryFn: () => api.get<SongListItem[]>('/api/songs'), enabled })

/** Nepřečtené zprávy v obou chatech; hlídá se jen, když je appka vidět. */
export const useChatUnread = () => {
  const { church } = useAuth()
  return useQuery({ queryKey: ['chat-unread', church?.personId], queryFn: () => api.get<ChatUnread>('/api/chat/unread'), enabled: !!church, refetchInterval: 60_000, refetchOnWindowFocus: true }).data
}

export const useSong = (id: string | undefined) =>
  useQuery({ queryKey: ['song', id], queryFn: () => api.get<SongDetail>(`/api/songs/${id}`), enabled: !!id })

export const useBands = (enabled = true) => useQuery({ queryKey: ['bands'], queryFn: () => api.get<Band[]>('/api/bands'), enabled })
/** Střídání kapel a nejbližší neděle podle něj. */
export const useBandRotation = (enabled: boolean) =>
  useQuery({ queryKey: ['band-rotation'], queryFn: () => api.get<BandRotation>('/api/bands/rotation'), enabled })
/** Veřejné volby serveru: přihlášení přes Google, zda smí kostel založit kdokoli (jinak jen správce platformy). */
export const useAuthOptions = () =>
  useQuery({
    queryKey: ['auth-options'],
    queryFn: () => api.get<{ googleEnabled: boolean; churchCreationOpen: boolean }>('/api/auth/options'),
    staleTime: Infinity,
  })
