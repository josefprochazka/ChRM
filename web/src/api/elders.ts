import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { api } from './client'
import type { ElderAgenda, ElderCase, ElderPerson, ElderTask } from './types'

// Data staršovstva. Dotazy se pouštějí jen na stránkách, které má jen starší, vikář a správce; server to hlídá znovu.
// Při setkání upravuje víc lidí naráz, proto se občas načtou znovu samy.
const refetchInterval = 10_000

export const elderKeys = { agenda: ['elder-agenda'], cases: ['elder-cases'], tasks: ['elder-tasks'] }

export const useElderPeople = () =>
  useQuery({ queryKey: ['elder-people'], queryFn: () => api.get<ElderPerson[]>('/api/elders/people'), staleTime: 60_000 })

export const useElderAgenda = (take: number) =>
  useQuery({
    queryKey: [...elderKeys.agenda, take],
    queryFn: () => api.get<ElderAgenda>(`/api/elders/agenda?take=${take}`),
    placeholderData: keepPreviousData,
    refetchInterval,
  })

export const useElderCases = () => useQuery({ queryKey: elderKeys.cases, queryFn: () => api.get<ElderCase[]>('/api/elders/cases'), refetchInterval })

export const useElderTasks = () => useQuery({ queryKey: elderKeys.tasks, queryFn: () => api.get<ElderTask[]>('/api/elders/tasks'), refetchInterval })

export const useMyElderTasks = () => useQuery({ queryKey: [...elderKeys.tasks, 'mine'], queryFn: () => api.get<ElderTask[]>('/api/elders/tasks/mine') })
