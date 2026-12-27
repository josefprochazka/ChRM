import { currentLanguage, t } from '../i18n'
import { stopViewAs, viewAs } from '../lib/viewAs'

// Tenký fetch wrapper: cookie autentizace (credentials: 'same-origin'), antiforgery hlavička
// pro změnové požadavky, jazyk v Accept-Language a chyby jako ProblemDetails (RFC 9457).

export interface ProblemDetails {
  type?: string
  status?: number
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? `Error ${status}`)
    this.status = status
    this.problem = problem
  }

  /** Validační chyby jako jeden text pro zobrazení. */
  get fieldErrors(): string[] {
    return Object.values(this.problem.errors ?? {}).flat()
  }
}

let csrfToken: string | null = null

/** Antiforgery token je svázaný s přihlášeným uživatelem → po přihlášení/odhlášení ho načteme znovu. */
export async function refreshCsrfToken(): Promise<void> {
  const response = await fetch('/api/auth/antiforgery', { credentials: 'same-origin' })
  csrfToken = response.ok ? ((await response.json()) as { token: string }).token : null
}

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'

async function request<T>(method: Method, url: string, body?: unknown): Promise<T> {
  // Pohled jako jiný člověk je jen pro čtení (server to hlídá taky).
  if (viewAs && method !== 'GET') throw new ApiError(403, { detail: t('viewAs.blocked') })
  if (method !== 'GET' && csrfToken === null) {
    await refreshCsrfToken()
  }

  const isForm = body instanceof FormData
  const headers: Record<string, string> = { Accept: 'application/json', 'Accept-Language': currentLanguage() }
  if (method !== 'GET' && csrfToken) headers['X-XSRF-TOKEN'] = csrfToken
  if (viewAs) headers['X-View-As'] = viewAs.ticket
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'

  const response = await fetch(url, {
    method,
    headers,
    credentials: 'same-origin',
    body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
  })

  if (!response.ok) {
    let problem: ProblemDetails = { status: response.status }
    try {
      problem = (await response.json()) as ProblemDetails
    } catch {
      // tělo není JSON (např. 401 bez obsahu)
    }
    if (viewAs && (problem.type === 'view-as-ended' || response.status === 401)) stopViewAs()
    throw new ApiError(response.status, problem)
  }

  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export const api = {
  get: <T>(url: string) => request<T>('GET', url),
  post: <T = void>(url: string, body?: unknown) => request<T>('POST', url, body ?? {}),
  put: <T = void>(url: string, body?: unknown) => request<T>('PUT', url, body ?? {}),
  delete: <T = void>(url: string) => request<T>('DELETE', url),
}

/** Sestaví query string, prázdné hodnoty vynechá. */
export function query(params: Record<string, string | number | boolean | null | undefined>): string {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null && value !== '') search.set(key, String(value))
  }
  const text = search.toString()
  return text ? `?${text}` : ''
}
