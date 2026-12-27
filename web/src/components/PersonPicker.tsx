import { useState } from 'react'
import { usePeople } from '../api/hooks'
import { nameWithNickname } from '../lib/labels'
import { Input } from './ui'

/** Vyhledání a výběr člověka (pro přidání do skupinky, přiřazení „kdo se věnuje“ apod.). */
export function PersonPicker({
  onSelect,
  excludeIds = [],
  onlyWithAccess = false,
  placeholder = 'Hledat jméno…',
}: {
  onSelect: (person: { id: string; firstName: string; lastName: string }) => void
  excludeIds?: string[]
  onlyWithAccess?: boolean
  placeholder?: string
}) {
  const [search, setSearch] = useState('')
  const people = usePeople({ search, pageSize: 8, hasAccess: onlyWithAccess ? true : undefined }, search.trim().length >= 2)
  const results = (people.data?.items ?? []).filter((p) => !excludeIds.includes(p.id))

  return (
    <div className="relative">
      <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder={placeholder} />
      {search.trim().length >= 2 && (
        <ul className="absolute z-10 mt-1 max-h-64 w-full overflow-auto rounded-lg border border-slate-200 bg-white shadow-lg">
          {results.length === 0 && <li className="px-3 py-2 text-sm text-slate-500">Nikdo nenalezen</li>}
          {results.map((person) => (
            <li key={person.id}>
              <button
                type="button"
                className="w-full px-3 py-2 text-left text-sm hover:bg-indigo-50"
                onClick={() => {
                  onSelect(person)
                  setSearch('')
                }}
              >
                {nameWithNickname(person)}
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
