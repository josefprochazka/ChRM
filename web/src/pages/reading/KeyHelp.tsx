import { KeyRound } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'

/** Jak komentáře zprovoznit – zdarma s klíčem Gemini, nebo s placeným klíčem. */
export function KeyHelp({ inSettings }: { inSettings?: boolean }) {
  const { t } = useTranslation()
  return (
    <div className="space-y-3 rounded-xl bg-amber-50 p-4 text-sm text-amber-950">
      <p className="font-semibold">{t('bible.keyTitle')}</p>
      <div>
        <p className="font-medium">{t('bible.keyFree')}</p>
        <ol className="list-decimal space-y-0.5 pl-5">
          <li>
            {t('bible.keyStep1')}{' '}
            <a href="https://aistudio.google.com/apikey" target="_blank" rel="noreferrer noopener" className="font-medium text-indigo-700 underline">
              aistudio.google.com/apikey
            </a>
          </li>
          <li>{t('bible.keyStep2')}</li>
          <li>{t('bible.keyStep3')}</li>
        </ol>
        <p className="mt-1 text-xs">{t('bible.keyFreeNote')}</p>
      </div>
      <div>
        <p className="font-medium">{t('bible.keyPaid')}</p>
        <p>{t('bible.keyPaidText')}</p>
      </div>
      <p>{t('bible.keyAdvice')}</p>
      {!inSettings && (
        <Link to="/settings" className="inline-flex min-h-10 items-center gap-2 rounded-lg bg-indigo-600 px-4 font-medium text-white hover:bg-indigo-700">
          <KeyRound size={16} /> {t('bible.keyAdd')}
        </Link>
      )}
    </div>
  )
}
