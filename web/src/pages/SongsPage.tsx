import { Archive, ExternalLink, FileUp, Music, Pencil, Plus, RotateCcw, Search, X } from 'lucide-react'
import { useMemo, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, useSong, useSongs } from '../api/hooks'
import type { SongImportResult, SongInput, SongListItem } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { Badge, Button, Card, CopyButton, Empty, ErrorMessage, Field, FilePicker, Input, Modal, PageHeader, Select, Spinner, Success, Textarea, Toggle, cx } from '../components/ui'
import { addDaysIso, formatDate, formatLongDate, todayIso } from '../lib/labels'

type Tab = 'overview' | 'list' | 'stats' | 'record'
type Period = 'all' | 'year' | 'month' | 'week'
type Sort = 'count' | 'last' | 'alpha'

const normalize = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim()

const lastOf = (song: SongListItem) => song.playedOn[song.playedOn.length - 1]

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
  const [tab, setTab] = useState<Tab>('overview')
  const [editing, setEditing] = useState<string | 'new' | null>(null)
  const [detail, setDetail] = useState<string | null>(null)

  const tabs: { id: Tab; label: string }[] = [
    { id: 'overview', label: t('songs.tabOverview') },
    { id: 'list', label: t('songs.tabList') },
    { id: 'stats', label: t('songs.tabStats') },
    ...(canEdit ? [{ id: 'record' as Tab, label: t('songs.tabRecord') }] : []),
  ]

  return (
    <RequireAbility allowed={canRead}>
      <div className="mx-auto max-w-4xl">
        <PageHeader
          title={t('songs.title')}
          subtitle={t('songs.subtitle')}
          actions={
            canEdit && (
              <Button onClick={() => setEditing('new')}>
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
                onClick={() => setTab(item.id)}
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
            {tab === 'overview' && <Overview songs={songs.data ?? []} onOpen={setDetail} />}
            {tab === 'list' && <SongList songs={songs.data ?? []} onOpen={setDetail} />}
            {tab === 'stats' && <Stats songs={songs.data ?? []} onOpen={setDetail} />}
            {tab === 'record' && canEdit && <RecordDay songs={songs.data ?? []} />}
          </>
        )}

        {!canEdit && <p className="mt-6 text-center text-xs text-slate-400">{t('songs.readOnly')}</p>}
        {canEdit && <ImportCard />}
      </div>

      {detail && (
        <SongDetailModal
          id={detail}
          canEdit={canEdit}
          onClose={() => setDetail(null)}
          onEdit={() => {
            setEditing(detail)
            setDetail(null)
          }}
        />
      )}
      {editing && <SongForm id={editing === 'new' ? undefined : editing} onClose={() => setEditing(null)} />}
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
          <span className={cx('block truncate font-medium', song.isArchived && 'text-slate-400 line-through')}>{song.name}</span>
          <span className="block text-xs text-slate-500">
            {t('songs.lastSung')}: {last ? formatDate(last) : t('songs.never')}
            {song.key && ` · ${song.key}`}
          </span>
        </span>
        {right ?? <Badge color="indigo">{t('songs.timesSung', { count: song.playedOn.length })}</Badge>}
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
    return [...map.entries()].sort(([a], [b]) => b.localeCompare(a)).slice(0, 52)
  }, [songs])

  if (songs.length && !days.length) return <Card><Empty>{t('songs.noPlays')}</Empty></Card>

  return (
    <div className="space-y-3">
      {days.map(([date, list]) => (
        <Card
          key={date}
          title={<span className="capitalize">{formatLongDate(date)} <span className="text-sm font-normal text-slate-400">{date.slice(0, 4)}</span></span>}
          actions={<CopyButton text={list.map((s) => s.name).join('\n')} label={t('songs.copyList')} variant="ghost" />}
        >
          <ul className="flex flex-wrap gap-2">
            {list.map((song) => (
              <li key={song.id}>
                <button type="button" onClick={() => onOpen(song.id)} className="rounded-full bg-indigo-50 px-3 py-1 text-sm text-indigo-800 hover:bg-indigo-100">
                  {song.name}
                </button>
              </li>
            ))}
          </ul>
        </Card>
      ))}
    </div>
  )
}

