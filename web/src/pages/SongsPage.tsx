import { ArrowDown, ArrowUp, FileUp, Plus, Search, X } from 'lucide-react'
import { useMemo, useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useSongs } from '../api/hooks'
import type { ChordProImportResult, SongImportResult, SongListItem } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { SongForm } from '../components/SongForm'
import { Badge, Button, Card, CopyButton, Empty, ErrorMessage, Field, FilePicker, Input, PageHeader, Select, Spinner, Success, Toggle, cx } from '../components/ui'
import { addDaysIso, formatDate, formatLongDate, todayIso } from '../lib/labels'
import { defaultDirection, type SongSort, type SortDirection, sortSongStats } from '../lib/songStats'

type Tab = 'overview' | 'list' | 'stats' | 'record'
type Period = 'all' | 'year' | 'month' | 'week'

const normalize = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim()

/** Kolikátá byla píseň v daný den (0 = pořadí neznáme). */
const positionOn = (song: SongListItem, date: string) => song.playPositions[song.playedOn.indexOf(date)] ?? 0

/** Písně jednoho dne v pořadí, jak se zpívaly; neznámé pořadí až na konec. */
const sortByPosition = (songs: SongListItem[], date: string) =>
  [...songs].sort((a, b) => (positionOn(a, date) || Infinity) - (positionOn(b, date) || Infinity) || 0)

/** Kdy píseň opravdu zazněla – bez naplánovaných nedělí, které teprve přijdou. */
const sungOn = (song: SongListItem) => song.playedOn.filter((d) => d <= todayIso())

const lastOf = (song: SongListItem) => sungOn(song).at(-1)

function periodStart(period: Period): string | null {
  const today = todayIso()
  if (period === 'year') return addDaysIso(today, -365)
  if (period === 'month') return addDaysIso(today, -31)
  if (period === 'week') return addDaysIso(today, -7)
  return null
}

/** Modul Písně – nástupce appky songs-names-analyzer: co zpíváme, kdy naposledy, statistiky. */
export function SongsPage() {
  const { t } = useTranslation()
  const ability = useAppAbility()
  const canRead = ability.can('read', 'Song')
  const canEdit = ability.can('edit', 'Song')
  const songs = useSongs(canRead)
  const navigate = useNavigate()
  // Záložka je v adrese – po návratu z písně je člověk tam, kde byl.
  const [params, setParams] = useSearchParams()
  const [adding, setAdding] = useState(false)
  const open = (id: string) => navigate(`/songs/${id}`, { state: { back: 'songs' } })

  const tabs: { id: Tab; label: string }[] = [
    { id: 'overview', label: t('songs.tabOverview') },
    { id: 'list', label: t('songs.tabList') },
    { id: 'stats', label: t('songs.tabStats') },
    ...(canEdit ? [{ id: 'record' as Tab, label: t('songs.tabRecord') }] : []),
  ]
  const tab = tabs.find((item) => item.id === params.get('tab'))?.id ?? 'overview'

  return (
    <RequireAbility allowed={canRead}>
      <div className="mx-auto max-w-4xl">
        <PageHeader
          title={t('songs.title')}
          subtitle={t('songs.subtitle')}
          actions={
            canEdit && (
              <Button onClick={() => setAdding(true)}>
                <Plus size={16} /> {t('songs.add')}
              </Button>
            )
          }
        />

        <div className="-mx-3 mb-4 overflow-x-auto px-3 sm:mx-0 sm:px-0">
          <div className="inline-flex gap-1 rounded-xl bg-slate-100 p-1">
            {tabs.map((item) => (
              <button
                key={item.id}
                type="button"
                onClick={() => setParams({ tab: item.id }, { replace: true })}
                className={cx(
                  'rounded-lg px-3 py-2 text-sm font-medium whitespace-nowrap transition',
                  tab === item.id ? 'bg-white text-indigo-700 shadow-sm' : 'text-slate-600 hover:text-slate-900',
                )}
              >
                {item.label}
              </button>
            ))}
          </div>
        </div>

        {songs.isLoading ? (
          <Spinner />
        ) : songs.error ? (
          <ErrorMessage error={songs.error} />
        ) : (
          <>
            {(songs.data ?? []).length === 0 && tab !== 'record' && (
              <Card>
                <Empty>{t('songs.empty')}</Empty>
              </Card>
            )}
            {tab === 'overview' && <Overview songs={songs.data ?? []} onOpen={open} />}
            {tab === 'list' && <SongList songs={songs.data ?? []} onOpen={open} />}
            {tab === 'stats' && <Stats songs={songs.data ?? []} onOpen={open} />}
            {tab === 'record' && canEdit && <RecordDay songs={songs.data ?? []} initialDate={params.get('date')} />}
          </>
        )}

        {!canEdit && <p className="mt-6 text-center text-xs text-slate-400">{t('songs.readOnly')}</p>}
        {canEdit && <ChordProImportCard />}
        {canEdit && <ImportCard />}
      </div>

      {adding && <SongForm onClose={() => setAdding(false)} onSaved={open} />}
    </RequireAbility>
  )
}

