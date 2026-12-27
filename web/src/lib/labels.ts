import { withBand } from './bandRotation'
import type { DayOfWeek, ImportRowStatus, MembershipStatus, Role } from '../api/types'
import { currentLanguage, t } from '../i18n'

/** Slovník, který překládá v okamžiku čtení – `roleLabel.Admin` vrátí text v aktuálním jazyce. */
function translated<K extends string>(prefix: string): Record<K, string> {
  return new Proxy({} as Record<K, string>, {
    get: (_, key) => {
      const path = `${prefix}.${String(key)}`
      const text = t(path)
      return text === path ? String(key) : text
    },
  })
}

export const membershipLabel = translated<MembershipStatus>('membership')
export const roleLabel = translated<Role>('roles')
export const dayLabel = translated<DayOfWeek>('days')
export const importStatusLabel = translated<ImportRowStatus>('importStatus')
export const auditActionLabel = translated<string>('audit')
export const sectionLabel = translated<string>('sections')

export const days: DayOfWeek[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

/** Jméno, jak ho mají vidět ostatní: přezdívka, když si ji člověk nechal ukazovat, jinak jméno a příjmení. */
export const fullName = (p: { firstName: string; lastName?: string | null; shownAs?: string | null }) =>
  p.shownAs || (p.lastName ? `${p.firstName} ${p.lastName}` : p.firstName)

/** „Barbora Nováková (Babu)“ – kde je potřeba poznat, kdo se pod přezdívkou skrývá. */
export const nameWithNickname = (p: { firstName: string; lastName?: string | null; nickname?: string | null }) =>
  p.nickname ? `${fullName(p)} (${p.nickname})` : fullName(p)

/** Pod čím mě vidí ostatní: moje první přezdívka, když ji ukazuju; jinak null = normální jméno. */
export const myNickname = (church: { nickname: string | null; showNickname: boolean } | null | undefined) =>
  (church?.showNickname && nicknames(church)[0]) || null

/** „Jan N.“ – krátké jméno do buněk rozpisu (jako v sheetu). */
export const shortName = (p: { firstName: string; lastName?: string | null }) => (p.lastName ? `${p.firstName} ${p.lastName[0]}.` : p.firstName)

const words = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .split(/[^\p{L}\p{N}]+/u)
    .filter(Boolean)

const nicknames = (p: { nickname?: string | null }) => (p.nickname ?? '').split(',').map((n) => n.trim()).filter(Boolean)

/** Jméno do buňky rozpisu: přezdívka („Pepík“), jinak „Jan N.“ */
export const rosterName = (p: { firstName: string; lastName?: string | null; shownAs?: string | null }) => p.shownAs || shortName(p)

/** Lidé, kteří nejsou jmenovaní už v textu buňky („St: Dan Ml: Eva“) – ať tam není každý dvakrát. */
export function peopleNotInText<T extends { firstName: string; nickname?: string | null }>(people: T[], text: string | null): T[] {
  if (!text) return people
  const inText = ` ${words(text).join(' ')} `
  return people.filter((p) => ![p.firstName.split(' ')[0], ...nicknames(p)].some((n) => inText.includes(` ${words(n).join(' ')} `)))
}

/** Celá buňka rozpisu jako text: lidé a co je připsané; u kapely ze střídání „Vedoucí (kapela)“. */
export function cellAsText<T extends { firstName: string; lastName?: string | null; nickname?: string | null; shownAs?: string | null }>(
  cell: { people: T[]; text: string | null; bandId?: string | null },
  nameOf: (person: T) => string = rosterName,
): string {
  if (cell.bandId) return withBand(cell.people.map(nameOf), cell.text ?? '')
  return [...peopleNotInText(cell.people, cell.text).map(nameOf), cell.text].filter(Boolean).join(', ')
}

const locale = () => (currentLanguage() === 'en' ? 'en-GB' : 'cs-CZ')

const toDate = (iso: string) => {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number)
  return new Date(y, m - 1, d)
}

/** "2026-10-12" → "12. 10. 2026" (bez posunu časové zóny). */
export function formatDate(value: string | null | undefined): string {
  if (!value) return '—'
  return new Intl.DateTimeFormat(locale(), { day: 'numeric', month: 'numeric', year: 'numeric' }).format(toDate(value))
}

/** "2026-12-20" → "20. 12." */
export const formatDayMonth = (iso: string) => new Intl.DateTimeFormat(locale(), { day: 'numeric', month: 'numeric' }).format(toDate(iso))

/** "2026-12-20" → "neděle 20. prosince" */
export const formatLongDate = (iso: string) =>
  new Intl.DateTimeFormat(locale(), { weekday: 'long', day: 'numeric', month: 'long' }).format(toDate(iso))

/** "2026-12-20" → "ne" */
export const formatWeekday = (iso: string) => new Intl.DateTimeFormat(locale(), { weekday: 'short' }).format(toDate(iso))

export const formatMonth = (iso: string) => new Intl.DateTimeFormat(locale(), { month: 'long', year: 'numeric' }).format(toDate(iso))

export const formatDateTime = (value: string) => new Intl.DateTimeFormat(locale(), { dateStyle: 'short', timeStyle: 'short' }).format(new Date(value))

/** Dnešek jako "YYYY-MM-DD" v místním čase. */
export function todayIso(): string {
  const now = new Date()
  return new Date(now.getTime() - now.getTimezoneOffset() * 60_000).toISOString().slice(0, 10)
}

export function addDaysIso(iso: string, days: number): string {
  const [y, m, d] = iso.split('-').map(Number)
  const date = new Date(Date.UTC(y, m - 1, d + days))
  return date.toISOString().slice(0, 10)
}

/** Kolik dní zbývá do data (0 = dnes). */
export function daysUntil(iso: string): number {
  return Math.round((toDate(iso).getTime() - toDate(todayIso()).getTime()) / 86_400_000)
}

/** „dnes“ / „zítra“ / „za 5 dní“ / „před 3 dny“. */
export function relativeDay(iso: string): string {
  const diff = daysUntil(iso)
  return new Intl.RelativeTimeFormat(locale(), { numeric: 'auto' }).format(diff, 'day')
}
