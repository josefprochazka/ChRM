import { Check, Hand } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import type { ChurchMe } from '../api/types'
import { roleLabel } from '../lib/labels'
import { tagGivesRole } from '../lib/roles'
import { Button, Card } from './ui'

/** „Máš tu všechno, co děláš?“ – kdo má jen část rolí, jinak nepozná, že něco nevidí. Po „Sedí“ se v tomhle zařízení už neukáže. */
export function RoleCheckCard({ church }: { church: ChurchMe }) {
  const { t } = useTranslation()
  const key = `chrm.roles.checked.${church.personId}`
  const [checked, setChecked] = useState(() => localStorage.getItem(key) === '1')
  if (checked) return null

  const services = church.tags.filter((tag) => !tagGivesRole(tag)).map((tag) => tag.name)
  // „Služebník“ plyne ze služby, takže vedle ní nic nového neříká.
  const roles = church.roles
    .filter((role) => role !== 'Neclen' && !(role === 'Sluzba' && church.tags.length > 0))
    .map((role) => church.tags.find((tag) => tag.code === role)?.name ?? roleLabel[role])
  const mine = [...roles, ...services]

  return (
    <Card title={t('ask.checkTitle')}>
      {mine.length === 0 ? (
        <p className="text-sm text-slate-600">{t('ask.checkNone')}</p>
      ) : (
        <ul className="flex flex-wrap gap-2">
          {mine.map((name) => (
            <li key={name} className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-3 py-1.5 text-sm font-medium text-emerald-800">
              <Check size={15} /> {name}
            </li>
          ))}
        </ul>
      )}
      <p className="mt-3 text-sm text-slate-600">{t('ask.checkText')}</p>
      <div className="mt-4 flex flex-wrap gap-2">
        <Button
          variant="secondary"
          onClick={() => {
            localStorage.setItem(key, '1')
            setChecked(true)
          }}
        >
          <Check size={16} /> {t('ask.checkOk')}
        </Button>
        <Link to="/ask" className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700">
          <Hand size={16} /> {t('ask.checkMissing')}
        </Link>
      </div>
    </Card>
  )
}
