import type { ElderMeeting, ElderPerson, ElderWho } from '../api/types'

export const nobody: ElderWho = { everyone: false, personIds: [], text: null }

export const isNobody = (who: ElderWho) => !who.everyone && who.personIds.length === 0 && !who.text

export const sameWho = (a: ElderWho, b: ElderWho) =>
  a.everyone === b.everyone && (a.text ?? '') === (b.text ?? '') && a.personIds.join() === b.personIds.join()

/** „Petr, Jan V.“ / „Všichni“ / jen napsané jméno. Člověk, který v seznamu není, se nevypisuje. */
export function whoLabel(who: ElderWho, people: Map<string, ElderPerson>, everyone: string, nameOf: (person: ElderPerson) => string): string {
  if (who.everyone) return [everyone, who.text].filter(Boolean).join(', ')
  return [...who.personIds.flatMap((id) => people.get(id) ?? []).map(nameOf), who.text].filter(Boolean).join(', ')
}

/** 1200 → „20:00“ (po půlnoci zase od nuly). */
export function formatMinutes(minutes: number): string {
  const day = ((minutes % 1440) + 1440) % 1440
  return `${String(Math.floor(day / 60)).padStart(2, '0')}:${String(day % 60).padStart(2, '0')}`
}

/** „20:00“ → 1200; nesmysl → null. */
export function parseMinutes(time: string): number | null {
  const match = /^(\d{1,2}):(\d{2})$/.exec(time.trim())
  if (!match) return null
  const [hours, minutes] = [Number(match[1]), Number(match[2])]
  return hours < 24 && minutes < 60 ? hours * 60 + minutes : null
}

/** Kdy který bod začíná: začátek setkání + délky bodů před ním. Poslední číslo = předpokládaný konec. */
export function itemStarts(start: number, items: { minutes: number | null }[]): number[] {
  const starts = [start]
  for (const item of items) starts.push(starts[starts.length - 1] + (item.minutes ?? 0))
  return starts
}

/** Nejbližší setkání (dnes nebo později), další budoucí a proběhlá od nejnovějšího. */
export function splitMeetings(meetings: ElderMeeting[], today: string) {
  const upcoming = meetings.filter((m) => m.date >= today).sort((a, b) => a.date.localeCompare(b.date))
  return {
    current: upcoming[0] as ElderMeeting | undefined,
    later: upcoming.slice(1),
    past: meetings.filter((m) => m.date < today).sort((a, b) => b.date.localeCompare(a.date)),
  }
}

/** Úkoly člověka: jeho vlastní i ty, které mají všichni. */
export const isFor = (who: ElderWho, personId: string) => who.everyone || who.personIds.includes(personId)
