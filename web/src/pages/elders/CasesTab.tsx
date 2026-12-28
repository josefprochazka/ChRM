import { Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../../api/client'
import { elderKeys, useElderCases } from '../../api/elders'
import { useApiMutation } from '../../api/hooks'
import type { ElderCase, ElderCaseKind, ElderWho } from '../../api/types'
import { AutoText } from '../../components/AutoText'
import { WhoPicker } from '../../components/WhoPicker'
import { Card, Empty, ErrorMessage, Select, Spinner, cx } from '../../components/ui'
import { isNobody, nobody } from '../../lib/elders'

type CasePatch = Partial<Omit<ElderCase, 'id'>>
type WhoField = 'responsible' | 'step1' | 'step2' | 'step3'

const kinds: { kind: ElderCaseKind; who: WhoField[]; grid: string }[] = [
  { kind: 'Question', who: ['step1', 'step2', 'step3'], grid: 'lg:grid-cols-[minmax(9rem,1.2fr)_repeat(3,minmax(6rem,0.8fr))_minmax(9rem,2fr)_9rem]' },
  { kind: 'Newcomer', who: ['responsible'], grid: 'lg:grid-cols-[minmax(9rem,1.2fr)_minmax(7rem,1fr)_minmax(9rem,2fr)_9rem]' },
  { kind: 'Lost', who: [], grid: 'lg:grid-cols-[minmax(9rem,1fr)_minmax(9rem,2fr)_9rem]' },
]

/** O kom se mluví a kdo se mu věnuje: Otazníky (po stupních), Noví lidé, Ztracení. */
export function CasesTab() {
  const { t } = useTranslation()
  const cases = useElderCases()
  const patch = useApiMutation((v: { id: string; body: CasePatch }) => api.put(`/api/elders/cases/${v.id}`, v.body), [elderKeys.cases])
  const add = useApiMutation((v: { kind: ElderCaseKind; subject: ElderWho }) => api.post('/api/elders/cases', v), [elderKeys.cases])
  const remove = useApiMutation((id: string) => api.delete(`/api/elders/cases/${id}`), [elderKeys.cases])

  if (cases.isLoading) return <Spinner />
  return (
    <div className="space-y-5">
      <ErrorMessage error={patch.error ?? add.error ?? remove.error ?? cases.error} />
      {kinds.map(({ kind, who, grid }) => {
        const items = (cases.data ?? []).filter((c) => c.kind === kind)
        return (
          <Card key={kind} title={<>{t(`elders.kind.${kind}`)} <span className="font-normal text-slate-400">{items.length}</span></>} actions={<AddCase onAdd={(subject) => add.mutate({ kind, subject })} />}>
            {items.length === 0 ? (
              <Empty>{t('elders.noCases')}</Empty>
            ) : (
              <>
                <div className={cx('hidden gap-x-2 border-b border-slate-100 pb-1.5 text-xs font-medium text-slate-500 lg:grid', grid)}>
                  <span className="pl-2">{t('elders.subject')}</span>
                  {who.map((field) => <span key={field} className="pl-2">{t(`elders.${field}`)}</span>)}
                  <span className="pl-2">{t('elders.note')}</span>
                </div>
                <ul className="divide-y divide-slate-100">
                  {items.map((item) => (
                    <li key={item.id} className={cx('grid items-start gap-x-2 py-1.5', grid)}>
                      <WhoPicker value={item.subject} full label={t('elders.subject')} className="font-semibold" onChange={(subject) => !isNobody(subject) && patch.mutate({ id: item.id, body: { subject } })} />
                      {who.map((field) => (
                        <div key={field} className="flex items-center gap-1">
                          <span className="w-24 shrink-0 pl-2 text-xs text-slate-500 lg:hidden">{t(`elders.${field}`)}</span>
                          <WhoPicker value={item[field]} label={t(`elders.${field}`)} onChange={(value) => patch.mutate({ id: item.id, body: { [field]: value } })} />
                        </div>
                      ))}
                      <AutoText value={item.note} label={t('elders.note')} placeholder={t('elders.note')} onSave={(note) => patch.mutateAsync({ id: item.id, body: { note } })} />
                      <div className="flex items-center justify-end gap-1">
                        <Select
                          value={item.kind}
                          aria-label={t('elders.group')}
                          className="w-28! py-1! text-xs"
                          onChange={(e) => patch.mutate({ id: item.id, body: { kind: e.target.value as ElderCaseKind } })}
                        >
                          {kinds.map((k) => <option key={k.kind} value={k.kind}>{t(`elders.kind.${k.kind}`)}</option>)}
                        </Select>
                        <button
                          type="button"
                          title={t('elders.delete')}
                          aria-label={t('elders.delete')}
                          className="rounded-md p-1.5 text-rose-600 hover:bg-rose-50"
                          onClick={() => confirm(t('elders.deleteCaseConfirm')) && remove.mutate(item.id)}
                        >
                          <Trash2 size={15} />
                        </button>
                      </div>
                    </li>
                  ))}
                </ul>
              </>
            )}
          </Card>
        )
      })}
    </div>
  )
}

/** Přidání = rovnou výběr člověka; bez výběru nic nevznikne. */
function AddCase({ onAdd }: { onAdd: (subject: ElderWho) => void }) {
  const { t } = useTranslation()
  const [round, setRound] = useState(0)
  return (
    <WhoPicker
      key={round}
      value={nobody}
      label={t('elders.addPerson')}
      placeholder={t('elders.addPerson')}
      className="text-indigo-700!"
      onChange={(subject) => {
        onAdd(subject)
        setRound(round + 1)
      }}
    />
  )
}