function SongRow({ song, onOpen, right }: { song: SongListItem; onOpen: (id: string) => void; right?: ReactNode }) {
  const { t } = useTranslation()
  const last = lastOf(song)
  return (
    <li>
      <button type="button" onClick={() => onOpen(song.id)} className="flex w-full items-center gap-3 px-1 py-2.5 text-left hover:bg-slate-50">
        <span className="min-w-0 flex-1">
          <span className="flex items-center gap-2">
            <span className={cx('truncate font-medium', song.isArchived && 'text-slate-400 line-through')}>{song.name}</span>
            {song.isBanned && <Badge color="red">{t('songs.banned')}</Badge>}
          </span>
          <span className="block text-xs text-slate-500">
            {t('songs.lastSung')}: {last ? formatDate(last) : t('songs.never')}
            {song.key && ` · ${song.key}`}
            {!song.hasLyrics && ` · ${t('songs.withoutLyrics')}`}
          </span>
        </span>
        {right ?? <Badge color="indigo">{t('songs.timesSung', { count: sungOn(song).length })}</Badge>}
      </button>
    </li>
  )
}

/** Přehled po nedělích – co se kdy zpívalo (nejnovější nahoře). */
function Overview({ songs, onOpen }: { songs: SongListItem[]; onOpen: (id: string) => void }) {
  const { t } = useTranslation()
  const days = useMemo(() => {
    const map = new Map<string, SongListItem[]>()
    for (const song of songs) for (const date of song.playedOn) map.set(date, [...(map.get(date) ?? []), song])
    return [...map.entries()]
      .sort(([a], [b]) => b.localeCompare(a))
      .slice(0, 52)
      .map(([date, list]) => [date, sortByPosition(list, date)] as const)
  }, [songs])

  if (songs.length && !days.length) return <Card><Empty>{t('songs.noPlays')}</Empty></Card>

  return (
    <div className="space-y-3">
      {days.map(([date, list]) => (
        <Card
          key={date}
          title={<span className="flex flex-wrap items-center gap-x-1.5"><span className="inline-block first-letter:uppercase">{formatLongDate(date)}</span> <span className="text-sm font-normal text-slate-400">{date.slice(0, 4)}</span>{date > todayIso() && <Badge color="amber">{t('songs.planned')}</Badge>}</span>}
          actions={<CopyButton text={list.map((s) => s.name).join('\n')} label={t('songs.copyList')} variant="ghost" />}
        >
          <ol className="space-y-1.5">
            {list.map((song) => (
              <li key={song.id}>
                <button type="button" onClick={() => onOpen(song.id)} className="flex w-full items-baseline gap-2 rounded-lg bg-indigo-50 px-3 py-2 text-left text-sm text-indigo-900 hover:bg-indigo-100">
                  <span className="w-5 shrink-0 font-semibold text-indigo-500 tabular-nums">{positionOn(song, date) ? `${positionOn(song, date)}.` : '–'}</span>
                  <span className="min-w-0 font-medium">{song.name} {song.isBanned && <Badge color="red">{t('songs.banned')}</Badge>}</span>
                </button>
              </li>
            ))}
          </ol>
        </Card>
      ))}
    </div>
  )
}

