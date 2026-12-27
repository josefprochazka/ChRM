import { AArrowDown, AArrowUp, Archive, ArrowLeft, Ban, ExternalLink, Minus, Pencil, Plus, RotateCcw } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { api } from '../api/client'
import { useApiMutation, useSong } from '../api/hooks'
import { useCanSeeSongBans } from '../auth/abilityHooks'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { SongForm } from '../components/SongForm'
import { SongText } from '../components/SongText'
import { Badge, Button, Card, CopyButton, ErrorMessage, PageHeader, Spinner, Toggle } from '../components/ui'
import { songKey, songToText, transposeChord } from '../lib/chordpro'
import { formatDate } from '../lib/labels'

const MIN_FONT = 12
const MAX_FONT = 32

/** Číslo uložené v prohlížeči (velikost písma, transpozice) – každý si to nastaví po svém. */
function useStoredNumber(key: string, fallback: number): [number, (value: number) => void] {
  const read = () => {
    const stored = localStorage.getItem(key)
    return stored !== null && Number.isFinite(Number(stored)) ? Number(stored) : fallback
  }
  const [state, setState] = useState({ key, value: read() })
  if (state.key !== key) setState({ key, value: read() })
  return [
    state.key === key ? state.value : read(),
    (value) => {
      setState({ key, value })
      if (value === fallback) localStorage.removeItem(key)
      else localStorage.setItem(key, String(value))
    },
  ]
}

