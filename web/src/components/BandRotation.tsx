import { ArrowDown, ArrowLeftRight, ArrowUp, Plus, Repeat, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, useBandRotation } from '../api/hooks'
import type { Band, BandRotation } from '../api/types'
import { nextSundays, previewRotation } from '../lib/bandRotation'
import { formatLongDate, todayIso } from '../lib/labels'
import { Button, Card, ErrorMessage, Field, Modal, Select, Spinner, cx } from './ui'

const rotationQueries = [['band-rotation'], ['schedule'], ['my-schedule']]

/** Kdo hraje kterou neděli a tlačítko pro (nové) střídání. Když přibyla kapela, nabídne ji zařadit. */
export function RotationCard({ bands, rotation, canManage, onSet }: { bands: Band[]; rotation: BandRotation; canManage: boolean; onSet: () => void }) {
  const { t } = useTranslation()
  const running = rotation.bands.length > 0
  const missing = running ? bands.filter((b) => !rotation.bands.some((r) => r.id === b.id)) : []
  if (!canManage && rotation.upcoming.length === 0) return null

  return (
    <Card
      title={t('rotation.title')}
      className="mb-4"
      actions={
        canManage && (
          <Button variant="secondary" onClick={onSet}>
            <Repeat size={16} /> {t('rotation.set')}
          </Button>
        )
      }
    >
      <p className="text-sm text-slate-600">
        {running ? t('rotation.current', { date: formatLongDate(rotation.startsOn!), bands: rotation.bands.map((b) => b.name).join(' → ') }) : t('rotation.none')}
      </p>
      {canManage && missing.length > 0 && (
        <p className="mt-2 rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-900">{t('rotation.missing', { bands: missing.map((b) => b.name).join(', ') })}</p>
      )}
      {rotation.upcoming.length > 0 && <Sundays days={rotation.upcoming.slice(0, 6).map((d) => ({ date: d.date, name: d.bandName }))} />}
    </Card>
  )
}

function Sundays({ days }: { days: { date: string; name: string }[] }) {
  return (
    <ul className="mt-3 divide-y divide-slate-100 text-sm">
      {days.map((day) => (
        <li key={day.date} className="flex justify-between gap-3 py-1.5">
          <span className="text-slate-500 first-letter:uppercase">{formatLongDate(day.date)}</span>
          <span className="text-right font-medium">{day.name}</span>
        </li>
      ))}
    </ul>
  )
}

/** Nastavení střídání: od které neděle, v jakém pořadí, a hned náhled, kdo kdy vychází. */
export function RotationDialog({ bands, rotation, onClose }: { bands: Band[]; rotation: BandRotation; onClose: () => void }) {
  const { t } = useTranslation()
  const sundays = nextSundays(todayIso(), 52)
  const [start, setStart] = useState(sundays[0])
  const [order, setOrder] = useState<string[]>(() => {
    const kept = rotation.bands.map((b) => b.id).filter((id) => bands.some((b) => b.id === id))
    return [...kept, ...bands.map((b) => b.id).filter((id) => !kept.includes(id))]
  })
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
    <Modal
      title={t('rotation.set')}
      onClose={onClose}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={save.isPending || (order.length === 0 && rotation.bands.length === 0)}
            onClick={async () => {
              if (order.length === 0 && !confirm(t('rotation.stopConfirm'))) return
              await save.mutateAsync(undefined)
              onClose()
            }}
          >
            {t('rotation.confirm')}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <Field label={t('rotation.from')}>
          <Select value={start} onChange={(e) => setStart(e.target.value)}>
            {sundays.map((date) => (
              <option key={date} value={date}>
                {formatLongDate(date)}
              </option>
            ))}
          </Select>
        </Field>
        <div>
          <p className="mb-1 text-sm font-medium text-slate-700">{t('rotation.order')}</p>
          <ol className="space-y-1.5">
            {order.map((id, index) => (
              <li key={id} className="flex items-center gap-1 rounded-lg bg-indigo-50 py-1 pr-1 pl-3 text-sm">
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
          <p className="text-sm font-medium text-slate-700">{t('rotation.preview')}</p>
          {order.length === 0 ? (
            <p className="mt-1 text-sm text-slate-500">{t('rotation.stopped')}</p>
          ) : (
            <Sundays days={previewRotation(start, order, Math.max(6, order.length * 2)).map((x) => ({ date: x.date, name: nameOf(x.band) }))} />
          )}
          <p className="mt-2 text-xs text-slate-500">{t('rotation.note')}</p>
        </div>
        <ErrorMessage error={save.error} />
      </div>
    </Modal>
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