function SongList({ songs, onOpen }: { songs: SongListItem[]; onOpen: (id: string) => void }) {
  const { t } = useTranslation()
  const [search, setSearch] = useState('')
  const [showArchived, setShowArchived] = useState(false)
  const [onlyBanned, setOnlyBanned] = useState(false)
  // Štítek „Nezpíváme“ server pošle jen tomu, kdo ho smí vidět – ostatním se přepínač vůbec neukáže.
  const hasBanned = songs.some((s) => s.isBanned)
  const visible = songs.filter((s) => (showArchived || !s.isArchived) && (!onlyBanned || !hasBanned || s.isBanned) && normalize(s.name).includes(normalize(search)))

  return (
    <Card>
      <div className="mb-2 flex flex-wrap items-center gap-3">
        <div className="relative min-w-48 flex-1">
          <Search size={16} className="absolute top-2.5 left-3 text-slate-400" />
          <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder={t('songs.search')} className="pl-9" />
        </div>
        {hasBanned && (
          <div className="w-56">
            <Toggle checked={onlyBanned} onChange={setOnlyBanned} label={t('songs.onlyBanned')} />
          </div>
        )}
        <div className="w-48">
          <Toggle checked={showArchived} onChange={setShowArchived} label={t('songs.showArchived')} />
        </div>
      </div>
      {visible.length === 0 ? (
        <Empty>{t('songs.none')}</Empty>
      ) : (
        <ul className="divide-y divide-slate-100">
          {visible.map((song) => (
            <SongRow key={song.id} song={song} onOpen={onOpen} />
          ))}
        </ul>
      )}
    </Card>
  )
}

function Stats({ songs, onOpen }: { songs: SongListItem[]; onOpen: (id: string) => void }) {
  const { t } = useTranslation()
  const [period, setPeriod] = useState<Period>('year')
  const [sort, setSort] = useState<SongSort>('count')
  const [direction, setDirection] = useState<SortDirection>(defaultDirection.count)
  const start = periodStart(period)

  const rows = sortSongStats(
    songs
      .filter((s) => !s.isArchived)
      .map((song) => ({ song, count: sungOn(song).filter((d) => !start || d >= start).length, last: lastOf(song) ?? '' })),
    ({ song, count, last }) => ({ name: song.name, count, last }),
    sort,
    direction,
  )
  const max = Math.max(1, ...rows.map((r) => r.count))

  return (
    <Card>
      <div className="mb-3 grid grid-cols-2 items-end gap-3 sm:flex">
        <Field label={t('songs.period')}>
          <Select value={period} onChange={(e) => setPeriod(e.target.value as Period)}>
            <option value="all">{t('songs.periodAll')}</option>
            <option value="year">{t('songs.periodYear')}</option>
            <option value="month">{t('songs.periodMonth')}</option>
            <option value="week">{t('songs.periodWeek')}</option>
          </Select>
        </Field>
        <Field label={t('songs.sortBy')}>
          <Select
            value={sort}
            onChange={(e) => {
              const next = e.target.value as SongSort
              setSort(next)
              setDirection(defaultDirection[next])
            }}
          >
            <option value="count">{t('songs.sortCount')}</option>
            <option value="last">{t('songs.sortLast')}</option>
            <option value="alpha">{t('songs.sortAlpha')}</option>
          </Select>
        </Field>
        <Button variant="secondary" className="col-span-2" onClick={() => setDirection(direction === 'asc' ? 'desc' : 'asc')}>
          {direction === 'asc' ? <ArrowUp size={16} /> : <ArrowDown size={16} />}
          {t(direction === 'asc' ? 'songs.ascending' : 'songs.descending')}
        </Button>
      </div>
      <ul className="divide-y divide-slate-100">
        {rows.map(({ song, count, last }) => (
          <SongRow
            key={song.id}
            song={song}
            onOpen={onOpen}
            right={sort === 'last' ? (
              <span className={cx('shrink-0 text-sm tabular-nums', last ? 'font-semibold' : 'text-slate-400')}>{last ? formatDate(last) : t('songs.never')}</span>
            ) : (
              <span className="flex w-28 items-center gap-2">
                <span className="h-2 flex-1 overflow-hidden rounded-full bg-slate-100">
                  <span className="block h-full rounded-full bg-indigo-500" style={{ width: `${(count / max) * 100}%` }} />
                </span>
                <span className="w-8 text-right text-sm font-semibold tabular-nums">{count}</span>
              </span>
            )}
          />
        ))}
      </ul>
    </Card>
  )
}

