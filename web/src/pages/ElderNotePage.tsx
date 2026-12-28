import { useQuery, useQueryClient } from '@tanstack/react-query'
import { EditorContent, useEditor } from '@tiptap/react'
import { ArrowLeft, Check, CloudAlert, Copy, LoaderCircle, Printer, Trash2 } from 'lucide-react'
import { useCallback, useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { api, ApiError } from '../api/client'
import type { ElderNote } from '../api/types'
import { useAppAbility } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { DocToolbar, docExtensions } from '../components/DocEditor'
import { Button, ErrorMessage, Spinner } from '../components/ui'
import { formatDateTime, fullName, todayIso } from '../lib/labels'
import { type DocNode, nextTitle, parseNote, uncheckAll } from '../lib/noteDoc'

type SaveState = 'saved' | 'dirty' | 'saving' | 'error' | 'conflict'

const saveDelay = 1000
const retryDelay = 5000

/** Jeden zápis ze staršovstva jako dokument: píše se rovnou do něj a ukládá se sám. */
export function ElderNotePage() {
  const { id } = useParams()
  const allowed = useAppAbility().can('read', 'Elders')
  // Občas se podívá, jestli zápis mezitím neupravil někdo jiný.
  const note = useQuery({
    queryKey: ['elder-note', id],
    queryFn: () => api.get<ElderNote>(`/api/elders/notes/${id}`),
    enabled: allowed,
    gcTime: 0,
    refetchInterval: 15_000,
  })

  return (
    <RequireAbility allowed={allowed}>
      {note.isLoading && <Spinner />}
      {!note.data && <ErrorMessage error={note.error} />}
      {note.data && <NoteDocument key={note.data.id} note={note.data} />}
    </RequireAbility>
  )
}

function NoteDocument({ note }: { note: ElderNote }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [title, setTitle] = useState(note.title)
  const [meetingOn, setMeetingOn] = useState(note.meetingOn)
  const [state, setState] = useState<SaveState>('saved')
  const [error, setError] = useState<unknown>(null)
  const [broken, setBroken] = useState(false)

  // Ukládání běží mimo vykreslování: vždy jen jeden požadavek a vždy s nejnovějším textem.
  const revision = useRef(note.revision)
  const latest = useRef({ title: note.title, meetingOn: note.meetingOn, body: note.body })
  const dirty = useRef(false)
  const saving = useRef<Promise<void> | null>(null)
  const stopped = useRef(false)
  const timer = useRef<number | undefined>(undefined)

  const flush = useCallback(async function save(): Promise<void> {
    window.clearTimeout(timer.current)
    if (saving.current) {
      await saving.current
      return save()
    }
    if (!dirty.current || stopped.current) return
    // Bez nadpisu uložit nejde – počká se, až ho člověk dopíše.
    if (!latest.current.title.trim()) return
    dirty.current = false
    setState('saving')
    saving.current = (async () => {
      try {
        const saved = await api.put<{ revision: number }>(`/api/elders/notes/${note.id}`, { ...latest.current, revision: revision.current })
        revision.current = saved.revision
        setError(null)
        setState(dirty.current ? 'dirty' : 'saved')
        if (dirty.current) timer.current = window.setTimeout(() => void save(), saveDelay)
      } catch (e) {
        dirty.current = true
        if (e instanceof ApiError && e.status === 409) {
          stopped.current = true
          setState('conflict')
        } else {
          setError(e)
          setState('error')
          timer.current = window.setTimeout(() => void save(), retryDelay)
        }
      } finally {
        saving.current = null
      }
    })()
    await saving.current
  }, [note.id])

  const change = useCallback(
    (part: Partial<typeof latest.current>) => {
      latest.current = { ...latest.current, ...part }
      dirty.current = true
      if (stopped.current) return
      setState((now) => (now === 'saving' ? now : 'dirty'))
      window.clearTimeout(timer.current)
      timer.current = window.setTimeout(() => void flush(), saveDelay)
    },
    [flush],
  )

  const editor = useEditor({
    extensions: docExtensions,
    content: parseNote(note.body),
    enableContentCheck: true,
    // Dokument, kterému editor nerozumí, se nesmí přepsat prázdným.
    onContentError: () => {
      stopped.current = true
      setBroken(true)
    },
    editorProps: { attributes: { class: 'doc', 'aria-label': t('elders.body') } },
    onUpdate: ({ editor: e }) => change({ body: JSON.stringify(e.getJSON()) }),
  })

  // Odchod ze stránky, zavření nebo přepnutí appky: uložit hned, nečekat.
  useEffect(() => {
    const onHide = () => document.visibilityState === 'hidden' && void flush()
    const onLeave = (e: BeforeUnloadEvent) => {
      if (dirty.current || saving.current) e.preventDefault()
    }
    document.addEventListener('visibilitychange', onHide)
    window.addEventListener('beforeunload', onLeave)
    return () => {
      document.removeEventListener('visibilitychange', onHide)
      window.removeEventListener('beforeunload', onLeave)
      void flush().finally(() => {
        window.clearTimeout(timer.current)
        void queryClient.invalidateQueries({ queryKey: ['elder-notes'] })
      })
    }
  }, [flush, queryClient])

  const load = useCallback(
    (next: ElderNote) => {
      revision.current = next.revision
      latest.current = { title: next.title, meetingOn: next.meetingOn, body: next.body }
      dirty.current = false
      stopped.current = false
      setTitle(next.title)
      setMeetingOn(next.meetingOn)
      editor?.commands.setContent(parseNote(next.body), { emitUpdate: false })
      setState('saved')
    },
    [editor],
  )

  // Zápis změnil někdo jiný a já nic rozepsaného nemám → rovnou ukázat novou verzi.
  useEffect(() => {
    if (note.revision > revision.current && !dirty.current && !saving.current) load(note)
  }, [note, load])

  const createCopy = async (keepText: boolean) => {
    await flush()
    const now = latest.current
    const body = keepText ? now.body : JSON.stringify(uncheckAll((editor?.getJSON() ?? parseNote(now.body)) as DocNode))
    const day = keepText ? now.meetingOn : todayIso()
    const copyTitle = keepText ? t('elders.myVersion', { title: now.title }).slice(0, 200) : nextTitle(now.title, day)
    try {
      const { id } = await api.post<{ id: string }>('/api/elders/notes', { meetingOn: day, title: copyTitle, body })
      if (keepText) dirty.current = false
      void navigate(`/elders/notes/${id}`)
    } catch (e) {
      setError(e)
    }
  }

  const remove = async () => {
    if (!confirm(t('elders.deleteConfirm'))) return
    window.clearTimeout(timer.current)
    await saving.current
    try {
      await api.delete(`/api/elders/notes/${note.id}`)
      stopped.current = true
      dirty.current = false
      void navigate('/elders/notes')
    } catch (e) {
      setError(e)
    }
  }

  return (
    <div className="mx-auto max-w-4xl">
      <div className="mb-3 flex flex-wrap items-center gap-2 print:hidden">
        <Link to="/elders/notes" className="inline-flex items-center gap-1 text-sm font-medium text-indigo-700 hover:underline">
          <ArrowLeft size={16} /> {t('elders.title')}
        </Link>
        <SaveInfo state={state} />
        <div className="ml-auto flex gap-1">
          <Button variant="ghost" onClick={() => void createCopy(false)}>
            <Copy size={16} /> {t('elders.copy')}
          </Button>
          <Button variant="ghost" className="px-2" title={t('elders.print')} aria-label={t('elders.print')} onClick={() => window.print()}>
            <Printer size={16} />
          </Button>
          <Button variant="ghost" className="px-2 text-rose-700 hover:bg-rose-50" title={t('elders.delete')} aria-label={t('elders.delete')} onClick={() => void remove()}>
            <Trash2 size={16} />
          </Button>
        </div>
      </div>
      {state === 'conflict' && (
        <div className="mb-3 rounded-lg bg-amber-50 p-3 text-sm text-amber-900 print:hidden">
          <p className="mb-2">{t('elders.conflict')}</p>
          <div className="flex flex-wrap gap-2">
            <Button onClick={() => void createCopy(true)}>{t('elders.keepMine')}</Button>
            <Button
              variant="secondary"
              onClick={async () => {
                try {
                  load(await api.get<ElderNote>(`/api/elders/notes/${note.id}`))
                } catch (e) {
                  setError(e)
                }
              }}
            >
              {t('elders.loadTheirs')}
            </Button>
          </div>
        </div>
      )}
      {broken && <p className="mb-3 rounded-lg bg-rose-50 p-3 text-sm text-rose-800">{t('elders.broken')}</p>}
      <ErrorMessage error={error} />

      <article className="rounded-2xl border border-slate-200 bg-white shadow-sm print:border-0 print:shadow-none">
        {editor && !broken && <DocToolbar editor={editor} />}
        <div className="px-4 py-6 sm:px-12 sm:py-10 print:p-0">
          <input
            value={title}
            maxLength={200}
            aria-label={t('elders.noteTitle')}
            placeholder={t('elders.titlePlaceholder')}
            onChange={(e) => {
              setTitle(e.target.value)
              change({ title: e.target.value })
            }}
            onKeyDown={(e) => {
              if (e.key !== 'Enter') return
              e.preventDefault()
              editor?.commands.focus('start')
            }}
            className="w-full bg-transparent text-2xl font-bold placeholder:text-slate-300 focus:outline-none"
          />
          <div className="mb-6 flex flex-wrap items-center gap-x-3 text-sm text-slate-500">
            <input
              type="date"
              value={meetingOn}
              aria-label={t('elders.meetingOn')}
              onChange={(e) => {
                if (!e.target.value) return
                setMeetingOn(e.target.value)
                change({ meetingOn: e.target.value })
              }}
              className="bg-transparent focus:outline-none"
            />
            <span>{t('elders.author', { name: fullName(note.author) })}</span>
            {note.updatedAt && <span className="print:hidden">{t('elders.updated', { date: formatDateTime(note.updatedAt) })}</span>}
          </div>
          {!broken && <EditorContent editor={editor} />}
        </div>
      </article>
    </div>
  )
}

function SaveInfo({ state }: { state: SaveState }) {
  const { t } = useTranslation()
  const bad = state === 'error' || state === 'conflict'
  return (
    <span role="status" className={bad ? 'inline-flex items-center gap-1 text-sm text-rose-700' : 'inline-flex items-center gap-1 text-sm text-slate-500'}>
      {bad ? <CloudAlert size={15} /> : state === 'saved' ? <Check size={15} /> : <LoaderCircle size={15} className="animate-spin" />}
      {t(`elders.state.${state}`)}
    </span>
  )
}
