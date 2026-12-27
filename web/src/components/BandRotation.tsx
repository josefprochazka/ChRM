import { ArrowDown, ArrowLeftRight, ArrowUp, Plus, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, useBandRotation } from '../api/hooks'
import { formatDayMonth, formatLongDate } from '../lib/labels'
import type { BandPlanning } from '../lib/useBandPlanning'
import { Button, ErrorMessage, Modal, Spinner, cx } from './ui'

const rotationQueries = [['band-rotation'], ['schedule'], ['my-schedule']]

/**
 * Plánování kapel přímo pod rozpisem: pořadí je předvyplněné podle toho, kdo hrál naposledy, a budoucí neděle
 * se v rozpisu nad panelem hned bledě ukazují. Uloží se až po potvrzení.
 */
export function PlanPanel({ planning, onClose }: { planning: BandPlanning; onClose: () => void }) {
  const { t } = useTranslation()
  const { start, order, setOrder, bands, history, isLoading, error } = planning
  const save = useApiMutation(() => api.put('/api/bands/rotation', { startsOn: start, bandIds: order }), rotationQueries)
  const nameOf = (id: string) => bands.find((b) => b.id === id)?.name ?? ''
  const unused = bands.filter((b) => !order.includes(b.id))
  const move = (index: number, delta: number) => {
    const next = [...order]
    const [item] = next.splice(index, 1)
    next.splice(index + delta, 0, item)
    setOrder(next)
  }

  return (
    <section
      aria-label={t('rotation.title')}
      className="sticky bottom-20 z-20 max-h-[55vh] overflow-y-auto rounded-2xl border border-indigo-300 bg-white p-4 shadow-xl lg:bottom-4"
    >
      <div className="flex items-start justify-between gap-3">
        <div>
          <h2 className="font-semibold">{t('rotation.planTitle', { date: formatLongDate(start) })}</h2>
          <p className="text-sm text-slate-500">{t('rotation.planText')}</p>
        </div>
        <Button variant="ghost" className="px-2" onClick={onClose} aria-label={t('common.cancel')}>
          <X size={18} />
        </Button>
      </div>
      {isLoading ? (
        <Spinner />
      ) : (
        <div className="mt-3 grid gap-4 md:grid-cols-2">
          <div>
            <p className="mb-1 text-xs font-semibold text-slate-500">{t('rotation.order')}</p>
            {bands.length === 0 && <p className="text-sm text-slate-500">{t('rotation.noBands')}</p>}
            {bands.length > 0 && order.length === 0 && <p className="text-sm text-slate-500">{t('rotation.stopped')}</p>}
            <ol className="space-y-1">
              {order.map((id, index) => (
                <li key={id} className="flex items-center rounded-lg bg-indigo-50 pl-3 text-sm">
                  <span className="w-5 text-indigo-400 tabular-nums">{index + 1}.</span>
                  <span className="min-w-0 flex-1 truncate font-medium text-indigo-900">{nameOf(id)}</span>
                  <Button variant="ghost" className="px-2" disabled={index === 0} onClick={() => move(index, -1)} aria-label={t('columns.up')}>
                    <ArrowUp size={16} />
                  </Button>
                  <Button variant="ghost" className="px-2" disabled={index === order.length - 1} onClick={() => move(index, 1)} aria-label={t('columns.down')}>
                    <ArrowDown size={16} />
                  </Button>
                  <Button variant="ghost" className="px-2" onClick={() => setOrder(order.filter((x) => x !== id))} aria-label={t('common.remove')}>
                    <X size={16} />
                  </Button>
                </li>
              ))}
            </ol>
            {unused.length > 0 && (
              <div className="mt-2 flex flex-wrap gap-2">
                {unused.map((band) => (
                  <Button key={band.id} variant="secondary" onClick={() => setOrder([...order, band.id])}>
                    <Plus size={16} /> {band.name}
                  </Button>
                ))}
              </div>
            )}
          </div>
          <div>
            <p className="mb-1 text-xs font-semibold text-slate-500">{t('rotation.history')}</p>
            {history.length === 0 && <p className="text-sm text-slate-500">{t('rotation.noHistory')}</p>}
            <ul className="text-sm">
              {history.map((day, index) => (
                <li key={day.date} className={cx('gap-3 py-0.5', index < 3 ? 'flex' : 'hidden md:flex')}>
                  <span className="w-14 shrink-0 text-slate-500 tabular-nums">{formatDayMonth(day.date)}</span>
                  <span className="min-w-0 truncate">{day.label}</span>
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}
      <ErrorMessage error={save.error ?? error} />
      <div className="mt-3 flex flex-wrap items-center justify-end gap-2">
        <p className="mr-auto text-xs text-slate-500">{t('rotation.note')}</p>
        <Button variant="secondary" onClick={onClose}>
          {t('common.cancel')}
        </Button>
        <Button
          disabled={isLoading || bands.length === 0 || save.isPending}
          onClick={async () => {
            if (order.length === 0 && !confirm(t('rotation.stopConfirm'))) return
            await save.mutateAsync(undefined)
            onClose()
          }}
        >
          {t('rotation.confirm')}
        </Button>
      </div>
    </section>
  )
}

/** Prohodí kapelu téhle neděle s jinou nedělí, zbytek pořadí běží dál. */
export function SwapDialog({ date, onClose }: { date: string; onClose: () => void }) {
  const { t } = useTranslation()
  const rotation = useBandRotation(true)
  const [other, setOther] = useState<string | null>(null)
  const swap = useApiMutation(() => api.post('/api/bands/rotation/swap', { date, otherDate: other }), rotationQueries)
  const mine = rotation.data?.upcoming.find((d) => d.date === date)
  const options = (rotation.data?.upcoming ?? []).filter((d) => mine && d.date !== date && d.bandId !== mine.bandId)

  return (
    <Modal
      title={
        <span>
          {t('rotation.swapTitle', { band: mine?.bandName ?? '' })}
          <span className="block text-sm font-normal text-slate-500 first-letter:uppercase">{formatLongDate(date)}</span>
        </span>
      }
      onClose={onClose}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={!other || swap.isPending}
            onClick={async () => {
              await swap.mutateAsync(undefined)
              onClose()
            }}
          >
            <ArrowLeftRight size={16} /> {t('rotation.swap')}
          </Button>
        </>
      }
    >
      <p className="mb-2 text-sm text-slate-600">{t('rotation.swapText')}</p>
      {rotation.isLoading && <Spinner />}
      {rotation.data && options.length === 0 && <p className="text-sm text-slate-500">{t('rotation.swapNone')}</p>}
      <ul className="max-h-80 space-y-1 overflow-y-auto">
        {options.map((day) => (
          <li key={day.date}>
            <button
              type="button"
              aria-pressed={other === day.date}
              onClick={() => setOther(day.date)}
              className={cx('flex w-full justify-between gap-3 rounded-lg px-3 py-2 text-left text-sm', other === day.date ? 'bg-indigo-600 text-white' : 'hover:bg-slate-50')}
            >
              <span className="first-letter:uppercase">{formatLongDate(day.date)}</span>
              <span className="text-right font-medium">{day.bandName}</span>
            </button>
          </li>
        ))}
      </ul>
      <ErrorMessage error={swap.error ?? rotation.error} />
    </Modal>
  )
}