/** Zapsat, co se v neděli zpívalo – vybrat datum a písně (chybějící jde rovnou založit). */
function RecordDay({ songs, initialDate }: { songs: SongListItem[]; initialDate: string | null }) {
  const { t } = useTranslation()
  const lastSunday = (() => {
    const today = todayIso()
    const day = new Date(`${today}T12:00:00`).getDay()
    return addDaysIso(today, -day)
  })()
  const [date, setDate] = useState(initialDate ?? lastSunday)
  const [selected, setSelected] = useState<string[] | null>(null)
  const [search, setSearch] = useState('')
  const [message, setMessage] = useState<string | null>(null)

  const onDate = sortByPosition(songs.filter((s) => s.playedOn.includes(date)), date).map((s) => s.id)
  const current = selected ?? onDate
  const byId = new Map(songs.map((s) => [s.id, s]))
  const matches = search.trim().length
    ? songs.filter((s) => !s.isArchived && !current.includes(s.id) && normalize(s.name).includes(normalize(search))).slice(0, 8)
    : []
  const exact = songs.some((s) => normalize(s.name) === normalize(search))

  const save = useApiMutation((ids: string[]) => api.put('/api/songs/plays', { date, songIds: ids }), [['songs'], ['song'], ['schedule']])
  const create = useApiMutation((name: string) => api.post<{ id: string }>('/api/songs', { name }), [['songs']])

  const commit = async (ids: string[]) => {
    setSelected(ids)
    await save.mutateAsync(ids)
    setMessage(t('songs.recordSaved', { count: ids.length }))
  }

  return (
    <Card>
      <div className="space-y-4">
        <Field label={t('songs.date')}>
          <Input
            type="date"
            value={date}
            onChange={(e) => {
              setDate(e.target.value)
              setSelected(null)
              setMessage(null)
            }}
          />
        </Field>

        <div>
          <p className="mb-2 text-sm font-medium text-slate-700">{t('songs.songsThatDay')}</p>
          {current.length === 0 ? (
            <p className="text-sm text-slate-500">{t('songs.noPlays')}</p>
          ) : (
            <ul className="space-y-1.5">
              {current.map((id, index) => (
                <li key={id} className="flex items-center gap-2 rounded-lg bg-indigo-50 px-3 py-2 text-sm">
                  <span className="w-5 text-indigo-400 tabular-nums">{index + 1}.</span>
                  <Link to={`/songs/${id}`} state={{ back: 'songs' }} className="flex-1 font-medium text-indigo-900 hover:underline">{byId.get(id)?.name ?? '…'}</Link>
                  {byId.get(id)?.isBanned && <Badge color="red">{t('songs.banned')}</Badge>}
                  <button type="button" onClick={() => commit(current.filter((x) => x !== id))} className="rounded p-1 text-indigo-400 hover:bg-white hover:text-rose-600" aria-label={t('common.remove')}>
                    <X size={16} />
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>

        <div className="relative">
          <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder={t('songs.pickSong')} />
          {search.trim().length > 0 && (
            <ul className="absolute z-10 mt-1 max-h-72 w-full overflow-auto rounded-lg border border-slate-200 bg-white shadow-lg">
              {matches.map((song) => (
                <li key={song.id}>
                  <button
                    type="button"
                    className="w-full px-3 py-2.5 text-left text-sm hover:bg-indigo-50"
                    onClick={() => {
                      setSearch('')
                      void commit([...current, song.id])
                    }}
                  >
                    {song.name} {song.isBanned && <Badge color="red">{t('songs.banned')}</Badge>}
                  </button>
                </li>
              ))}
              {!exact && (
                <li>
                  <button
                    type="button"
                    className="flex w-full items-center gap-2 px-3 py-2.5 text-left text-sm text-emerald-700 hover:bg-emerald-50"
                    onClick={async () => {
                      const { id } = await create.mutateAsync(search.trim())
                      setSearch('')
                      await commit([...current, id])
                    }}
                  >
                    <Plus size={15} /> {t('songs.createAndAdd', { name: search.trim() })}
                  </button>
                </li>
              )}
            </ul>
          )}
          <p className="mt-1 text-xs text-slate-500">{t('songs.newSongHint')}</p>
        </div>

        <ErrorMessage error={save.error ?? create.error} />
        {message && <p className="text-sm text-emerald-700">{message}</p>}
      </div>
    </Card>
  )
}

/** Hromadný import textů s akordy (.cho/.pro, např. export ze SongBooku na iPadu). */
function ChordProImportCard() {
  const { t } = useTranslation()
  const input = useRef<HTMLInputElement>(null)
  const [result, setResult] = useState<ChordProImportResult | null>(null)
  const upload = useApiMutation((files: File[]) => {
    const form = new FormData()
    for (const file of files) form.append('files', file)
    return api.post<ChordProImportResult>('/api/songs/import/chordpro', form)
  }, [['songs'], ['song']])

  return (
    <Card title={t('songs.chordProTitle')} className="mt-8">
      <p className="mb-3 text-sm text-slate-600">{t('songs.chordProText')}</p>
      <input
        ref={input}
        type="file"
        multiple
        accept=".cho,.chopro,.chordpro,.crd,.pro,.txt"
        className="hidden"
        onChange={async (e) => {
          const files = [...(e.target.files ?? [])]
          e.target.value = ''
          if (!files.length || !confirm(t('songs.chordProConfirm', { count: files.length }))) return
          setResult(null)
          setResult(await upload.mutateAsync(files))
        }}
      />
      <Button variant="secondary" disabled={upload.isPending} onClick={() => input.current?.click()}>
        <FileUp size={16} /> {upload.isPending ? t('songs.importRunning') : t('songs.chordProButton')}
      </Button>
      <div className="mt-3 space-y-2">
        <ErrorMessage error={upload.error} />
        {result && (
          <Success>
            <p className="font-semibold">{t('songs.chordProDone', { created: result.created, filled: result.filled })}</p>
            {result.alreadyHadLyrics.length > 0 && <p>{t('songs.chordProSkipped', { names: result.alreadyHadLyrics.join(', ') })}</p>}
            {result.unreadable.length > 0 && <p>{t('songs.chordProUnreadable', { names: result.unreadable.join(', ') })}</p>}
          </Success>
        )}
      </div>
    </Card>
  )
}

function ImportCard() {
  const { t } = useTranslation()
  const [file, setFile] = useState<File | null>(null)
  const [result, setResult] = useState<SongImportResult | null>(null)
  const upload = useApiMutation((file: File) => {
    const form = new FormData()
    form.append('file', file)
    return api.post<SongImportResult>('/api/songs/import/songs-analyzer', form)
  }, [['songs'], ['song'], ['schedule']])

  return (
    <Card title={t('songs.importTitle')} className="mt-8">
      <p className="mb-3 text-sm text-slate-600">{t('songs.importText')}</p>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <FilePicker
          accept=".json,application/json"
          file={file}
          disabled={upload.isPending}
          onChange={(f) => {
            setFile(f)
            setResult(null)
            upload.reset()
          }}
        />
        <Button
          disabled={!file || upload.isPending}
          onClick={async () => {
            setResult(await upload.mutateAsync(file!))
            setFile(null)
          }}
        >
          <FileUp size={16} /> {upload.isPending ? t('songs.importRunning') : t('songs.importButton')}
        </Button>
      </div>
      <div className="mt-3 space-y-2">
        <ErrorMessage error={upload.error} />
        {result && (
          <Success>
            <p className="font-semibold">{t('songs.importDone', { songs: result.songsCreated + result.songsMatched, plays: result.playsAdded + result.playsSkipped })}</p>
            <p>{t('songs.importResult', { created: result.songsCreated, matched: result.songsMatched, added: result.playsAdded, skipped: result.playsSkipped })}</p>
          </Success>
        )}
      </div>
    </Card>
  )
}