function SongList({ songs, onOpen }: { songs: SongListItem[]; onOpen: (id: string) => void }) {
  const { t } = useTranslation()
  const [search, setSearch] = useState('')
  const [showArchived, setShowArchived] = useState(false)
  const visible = songs.filter((s) => (showArchived || !s.isArchived) && normalize(s.name).includes(normalize(search)))

  return (
    <Card>
      <div className="mb-2 flex flex-wrap items-center gap-3">
        <div className="relative min-w-0 flex-1">
          <Search size={16} className="absolute top-2.5 left-3 text-slate-400" />
          <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder={t('songs.search')} className="pl-9" />
        </div>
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
  const [sort, setSort] = useState<Sort>('count')
  const start = periodStart(period)

  const rows = songs
    .filter((s) => !s.isArchived)
    .map((song) => ({ song, count: song.playedOn.filter((d) => !start || d >= start).length, last: lastOf(song) ?? '' }))
    .sort((a, b) =>
      sort === 'alpha'
        ? a.song.name.localeCompare(b.song.name, 'cs')
        : sort === 'last'
          ? b.last.localeCompare(a.last)
          : b.count - a.count || b.last.localeCompare(a.last),
    )
  const max = Math.max(1, ...rows.map((r) => r.count))

  return (
    <Card>
      <div className="mb-3 grid gap-3 sm:grid-cols-2">
        <Field label={t('songs.period')}>
          <Select value={period} onChange={(e) => setPeriod(e.target.value as Period)}>
            <option value="all">{t('songs.periodAll')}</option>
            <option value="year">{t('songs.periodYear')}</option>
            <option value="month">{t('songs.periodMonth')}</option>
            <option value="week">{t('songs.periodWeek')}</option>
          </Select>
        </Field>
        <Field label={t('songs.sortBy')}>
          <Select value={sort} onChange={(e) => setSort(e.target.value as Sort)}>
            <option value="count">{t('songs.sortCount')}</option>
            <option value="last">{t('songs.sortLast')}</option>
            <option value="alpha">{t('songs.sortAlpha')}</option>
          </Select>
        </Field>
      </div>
      <ul className="divide-y divide-slate-100">
        {rows.map(({ song, count }) => (
          <SongRow
            key={song.id}
            song={song}
            onOpen={onOpen}
            right={
              <span className="flex w-28 items-center gap-2">
                <span className="h-2 flex-1 overflow-hidden rounded-full bg-slate-100">
                  <span className="block h-full rounded-full bg-indigo-500" style={{ width: `${(count / max) * 100}%` }} />
                </span>
                <span className="w-8 text-right text-sm font-semibold tabular-nums">{count}</span>
              </span>
            }
          />
        ))}
      </ul>
    </Card>
  )
}

/** Zapsat, co se v neděli zpívalo – vybrat datum a písně (chybějící jde rovnou založit). */
function RecordDay({ songs }: { songs: SongListItem[] }) {
  const { t } = useTranslation()
  const lastSunday = (() => {
    const today = todayIso()
    const day = new Date(`${today}T12:00:00`).getDay()
    return addDaysIso(today, -day)
  })()
  const [date, setDate] = useState(lastSunday)
  const [selected, setSelected] = useState<string[] | null>(null)
  const [search, setSearch] = useState('')
  const [message, setMessage] = useState<string | null>(null)

  const onDate = songs.filter((s) => s.playedOn.includes(date)).map((s) => s.id)
  const current = selected ?? onDate
  const byId = new Map(songs.map((s) => [s.id, s]))
  const matches = search.trim().length
    ? songs.filter((s) => !s.isArchived && !current.includes(s.id) && normalize(s.name).includes(normalize(search))).slice(0, 8)
    : []
  const exact = songs.some((s) => normalize(s.name) === normalize(search))

  const save = useApiMutation((ids: string[]) => api.put('/api/songs/plays', { date, songIds: ids }), [['songs']])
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
                  <span className="flex-1 font-medium text-indigo-900">{byId.get(id)?.name ?? '…'}</span>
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
                    {song.name}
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

function SongDetailModal({ id, canEdit, onClose, onEdit }: { id: string; canEdit: boolean; onClose: () => void; onEdit: () => void }) {
  const { t } = useTranslation()
  const song = useSong(id)
  const setArchived = useApiMutation((archive: boolean) => api.post(`/api/songs/${id}/${archive ? 'archive' : 'restore'}`), [['songs'], ['song', id]])
  const data = song.data

  return (
    <Modal
      wide
      title={
        <span className="flex items-center gap-2">
          <Music size={18} className="text-indigo-500" /> {data?.name ?? '…'}
          {data?.isArchived && <Badge>{t('songs.archived')}</Badge>}
        </span>
      }
      onClose={onClose}
      footer={
        canEdit &&
        data && (
          <>
            <Button variant="secondary" onClick={() => setArchived.mutate(!data.isArchived)}>
              {data.isArchived ? <RotateCcw size={16} /> : <Archive size={16} />}
              {data.isArchived ? t('songs.restore') : t('songs.archive')}
            </Button>
            <Button onClick={onEdit}>
              <Pencil size={16} /> {t('common.edit')}
            </Button>
          </>
        )
      }
    >
      {song.isLoading || !data ? (
        <Spinner />
      ) : (
        <div className="space-y-4 text-sm">
          {(data.author || data.key) && (
            <p className="text-slate-600">
              {data.author}
              {data.author && data.key && ' · '}
              {data.key && `${t('songs.key')}: ${data.key}`}
            </p>
          )}
          {data.link && (
            <a href={data.link} target="_blank" rel="noreferrer noopener" className="inline-flex items-center gap-1 text-indigo-700 hover:underline">
              <ExternalLink size={15} /> {data.link}
            </a>
          )}
          {data.note && <p className="rounded-lg bg-amber-50 p-3 text-amber-900">{data.note}</p>}
          {data.lyrics && <pre className="overflow-x-auto rounded-lg bg-slate-50 p-3 font-mono text-[13px] leading-relaxed whitespace-pre-wrap">{data.lyrics}</pre>}
          <div>
            <p className="mb-1 font-medium text-slate-700">
              {t('songs.history')} ({data.playedOn.length}×)
            </p>
            {data.playedOn.length === 0 ? (
              <p className="text-slate-500">{t('songs.never')}</p>
            ) : (
              <div className="flex flex-wrap gap-1.5">
                {[...data.playedOn].reverse().map((d) => (
                  <span key={d} className="rounded-md bg-slate-100 px-2 py-0.5 text-xs text-slate-700 tabular-nums">
                    {formatDate(d)}
                  </span>
                ))}
              </div>
            )}
          </div>
        </div>
      )}
    </Modal>
  )
}

function SongForm({ id, onClose }: { id?: string; onClose: () => void }) {
  const { t } = useTranslation()
  const existing = useSong(id)
  const [form, setForm] = useState<SongInput | null>(id ? null : { name: '', author: null, key: null, link: null, note: null, lyrics: null })
  const value: SongInput | null =
    form ?? (existing.data ? { name: existing.data.name, author: existing.data.author, key: existing.data.key, link: existing.data.link, note: existing.data.note, lyrics: existing.data.lyrics } : null)

  const save = useApiMutation(
    (input: SongInput) => (id ? api.put(`/api/songs/${id}`, input) : api.post('/api/songs', input)),
    [['songs'], ['song', id]],
  )
  const set = (key: keyof SongInput, v: string) => setForm({ ...value!, [key]: v || null })

  return (
    <Modal
      wide
      title={id ? t('songs.edit') : t('songs.add')}
      onClose={onClose}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={!value?.name.trim() || save.isPending}
            onClick={async () => {
              await save.mutateAsync(value!)
              onClose()
            }}
          >
            {t('common.save')}
          </Button>
        </>
      }
    >
      {!value ? (
        <Spinner />
      ) : (
        <div className="space-y-3">
          <Field label={t('songs.name')}>
            <Input value={value.name} onChange={(e) => setForm({ ...value, name: e.target.value })} autoFocus />
          </Field>
          <div className="grid gap-3 sm:grid-cols-[1fr_8rem]">
            <Field label={t('songs.author')}>
              <Input value={value.author ?? ''} onChange={(e) => set('author', e.target.value)} />
            </Field>
            <Field label={t('songs.key')}>
              <Input value={value.key ?? ''} onChange={(e) => set('key', e.target.value)} />
            </Field>
          </div>
          <Field label={t('songs.link')}>
            <Input type="url" value={value.link ?? ''} onChange={(e) => set('link', e.target.value)} placeholder="https://" />
          </Field>
          <Field label={t('songs.note')}>
            <Input value={value.note ?? ''} onChange={(e) => set('note', e.target.value)} />
          </Field>
          <Field label={t('songs.lyrics')}>
            <Textarea rows={8} value={value.lyrics ?? ''} onChange={(e) => set('lyrics', e.target.value)} className="font-mono" />
          </Field>
          <ErrorMessage error={save.error} />
        </div>
      )}
    </Modal>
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
  }, [['songs']])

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
