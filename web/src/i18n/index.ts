import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import { cs } from './cs'
import { en } from './en'

// Ukázka: react-i18next – slovníky CZ/EN, jazyk si pamatuje prohlížeč i účet. Server dostává
// jazyk v hlavičce Accept-Language, takže i chybové hlášky z API jsou ve stejném jazyce.

export type Language = 'cs' | 'en'
const storageKey = 'chrm.lang'

function initialLanguage(): Language {
  const stored = localStorage.getItem(storageKey)
  if (stored === 'cs' || stored === 'en') return stored
  return navigator.language.toLowerCase().startsWith('cs') || navigator.language.toLowerCase().startsWith('sk') ? 'cs' : 'en'
}

void i18n.use(initReactI18next).init({
  resources: { cs: { translation: cs }, en: { translation: en } },
  lng: initialLanguage(),
  fallbackLng: 'cs',
  interpolation: { escapeValue: false },
  returnNull: false,
})

document.documentElement.lang = i18n.language

export function currentLanguage(): Language {
  return i18n.language === 'en' ? 'en' : 'cs'
}

export async function setLanguage(language: Language): Promise<void> {
  localStorage.setItem(storageKey, language)
  document.documentElement.lang = language
  await i18n.changeLanguage(language)
}

/** Pro místa mimo React komponenty (validace, formátování). */
export const t = (key: string, options?: Record<string, unknown>) => String(i18n.t(key, (options ?? {}) as never))

export default i18n
