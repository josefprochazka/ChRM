import { Info } from 'lucide-react'

/** Malé „i“ s vysvětlením – ukáže se po najetí myší i po klepnutí na mobilu. */
export function Hint({ text }: { text: string }) {
  return (
    <span tabIndex={0} className="group/hint relative inline-flex cursor-help align-middle outline-none" aria-label={text}>
      <Info size={15} className="text-slate-400 group-hover/hint:text-indigo-600 group-focus/hint:text-indigo-600" />
      <span
        role="tooltip"
        className="pointer-events-none absolute top-full left-1/2 z-30 mt-1.5 hidden w-56 -translate-x-1/2 rounded-lg bg-slate-900 px-3 py-2 text-left text-xs leading-snug font-normal whitespace-normal text-white shadow-lg group-hover/hint:block group-focus/hint:block"
      >
        {text}
      </span>
    </span>
  )
}
