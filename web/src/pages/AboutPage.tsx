import { useTranslation } from 'react-i18next'
import { Card, PageHeader } from '../components/ui'

/** Kdo appku udělal. Schválně nenápadné, vede sem jen malý odkaz pod menu. */
export function AboutPage() {
  const { t } = useTranslation()
  return (
    <div className="mx-auto max-w-xl">
      <PageHeader title={t('about.title')} />
      <Card>
        <div className="space-y-3 text-slate-700">
          <p>{t('about.what')}</p>
          <p>{t('about.author')}</p>
          <p>{t('about.thanks')}</p>
        </div>
      </Card>
    </div>
  )
}
