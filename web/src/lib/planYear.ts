/** Rok čtecího plánu pro daný den. Plán má celé týdny (ISO 8601), proto 1. 1. 2027 patří ještě do plánu 2026. */
export function planYearOf(today: string): number {
  const date = new Date(`${today}T00:00:00Z`)
  // Týden patří do roku, ve kterém má čtvrtek.
  date.setUTCDate(date.getUTCDate() + 3 - ((date.getUTCDay() + 6) % 7))
  return date.getUTCFullYear()
}

/** Roky v nabídce: uprostřed ten, který je v kalendáři (koncem prosince už plán příštího roku). */
export function yearChoices(today: string): number[] {
  const middle = Math.max(Number(today.slice(0, 4)), planYearOf(today))
  return [middle - 1, middle, middle + 1]
}

/** Vybraný rok platí, dokud nezačne plán na další rok – pak se zase ukáže aktuální. */
export const storeYear = (today: string, year: number) => `${planYearOf(today)}:${year}`

export function storedYear(stored: string | null, today: string): number | null {
  const [since, year] = (stored ?? '').split(':').map(Number)
  return since === planYearOf(today) && yearChoices(today).includes(year) ? year : null
}
