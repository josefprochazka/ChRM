/**
 * Pohled správce očima jiného člověka (jen čtení). Lístek od serveru platí jen v téhle záložce prohlížeče.
 * Začátek i konec načte appku znovu – tak v paměti nikdy nezůstanou data toho druhého.
 */
interface ViewAs {
  ticket: string
  name: string
}

const storageKey = 'chrm.viewAs'

function load(): ViewAs | null {
  try {
    return JSON.parse(sessionStorage.getItem(storageKey) ?? 'null') as ViewAs | null
  } catch {
    return null
  }
}

/** Na koho se správce dívá; null = appka běží normálně. */
export const viewAs = load()

export function startViewAs(value: ViewAs): void {
  sessionStorage.setItem(storageKey, JSON.stringify(value))
  location.assign('/')
}

export function stopViewAs(): void {
  sessionStorage.removeItem(storageKey)
  location.assign('/admin/signed-in')
}
