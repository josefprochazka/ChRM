import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'

export function NotFound() {
  const { t } = useTranslation()
  return (
    <div className="py-16 text-center">
      <p className="text-5xl font-bold text-slate-200">404</p>
      <p className="mt-2 text-slate-600">{t('common.notFound')}</p>
      <Link to="/" className="mt-4 inline-block text-sm text-indigo-700 hover:underline">
        {t('join.home')}
      </Link>
    </div>
  )
}
