import { Eye, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { stopViewAs, viewAs } from '../lib/viewAs'

/** Rámeček kolem celé appky a pruh dole: ať správce nikdy nezapomene, že se dívá očima někoho jiného. */
export function ViewAsBanner() {
  const { t } = useTranslation()
  if (!viewAs) return null
  return (
    <div className="pointer-events-none fixed inset-0 z-[60] border-4 border-amber-400 print:hidden">
      <div className="absolute inset-x-2 bottom-[calc(4rem+env(safe-area-inset-bottom))] flex justify-center lg:bottom-4">
        <div className="pointer-events-auto flex max-w-full items-center gap-3 rounded-2xl bg-amber-400 py-2 pr-2 pl-4 text-amber-950 shadow-xl">
          <Eye size={20} className="shrink-0" />
          <span className="min-w-0 text-sm leading-tight">
            <span className="block truncate font-semibold">{t('viewAs.title', { name: viewAs.name })}</span>
            <span className="block text-xs">{t('viewAs.readOnly')}</span>
          </span>
          <button type="button" onClick={stopViewAs} className="flex min-h-10 shrink-0 items-center gap-1 rounded-xl bg-amber-950 px-3 text-sm font-semibold text-white hover:bg-black">
            <X size={16} /> {t('viewAs.stop')}
          </button>
        </div>
      </div>
    </div>
  )
}
