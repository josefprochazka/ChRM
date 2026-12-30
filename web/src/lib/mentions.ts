import type { PersonRef } from '../api/types'
import { fullName } from './names.ts'

/** Rozepsané označení před kurzorem: „Ahoj @jan n|“ → „jan n“. Zavináč uvnitř e-mailu se nepočítá. */
export const mentionQuery = (beforeCaret: string): string | null => /(?:^|\s)@([^@\n]{0,40})$/.exec(beforeCaret)?.[1] ?? null

const plain = (text: string) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase()

/** Komu rozepsané jméno odpovídá: začátek jména, příjmení nebo přezdívky, bez ohledu na háčky. */
export function matchPeople<T extends PersonRef>(people: T[], query: string): T[] {
  const term = plain(query)
  return people.filter((p) => [fullName(p), `${p.firstName} ${p.lastName}`, p.lastName].some((name) => plain(name).startsWith(term)))
}

/** „@Jan Novák“ → „@[id]“, ať označení platí i po změně jména. `picked` rozhodne mezi lidmi se stejným jménem. */
export function toTokens(text: string, people: PersonRef[], picked: Record<string, string> = {}): string {
  // Delší jména napřed, ať „@Jana“ nevezme „@Jan“.
  const names = [...new Set(people.map(fullName))].filter(Boolean).sort((a, b) => b.length - a.length)
  return names.reduce((result, name) => {
    const id = picked[name] ?? people.find((p) => fullName(p) === name)!.id
    const escaped = name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
    return result.replace(new RegExp(`(^|[^\\p{L}\\p{N}])@${escaped}(?![\\p{L}\\p{N}])`, 'gu'), (_, before: string) => `${before}@[${id}]`)
  }, text)
}

export interface BodyPart {
  text: string
  /** Vyplněné = označený člověk. */
  personId?: string
}

/** Text zprávy na díly, označení s aktuálním jménem. Koho už server nezná, je „@?“. */
export const splitMentions = (body: string, mentions: PersonRef[]): BodyPart[] =>
  body.split(/(@\[[0-9a-f-]{36}\])/i).filter(Boolean).map((part) => {
    const id = /^@\[([0-9a-f-]{36})\]$/i.exec(part)?.[1].toLowerCase()
    if (!id) return { text: part }
    const person = mentions.find((p) => p.id.toLowerCase() === id)
    return { text: `@${person ? fullName(person) : '?'}`, personId: id }
  })
