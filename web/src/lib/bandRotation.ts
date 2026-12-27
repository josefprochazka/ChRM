/** Neděle po daném dni (ten den sám se nepočítá), jako RRRR-MM-DD. */
export function nextSundays(after: string, count: number): string[] {
  const day = new Date(`${after}T12:00:00Z`)
  day.setUTCDate(day.getUTCDate() + (7 - day.getUTCDay()))
  return Array.from({ length: count }, () => {
    const iso = day.toISOString().slice(0, 10)
    day.setUTCDate(day.getUTCDate() + 7)
    return iso
  })
}

/** Náhled střídání: kapely dokola podle pořadí. Server počítá stejně (BandPlan). */
export const previewRotation = <T>(start: string, order: T[], count: number): { date: string; band: T }[] => {
  const dayBefore = new Date(`${start}T12:00:00Z`)
  dayBefore.setUTCDate(dayBefore.getUTCDate() - 1)
  return order.length === 0 ? [] : nextSundays(dayBefore.toISOString().slice(0, 10), count).map((date, i) => ({ date, band: order[i % order.length] }))
}

/** Kapela ze střídání: vedoucí a za nimi v závorce kapela. Bez vedoucího jen název. */
export const withBand = (leaders: string[], band: string) => (leaders.length > 0 ? `${leaders.join(', ')} (${band})` : band)

interface KnownBand {
  id: string
  name: string
  members: { personId: string; firstName: string; nickname?: string | null; isLeader: boolean }[]
}

const words = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .split(/[^a-z0-9]+/)
    .filter(Boolean)

/** Která kapela je v buňce zapsaná: podle vedoucího, názvu, nebo jmen v textu (i domáckých: „Naty“ = Natálie). Nejisté = null. */
export function bandInCell(cell: { text: string | null; people: { id: string }[]; bandId?: string | null }, bands: KnownBand[]): string | null {
  if (cell.bandId) return cell.bandId
  const ids = new Set(cell.people.map((p) => p.id))
  const text = words(cell.text ?? '')
  const score = (band: KnownBand) => {
    if (band.members.some((m) => m.isLeader && ids.has(m.personId))) return 100
    if (text.length > 0 && words(band.name).join(' ') === text.join(' ')) return 100
    return band.members.filter((m) => {
      const names = words(`${m.firstName.split(' ')[0]} ${m.nickname ?? ''}`)
      return ids.has(m.personId) || names.some((n) => text.some((w) => w === n || (w.length > 2 && n.slice(0, 3) === w.slice(0, 3))))
    }).length
  }
  const ranked = bands.map((band) => ({ id: band.id, score: score(band) })).sort((a, b) => b.score - a.score)
  return ranked[0]?.score > 0 && ranked[0].score !== ranked[1]?.score ? ranked[0].id : null
}

/** Návrh pořadí: první je kapela, která hrála nejdéle zpátky; kdo ještě nehrál, jde na konec. */
export function suggestOrder(played: (string | null)[], bands: { id: string }[]): string[] {
  const last = (id: string) => played.lastIndexOf(id)
  return [...bands.filter((b) => last(b.id) >= 0).sort((a, b) => last(a.id) - last(b.id)), ...bands.filter((b) => last(b.id) < 0)].map((b) => b.id)
}
