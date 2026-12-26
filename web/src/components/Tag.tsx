import { X } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { paletteFor } from '../lib/palette'
import { cx } from './ui'

/** Barevný štítek služby nebo vedení (vedoucí kapely, vítač…). */
export function Tag({ name, color, onRemove }: { name: string; color: string; onRemove?: () => void }) {
  const { t } = useTranslation()
  return (
    <span className={cx('inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap', paletteFor(color).chip)}>
      {name}
      {onRemove && (
        <button type="button" onClick={onRemove} className="-mr-1 rounded-full p-0.5 opacity-60 hover:bg-white/60 hover:opacity-100" aria-label={t('people.removeLink')}>
          <X size={12} />
        </button>
      )}
    </span>
  )
}
