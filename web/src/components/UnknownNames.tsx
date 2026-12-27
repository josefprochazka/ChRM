import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, useScheduleCandidates } from '../api/hooks'
import { fullName } from '../lib/labels'
import { ErrorMessage, Select } from './ui'

/** Jména ze sheetu, která appka nezná: správce vybere, kdo to je, a appka si to zapamatuje jako přezdívku. */
export function UnknownNames({ names, disabled, onAssigned }: { names: string[]; disabled: boolean; onAssigned: () => Promise<void> }) {
  const { t } = useTranslation()
  const candidates = useScheduleCandidates(names.length > 0)
  const assign = useApiMutation((v: { name: string; personId: string }) => api.post('/api/schedule/import/alias', v), [['people'], ['person'], ['schedule']])
  if (names.length === 0) return null

  return (
    <>
      <h3 className="mt-5 mb-1 text-sm font-semibold">{t('import.unknown')}</h3>
      <p className="mb-2 text-xs text-slate-500">{t('import.unknownHint')}</p>
      <ul className="grid gap-2 sm:grid-cols-2">
        {names.map((name) => (
          <li key={name} className="flex items-center gap-2 text-sm">
            <span className="w-24 shrink-0 truncate font-medium" title={name}>
              {name}
            </span>
            <Select
              value=""
              aria-label={`${t('import.whoIs')} ${name}`}
              disabled={disabled || assign.isPending}
              onChange={async (e) => {
                await assign.mutateAsync({ name, personId: e.target.value })
                await onAssigned()
              }}
            >
              <option value="">{t('import.keepText')}</option>
              {(candidates.data ?? []).map((p) => (
                <option key={p.id} value={p.id}>
                  {fullName(p)}
                </option>
              ))}
            </Select>
          </li>
        ))}
      </ul>
      <ErrorMessage error={assign.error} />
    </>
  )
}
