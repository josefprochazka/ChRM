import { useMemo, useState } from 'react'
import { useBands, useSchedule } from '../api/hooks'
import type { Band } from '../api/types'
import { bandInCell, previewRotation, suggestOrder, withBand } from './bandRotation'
import { addDaysIso, cellAsText, rosterName } from './labels'

export interface BandPlanning {
  start: string
  order: string[]
  setOrder: (order: string[]) => void
  bands: Band[]
  /** Kdo hrál poslední neděle před začátkem, nejnovější první. */
  history: { date: string; label: string }[]
  /** Vedoucí a kapela, která podle rozdělaného pořadí vychází na daný den. */
  bandOn: (date: string) => string | null
  isLoading: boolean
  error: unknown
}

const historyWeeks = 12
const noBands: Band[] = []

/** Rozdělané plánování kapel od dané neděle; null = neplánuje se. Do potvrzení je jen v prohlížeči. */
export function useBandPlanning(start: string | null): BandPlanning | null {
  const bandsQuery = useBands(!!start)
  const past = useSchedule(start ? addDaysIso(start, -7 * historyWeeks) : undefined, start ? addDaysIso(start, -1) : undefined)
  // Vlastní pořadí platí jen pro neděli, u které vzniklo.
  const [own, setOwn] = useState<{ start: string; order: string[] } | null>(null)
  const bands = bandsQuery.data ?? noBands

  const played = useMemo(() => {
    const data = past.data
    if (!data || !start) return []
    return data.days
      .filter((d) => d.date < start)
      .flatMap((d) => {
        const cell = d.cells.find((c) => c.columnId === data.bandColumnId)
        return cell && (cell.text || cell.people.length) ? [{ date: d.date, cell }] : []
      })
  }, [past.data, start])
  const suggested = useMemo(() => suggestOrder(played.map((d) => bandInCell(d.cell, bands)), bands), [played, bands])
  const order = own && own.start === start ? own.order : suggested
  const plan = useMemo(() => new Map(start ? previewRotation(start, order, 60).map((x) => [x.date, x.band]) : []), [start, order])

  if (!start) return null
  return {
    start,
    order,
    setOrder: (next) => setOwn({ start, order: next }),
    bands,
    history: played
      .slice(-6)
      .reverse()
      .map(({ date, cell }) => ({ date, label: cellAsText(cell) })),
    bandOn: (date) => {
      const band = bands.find((b) => b.id === plan.get(date))
      return band ? withBand(band.members.filter((m) => m.isLeader).map(rosterName), band.name) : null
    },
    isLoading: bandsQuery.isLoading || past.isFetching,
    error: bandsQuery.error ?? past.error,
  }
}
