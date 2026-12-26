import { Wand2 } from 'lucide-react'
import { useDeferredValue, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { useApiMutation, useSong } from '../api/hooks'
import type { SongInput } from '../api/types'
import { chordsAboveToChordPro, hasChordsAbove } from '../lib/chordpro'
import { SongText } from './SongText'
import { Button, ErrorMessage, Field, Input, Modal, Spinner, Textarea } from './ui'

const emptySong: SongInput = { name: '', author: null, key: null, link: null, note: null, lyrics: null }

/** Nová píseň / úprava písně: údaje, text s akordy a pod ním hned náhled. */
export function SongForm({ id, onClose, onSaved }: { id?: string; onClose: () => void; onSaved?: (id: string) => void }) {
  const { t } = useTranslation()
  const existing = useSong(id)
  const [form, setForm] = useState<SongInput | null>(id ? null : emptySong)
  const data = existing.data
  const value: SongInput | null =
    form ?? (data ? { name: data.name, author: data.author, key: data.key, link: data.link, note: data.note, lyrics: data.lyrics } : null)
  const preview = useDeferredValue(value?.lyrics ?? '')

  const save = useApiMutation(
    async (input: SongInput) => {
      if (!id) return (await api.post<{ id: string }>('/api/songs', input)).id
      await api.put(`/api/songs/${id}`, input)
      return id
    },
    [['songs'], ['song', id], ['schedule']],
  )
  const set = (key: keyof SongInput, v: string) => setForm({ ...value!, [key]: v || null })

  // Klik vedle okna nesmí zahodit rozepsaný text.
  const close = () => {
    if (form && form !== emptySong && !confirm(t('songs.discard'))) return
    onClose()
  }

  return (
    <Modal
      wide
      title={id ? t('songs.edit') : t('songs.add')}
      onClose={close}
      footer={
        <>
          <Button variant="secondary" onClick={close}>
            {t('common.cancel')}
          </Button>
          <Button
            disabled={!value?.name.trim() || save.isPending}
            onClick={async () => {
              const savedId = await save.mutateAsync(value!)
              onClose()
              onSaved?.(savedId)
            }}
          >
            {t('common.save')}
          </Button>
        </>
      }
    >
      {existing.error ? (
        <ErrorMessage error={existing.error} />
      ) : !value ? (
        <Spinner />
      ) : (
        <div className="space-y-3">
          <Field label={t('songs.name')}>
            <Input value={value.name} onChange={(e) => setForm({ ...value, name: e.target.value })} autoFocus={!id} />
          </Field>
          <div className="grid gap-3 sm:grid-cols-[1fr_8rem]">
            <Field label={t('songs.author')}>
              <Input value={value.author ?? ''} onChange={(e) => set('author', e.target.value)} />
            </Field>
            <Field label={t('songs.key')}>
              <Input value={value.key ?? ''} onChange={(e) => set('key', e.target.value)} />
            </Field>
          </div>
          <Field label={t('songs.lyrics')}>
            <Textarea
              rows={14}
              value={value.lyrics ?? ''}
              onChange={(e) => set('lyrics', e.target.value)}
              placeholder={'{c: Sloka 1}\n[G]Ať pože[D]hnán je Bůh'}
              spellCheck={false}
              autoCapitalize="off"
              className="font-mono text-[13px]"
            />
          </Field>
          <p className="text-xs text-slate-500">{t('songs.lyricsHelp')}</p>
          {hasChordsAbove(value.lyrics ?? '') && (
            <Button variant="secondary" onClick={() => set('lyrics', chordsAboveToChordPro(value.lyrics ?? ''))}>
              <Wand2 size={16} /> {t('songs.convertChords')}
            </Button>
          )}
          {preview.trim() && (
            <div>
              <p className="mb-1 text-sm font-medium text-slate-700">{t('songs.preview')}</p>
              <div className="rounded-lg border border-slate-200 bg-slate-50 p-3">
                <SongText text={preview} fontSize={14} />
              </div>
            </div>
          )}
          <Field label={t('songs.link')}>
            <Input type="url" value={value.link ?? ''} onChange={(e) => set('link', e.target.value)} placeholder="https://" />
          </Field>
          <Field label={t('songs.note')}>
            <Input value={value.note ?? ''} onChange={(e) => set('note', e.target.value)} />
          </Field>
          <ErrorMessage error={save.error} />
        </div>
      )}
    </Modal>
  )
}
