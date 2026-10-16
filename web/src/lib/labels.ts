import type { DayOfWeek, ImportRowStatus, MembershipStatus, Role } from '../api/types'

export const membershipLabel: Record<MembershipStatus, string> = { Member: 'Člen', NonMember: 'Nečlen' }

export const roleLabel: Record<Role, string> = { Admin: 'Admin', Vedouci: 'Vedoucí', Clen: 'Člen' }

export const dayLabel: Record<DayOfWeek, string> = {
  Monday: 'pondělí',
  Tuesday: 'úterý',
  Wednesday: 'středa',
  Thursday: 'čtvrtek',
  Friday: 'pátek',
  Saturday: 'sobota',
  Sunday: 'neděle',
}

export const days = Object.keys(dayLabel) as DayOfWeek[]

export const importStatusLabel: Record<ImportRowStatus, string> = {
  Create: 'Vytvoří se',
  Update: 'Doplní se',
  Unchanged: 'Beze změny',
  PossibleDuplicate: 'Možná duplicita',
  DuplicateInFile: 'Duplicita v souboru',
  Invalid: 'Chyba',
}

export const auditActionLabel: Record<string, string> = {
  AccessGranted: 'Udělen přístup',
  AccessRevoked: 'Odebrán přístup',
  RoleAdded: 'Přidána role',
  RoleRemoved: 'Odebrána role',
  PersonArchived: 'Člověk odebrán',
  PersonRestored: 'Člověk obnoven',
  ServiceAssigned: 'Přidělena služba',
  ServiceRemoved: 'Odebrána služba',
  ServiceTypeCreated: 'Nová služba v číselníku',
  ServiceTypeChanged: 'Změna služby v číselníku',
  PeopleImported: 'Import lidí',
  InvitationSent: 'Odeslána pozvánka',
  BootstrapAdminCreated: 'Založen první admin',
}

export const sectionLabel: Record<string, string> = { music: 'Hudební sekce' }

export const fullName = (p: { firstName: string; lastName: string }) => `${p.firstName} ${p.lastName}`

const dateFormat = new Intl.DateTimeFormat('cs-CZ', { day: 'numeric', month: 'numeric', year: 'numeric' })
const dateTimeFormat = new Intl.DateTimeFormat('cs-CZ', { dateStyle: 'short', timeStyle: 'short' })

/** "2026-10-12" → "12. 10. 2026" (bez posunu časové zóny). */
export function formatDate(value: string | null | undefined): string {
  if (!value) return '—'
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  return dateFormat.format(new Date(y, m - 1, d))
}

export const formatDateTime = (value: string) => dateTimeFormat.format(new Date(value))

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

/** Pondělí týdne (stejně jako AttendanceRecord.WeekStartOf na serveru). */
export function weekStartIso(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number)
  const day = new Date(Date.UTC(y, m - 1, d)).getUTCDay()
  return addDaysIso(iso, -((day + 6) % 7))
}
