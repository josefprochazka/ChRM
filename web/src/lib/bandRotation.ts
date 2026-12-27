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
