const key = 'chrm.guide.seen'

export const guideSeen = () => localStorage.getItem(key) === '1'
export const markGuideSeen = () => localStorage.setItem(key, '1')

/** Výchozí práva rolí – pro návod otevřený z e-mailu ještě před přihlášením. */
export const defaultRoleGuide: Record<'Neclen' | 'Clen' | 'Sluzba' | 'Hudebnik', string[]> = {
  Neclen: [],
  Clen: ['schedule.read', 'songs.read', 'teams.read'],
  Sluzba: ['schedule.read'],
  Hudebnik: ['schedule.read', 'songs.read', 'songs.edit', 'bands.read', 'teams.read'],
}

/** Oprávnění, která v návodu stojí za řeč, v pořadí, jak se ukážou. „Upravovat“ nahradí „vidět“. */
const shown: { key: string; hides?: string }[] = [
  { key: 'schedule.edit', hides: 'schedule.read' },
  { key: 'schedule.read' },
  { key: 'songs.edit', hides: 'songs.read' },
  { key: 'songs.read' },
  { key: 'bands.read' },
  { key: 'people.directory' },
  { key: 'teams.read' },
  { key: 'groups.read' },
  { key: 'groups.lead' },
]

export function guideItems(permissions: string[]): string[] {
  const has = new Set(permissions)
  const hidden = new Set(shown.filter((s) => has.has(s.key)).map((s) => s.hides))
  return shown.filter((s) => has.has(s.key) && !hidden.has(s.key)).map((s) => s.key)
}
