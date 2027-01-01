import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../../api/client'
import { todayIso } from '../../lib/labels'
import { planYearOf, storedYear, storeYear } from '../../lib/planYear'
import { currentLanguage } from '../../i18n'
import type { BibleBook } from '../../lib/bible'

export interface PlanWeek {
  number: number
  from: string
  to: string
  days: PlanDay[]
}

export interface PlanDay {
  date: string
  newTestament: string[]
  oldTestament: string[]
}

export interface ReadingPlan {
  translation: string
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
  verses: { number: number; text: string; source: string | null }[]
  /** Upozornění, že jiné Bible mají kapitolu očíslovanou jinak. */
  notes: string[]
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
  { id: 'csp', name: 'Český studijní překlad (ČSP)', short: 'ČSP' },
  { id: 'ces_bible', name: 'Bible21', short: 'Bible21' },
  { id: 'ces_bkr', name: 'Bible kralická', short: 'Kralická' },
  { id: 'eng_kjv', name: 'King James Version (EN)', short: 'KJV' },
  { id: 'BSB', name: 'Berean Standard Bible (EN)', short: 'BSB' },
]

export const translationName = (id: string) => translations.find((t) => t.id === id)?.short ?? id

export const lengths = ['para', 'detail'] as const

// Texty Bible se nemění, stačí je stáhnout jednou.
export const useBooks = (translation: string) =>
  useQuery({
    queryKey: ['bible', 'books', translation, currentLanguage()],
    queryFn: () => api.get<BibleBook[]>(`/api/bible/books?translation=${translation}`),
    staleTime: Infinity,
  })

const yearKey = 'chrm.bible.year'

/** Rok plánu, který má člověk otevřený: zůstane i po zavření appky a zapisuje se do něj i přečtené ze čtečky. */
export function usePlanYear(): [number, (year: number) => void] {
  const today = todayIso()
  const [year, setYear] = useState(() => storedYear(localStorage.getItem(yearKey), today) ?? planYearOf(today))
  return [
    year,
    (next) => {
      localStorage.setItem(yearKey, storeYear(today, next))
      setYear(next)
    },
  ]
}

export const usePlan = (year: number, translation: string) =>
  useQuery({
    queryKey: ['bible', 'plan', year, translation],
    queryFn: () => api.get<ReadingPlan>(`/api/bible/plan?translation=${translation}&year=${year}`),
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
export function useMarkRead(year: number | undefined, translation: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ chapters, read }: { chapters: string[]; read: boolean }) => api.put('/api/bible/read', { year, chapters, read, translation }),
    onMutate: async ({ chapters, read }) => {
      await queryClient.cancelQueries({ queryKey: ['bible', 'plan'] })
      queryClient.setQueriesData<ReadingPlan>({ queryKey: ['bible', 'plan'] }, (plan) => {
        if (!plan || plan.year !== year || plan.translation !== translation) return plan
        const others = plan.read.filter((c) => !chapters.includes(c))
        return { ...plan, read: read ? [...others, ...chapters] : others }
      })
    },
    onSettled: () => queryClient.isMutating() <= 1 && queryClient.invalidateQueries({ queryKey: ['bible', 'plan'] }),
  })
}

/** Naposledy zvolená hodnota (délka komentáře) – pamatuje si ji tohle zařízení. */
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

export interface Bookmark {
  translation: string | null
  lastChapter: string | null
  /** Plán po týdnech; výchozí je po dnech. */
  byWeek: boolean
}

const bookmarkKey = ['bible', 'bookmark']

export const useBookmark = () => useQuery({ queryKey: bookmarkKey, queryFn: () => api.get<Bookmark>('/api/bible/bookmark') })

/** Zvolená Bible a kde jsem skončil. Je to u účtu, takže to platí i na jiném zařízení a je to v záloze. */
export function useMoveBookmark() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationKey: ['bible-bookmark'],
    // Postupně za sebou, ať poslední otevřená kapitola vyhraje.
    scope: { id: 'bible-bookmark' },
    mutationFn: (move: { translation: string; lastChapter?: string; byWeek?: boolean }) => api.put<Bookmark>('/api/bible/bookmark', move),
    onMutate: (move) => queryClient.setQueryData<Bookmark>(bookmarkKey, (old) => ({
        translation: move.translation,
        lastChapter: move.lastChapter ?? old?.lastChapter ?? null,
        byWeek: move.byWeek ?? old?.byWeek ?? false,
      })),
    onSuccess: (saved) => queryClient.isMutating({ mutationKey: ['bible-bookmark'] }) <= 1 && queryClient.setQueryData(bookmarkKey, saved),
  })
}

export function useTranslationChoice(): [string, (translation: string) => void] {
  const bookmark = useBookmark()
  const move = useMoveBookmark()
  // Kdo si Bibli vybral ještě před ukládáním k účtu, má ji jen v zařízení.
  const before = localStorage.getItem('chrm.bible.translation')
  const fallback = translations.some((t) => t.id === before) ? before! : currentLanguage() === 'en' ? 'BSB' : 'ces_bible'
  return [bookmark.data?.translation ?? fallback, (translation) => move.mutate({ translation })]
}
