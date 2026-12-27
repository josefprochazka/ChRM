import type { BuiltInRole } from '../api/types'

interface RoleInfo {
  role: BuiltInRole
  /** Kód štítku, ze kterého role plyne; bez něj je uložená u osoby nebo plyne sama. */
  tag?: string
}

/**
 * JEDINÝ seznam vestavěných rolí ve webu, v pořadí, v jakém se všude ukazují (protějšek Roles.cs na serveru).
 * Pozvánka, Lidé a přístupy, Kdo je kdo i Moje role berou odsud. Nová role se přidá sem, do typu BuiltInRole
 * a do textů `roles` a `admin.roleHint`; na zapomenuté místo upozorní tests/roles.test.ts.
 * Vlastní role kostela a štítky jsou v databázi a chodí ze serveru.
 */
export const builtInRoles: RoleInfo[] = [
  { role: 'Neclen' },
  { role: 'Clen' },
  { role: 'Hudebnik', tag: 'hudebnik' },
  { role: 'VedouciKapely', tag: 'vedouci-kapely' },
  { role: 'Sluzba' },
  { role: 'Starsi', tag: 'starsi' },
  { role: 'Vikar', tag: 'vikar' },
  { role: 'Admin' },
]

/** Role, která plyne ze štítku s tímhle kódem. */
export const roleOfTag = (code: string) => builtInRoles.find((r) => r.tag === code)?.role

/** Dává štítek roli? Pak patří mezi role, ne mezi štítky. */
export const tagGivesRole = (tag: { kind: string; code: string }) => tag.kind === 'Role' || !!roleOfTag(tag.code)

/**
 * Štítek, který člověk dostane sám s rolí (Vedoucí kapely, Starší, Vikář, vlastní role) – ručně se mezi službami nenabízí.
 * Hudebník je zároveň služba, ten se přidat dá.
 */
export const tagComesFromRole = (tag: { kind: string; code: string }) => tag.kind !== 'Service' && tagGivesRole(tag)

/** Kdo vidí a mění štítek „Nehrát“ u písní (stejně jako SongBan na serveru). */
export const songBanRoles: BuiltInRole[] = ['Hudebnik', 'Starsi', 'Vikar', 'Admin']