/** Jedna píseň: text s akordy, transpozice, historie. Má vlastní adresu, aby na ni šlo odkázat odkudkoli. */
export function SongPage() {
  const { t } = useTranslation()
  const { id } = useParams()
  const ability = useAppAbility()
  const canRead = ability.can('read', 'Song')
  const canEdit = ability.can('edit', 'Song')
  const canBan = useCanSeeSongBans()
  const song = useSong(canRead ? id : undefined)
  const data = song.data
  const [editing, setEditing] = useState(false)
  const [semitones, setSemitones] = useStoredNumber(`chrm.song.transpose.${id}`, 0)
  const [fontSize, setFontSize] = useStoredNumber('chrm.song.font', 16)
  const [chords, setChords] = useStoredNumber('chrm.song.chords', 1)
  const setArchived = useApiMutation((archive: boolean) => api.post(`/api/songs/${id}/${archive ? 'archive' : 'restore'}`), [['songs'], ['song', id]])

  const setBanned = useApiMutation((banned: boolean) => api.put(`/api/songs/${id}/banned`, { banned }), [['songs'], ['song', id], ['schedule-songs']])

  const key = songKey(data?.key, data?.lyrics)
  const shift = (by: number) => setSemitones((semitones + by) % 12)

  return (
    <RequireAbility allowed={canRead}>
      <div className="mx-auto max-w-4xl">
        <Link to="/songs?tab=list" className="mb-2 inline-flex items-center gap-1 text-sm text-slate-500 hover:text-indigo-700">
          <ArrowLeft size={16} /> {t('songs.title')}
        </Link>
        {song.isLoading && <Spinner />}
        <ErrorMessage error={song.error ?? setArchived.error ?? setBanned.error} />
        {data && (
          <>
            <PageHeader
              title={data.name}
              subtitle={
                <>
                  {[data.author, data.note].filter(Boolean).join(' · ')} {data.isBanned && <Badge color="red">{t('songs.banned')}</Badge>} {data.isArchived && <Badge>{t('songs.archived')}</Badge>}
                </>
              }
              actions={
                canEdit && (
                  <Button onClick={() => setEditing(true)}>
                    <Pencil size={16} /> {t('common.edit')}
                  </Button>
                )
              }
            />

            {data.lyrics ? (
              <Card>
                <div className="mb-4 flex flex-wrap items-center gap-x-5 gap-y-2 border-b border-slate-100 pb-3 text-sm">
                  {key && chords === 1 && (
                    <div className="flex items-center gap-1">
                      <span className="mr-1 text-slate-600">{t('songs.key')}</span>
                      <Button variant="secondary" className="px-2" onClick={() => shift(-1)} aria-label={t('songs.transposeDown')} title={t('songs.transposeDown')}>
                        <Minus size={16} />
                      </Button>
                      <span className="min-w-12 text-center font-semibold text-indigo-700" aria-live="polite">
                        {transposeChord(key, semitones, key)}
                      </span>
                      <Button variant="secondary" className="px-2" onClick={() => shift(1)} aria-label={t('songs.transposeUp')} title={t('songs.transposeUp')}>
                        <Plus size={16} />
                      </Button>
                      {semitones !== 0 && (
                        <Button variant="ghost" className="px-2" onClick={() => setSemitones(0)}>
                          <RotateCcw size={15} /> {t('songs.originalKey', { key })}
                        </Button>
                      )}
                    </div>
                  )}
                  <div className="flex items-center gap-1">
                    <Button variant="secondary" className="px-2" disabled={fontSize <= MIN_FONT} onClick={() => setFontSize(fontSize - 2)} aria-label={t('songs.fontSmaller')} title={t('songs.fontSmaller')}>
                      <AArrowDown size={18} />
                    </Button>
                    <Button variant="secondary" className="px-2" disabled={fontSize >= MAX_FONT} onClick={() => setFontSize(fontSize + 2)} aria-label={t('songs.fontLarger')} title={t('songs.fontLarger')}>
                      <AArrowUp size={18} />
                    </Button>
                  </div>
                  <Toggle checked={chords === 1} onChange={(on) => setChords(on ? 1 : 0)} label={t('songs.chords')} />
                  <div className="flex flex-wrap gap-2 sm:ml-auto">
                    <CopyButton text={songToText(data.lyrics, { chords: false })} label={t('songs.copyText')} />
                    {key && <CopyButton text={songToText(data.lyrics, { chords: true, semitones, key })} label={t('songs.copyChords')} />}
                  </div>
                </div>
                <SongText text={data.lyrics} songKey={key} semitones={semitones} showChords={chords === 1} fontSize={fontSize} />
              </Card>
            ) : (
              <Card>
                <p className="mb-3 text-sm text-slate-600">{t('songs.noLyrics')}</p>
                {canEdit && (
                  <Button onClick={() => setEditing(true)}>
                    <Plus size={16} /> {t('songs.addLyrics')}
                  </Button>
                )}
              </Card>
            )}

            <Card className="mt-4" title={`${t('songs.history')} (${data.playedOn.length}×)`}>
              {data.link && (
                <a href={data.link} target="_blank" rel="noreferrer noopener" className="mb-3 flex items-center gap-1 text-sm break-all text-indigo-700 hover:underline">
                  <ExternalLink size={15} className="shrink-0" /> {data.link}
                </a>
              )}
              {data.playedOn.length === 0 ? (
                <p className="text-sm text-slate-500">{t('songs.never')}</p>
              ) : (
                <div className="flex flex-wrap gap-1.5">
                  {[...data.playedOn].reverse().map((d) => (
                    <span key={d} className="rounded-md bg-slate-100 px-2 py-0.5 text-xs text-slate-700 tabular-nums">
                      {formatDate(d)}
                    </span>
                  ))}
                </div>
              )}
            </Card>

            <div className="mt-4 flex flex-wrap justify-end gap-2">
              {canBan && (
                <Button variant="ghost" className={data.isBanned ? undefined : 'text-rose-700 hover:bg-rose-50'} disabled={setBanned.isPending} onClick={() => setBanned.mutate(!data.isBanned)}>
                  <Ban size={16} /> {t(data.isBanned ? 'songs.unban' : 'songs.ban')}
                </Button>
              )}
              {canEdit && (
                <Button variant="ghost" disabled={setArchived.isPending} onClick={() => setArchived.mutate(!data.isArchived)}>
                  {data.isArchived ? <RotateCcw size={16} /> : <Archive size={16} />}
                  {data.isArchived ? t('songs.restore') : t('songs.archive')}
                </Button>
              )}
            </div>
          </>
        )}
      </div>
      {editing && <SongForm id={id} onClose={() => setEditing(false)} />}
    </RequireAbility>
  )
}
