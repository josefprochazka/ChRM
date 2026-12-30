import type { Unread } from '../api/types'

/** Počet nepřečtených zpráv, se zavináčem, když některá označuje mě. */
export function UnreadBadge({ unread }: { unread: Unread | undefined }) {
  if (!unread?.count) return null
  return (
    <span className="rounded-full bg-rose-500 px-1.5 py-0.5 text-[10px] font-bold text-white">
      {unread.mentions > 0 && '@ '}
      {unread.count > 99 ? '99+' : unread.count}
    </span>
  )
}
