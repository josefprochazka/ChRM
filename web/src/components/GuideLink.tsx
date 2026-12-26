import { ArrowRight, Compass } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { guideSeen } from '../lib/guide'

/** Nabídka návodu: kdo ho ještě neotevřel, má ji velkou a barevnou, pak zůstane jen malý odkaz. */
export function GuideLink({ onlyNew }: { onlyNew?: boolean }) {
  const { t } = useTranslation()
  if (guideSeen()) {
    return onlyNew ? null : (
      <p className="text-center">
        <Link to="/navod" className="inline-flex items-center gap-1.5 text-sm font-medium text-indigo-700 hover:underline">
          <Compass size={16} /> {t('guide.link')}
        </Link>
      </p>
    )
  }
  return (
    <Link to="/navod" className="group flex items-center gap-4 rounded-3xl bg-gradient-to-r from-amber-400 via-orange-400 to-rose-400 p-4 text-white shadow-md transition hover:-translate-y-0.5 hover:shadow-lg">
      <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl bg-white/25">
        <Compass size={26} />
      </span>
      <span className="min-w-0 flex-1">
        <span className="block text-lg font-bold">{t('guide.offerTitle')}</span>
        <span className="block text-sm text-white/95">{t('guide.offerText')}</span>
      </span>
      <ArrowRight size={20} className="shrink-0 transition group-hover:translate-x-0.5" />
    </Link>
  )
}
