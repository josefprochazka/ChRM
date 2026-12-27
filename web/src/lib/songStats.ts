export type SongSort = 'count' | 'last' | 'alpha'
export type SortDirection = 'asc' | 'desc'

export interface SongStat {
  name: string
  count: number
  /** Den posledního zpívání (RRRR-MM-DD), prázdné = ještě nikdy. */
  last: string
}

/** Čím se začíná, když si člověk vybere řazení: nejvíc zpívané, nejnovější, od A. */
export const defaultDirection: Record<SongSort, SortDirection> = { count: 'desc', last: 'desc', alpha: 'asc' }

/** Seřadí statistiku písní. Při řazení podle data jsou nikdy nezpívané vždy na konci, shody jdou podle abecedy. */
export function sortSongStats<T>(rows: T[], stat: (row: T) => SongStat, sort: SongSort, direction: SortDirection): T[] {
  const sign = direction === 'asc' ? 1 : -1
  return [...rows].sort((x, y) => {
    const [a, b] = [stat(x), stat(y)]
    const byName = a.name.localeCompare(b.name, 'cs')
    if (sort === 'alpha') return sign * byName
    if (sort === 'count') return sign * (a.count - b.count) || byName
    if (!a.last || !b.last) return Number(!a.last) - Number(!b.last) || byName
    return sign * a.last.localeCompare(b.last) || byName
  })
}
