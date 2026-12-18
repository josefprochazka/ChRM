// Barvy sloupců rozpisu (stejné klíče jako ScheduleColumn.Colors na serveru).
// Třídy jsou vypsané celé, aby je Tailwind našel při buildu.

export interface ColumnPalette {
  header: string
  cell: string
  chip: string
  dot: string
}

export const palette: Record<string, ColumnPalette> = {
  rose: { header: 'bg-rose-100 text-rose-900', cell: 'bg-rose-50/60', chip: 'bg-rose-100 text-rose-900', dot: 'bg-rose-400' },
  orange: { header: 'bg-orange-100 text-orange-900', cell: 'bg-orange-50/60', chip: 'bg-orange-100 text-orange-900', dot: 'bg-orange-400' },
  amber: { header: 'bg-amber-100 text-amber-900', cell: 'bg-amber-50/60', chip: 'bg-amber-100 text-amber-900', dot: 'bg-amber-400' },
  lime: { header: 'bg-lime-100 text-lime-900', cell: 'bg-lime-50/60', chip: 'bg-lime-100 text-lime-900', dot: 'bg-lime-500' },
  emerald: { header: 'bg-emerald-100 text-emerald-900', cell: 'bg-emerald-50/60', chip: 'bg-emerald-100 text-emerald-900', dot: 'bg-emerald-500' },
  teal: { header: 'bg-teal-100 text-teal-900', cell: 'bg-teal-50/60', chip: 'bg-teal-100 text-teal-900', dot: 'bg-teal-500' },
  sky: { header: 'bg-sky-100 text-sky-900', cell: 'bg-sky-50/60', chip: 'bg-sky-100 text-sky-900', dot: 'bg-sky-400' },
  indigo: { header: 'bg-indigo-100 text-indigo-900', cell: 'bg-indigo-50/60', chip: 'bg-indigo-100 text-indigo-900', dot: 'bg-indigo-500' },
  violet: { header: 'bg-violet-100 text-violet-900', cell: 'bg-violet-50/60', chip: 'bg-violet-100 text-violet-900', dot: 'bg-violet-500' },
  pink: { header: 'bg-pink-100 text-pink-900', cell: 'bg-pink-50/60', chip: 'bg-pink-100 text-pink-900', dot: 'bg-pink-400' },
  slate: { header: 'bg-slate-200 text-slate-800', cell: 'bg-slate-50', chip: 'bg-slate-200 text-slate-800', dot: 'bg-slate-500' },
}

export const colorKeys = Object.keys(palette)

export const paletteFor = (color: string): ColumnPalette => palette[color] ?? palette.slate
