import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../../api/client'
import { currentLanguage } from '../../i18n'
import type { BibleBook } from '../../lib/bible'

export interface PlanWeek {
  number: number
  from: string
  to: string
  newTestament: string[]
  oldTestament: string[]
}

export interface ReadingPlan {
  year: number
  currentYear: number
  currentWeek: number
  weeks: PlanWeek[]
  read: string[]
}

export interface BibleChapter {
  chapter: string
  label: string
  translation: string
  verses: { number: number; text: string }[]
}

export interface CommentKey {
  source: 'own' | 'shared' | 'none'
  provider: string | null
  remainingToday: number | null
}

export interface BibleComment {
  id: string
  label: string
  passages: string[]
  translation: string
  length: string
  focus: string | null
  text: string
  provider: string
  createdAt: string
  existing: boolean
}

export const translations = [
  { id: 'ces_bible', name: 'Bible21' },
  { id: 'ces_bkr', name: 'Bible kralická' },
  { id: 'BSB', name: 'Berean Standard Bible (EN)' },
]

export const lengths = ['one', 'short', 'para', 'detail'] as const

// Texty Bible se nemění, stačí je stáhnout jednou.
export const useBooks = () =>
  useQuery({ queryKey: ['bible', 'books', currentLanguage()], queryFn: () => api.get<BibleBook[]>('/api/bible/books'), staleTime: Infinity })

export const usePlan = (year: number | null) =>
  useQuery({
    queryKey: ['bible', 'plan', year],
    queryFn: () => api.get<ReadingPlan>(`/api/bible/plan${year ? `?year=${year}` : ''}`),
    placeholderData: (previous) => previous,
  })

export const useChapter = (translation: string, chapter: string) =>
  useQuery({
    queryKey: ['bible', 'text', translation, chapter, currentLanguage()],
    queryFn: () => api.get<BibleChapter>(`/api/bible/text/${translation}/${chapter}`),
    staleTime: Infinity,
  })

export const useCommentKey = () => useQuery({ queryKey: ['bible', 'key'], queryFn: () => api.get<CommentKey>('/api/bible/key') })

export const useComments = () => useQuery({ queryKey: ['bible', 'comments'], queryFn: () => api.get<BibleComment[]>('/api/bible/comments') })

/** Odškrtnutí se ukáže hned, server se dožene na pozadí; když to nevyjde, vrátí se zpátky. */
export function useMarkRead(year: number | undefined) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ chapters, read }: { chapters: string[]; read: boolean }) => api.put('/api/bible/read', { year, chapters, read }),
    onMutate: async ({ chapters, read }) => {
      await queryClient.cancelQueries({ queryKey: ['bible', 'plan'] })
      queryClient.setQueriesData<ReadingPlan>({ queryKey: ['bible', 'plan'] }, (plan) => {
        if (!plan || plan.year !== year) return plan
        const others = plan.read.filter((c) => !chapters.includes(c))
        return { ...plan, read: read ? [...others, ...chapters] : others }
      })
    },
    onSettled: () => queryClient.isMutating() <= 1 && queryClient.invalidateQueries({ queryKey: ['bible', 'plan'] }),
  })
}

/** Naposledy zvolená hodnota (překlad, délka komentáře) – pamatuje si ji tohle zařízení. */
export function useRemembered(key: string, fallback: string, allowed: readonly string[]): [string, (value: string) => void] {
  const [value, setValue] = useState(() => {
    const stored = localStorage.getItem(key)
    return stored && allowed.includes(stored) ? stored : fallback
  })
  return [
    value,
    (next) => {
      localStorage.setItem(key, next)
      setValue(next)
    },
  ]
}

export const useTranslationChoice = () => useRemembered('chrm.bible.translation', currentLanguage() === 'en' ? 'BSB' : 'ces_bible', translations.map((t) => t.id))
