import { useEffect, useRef, useState } from 'react'
import { cx } from './ui'

/**
 * Pole, které se ukládá samo: chvíli po dopsání a při odchodu z pole. Dokud v něm člověk píše (nebo se uložení nepovedlo),
 * nepřepíše mu text to, co mezitím přišlo ze serveru. Roste s textem.
 */
export function AutoText({ value, onSave, label, placeholder, className, multiline = true }: {
  value: string | null
  onSave: (text: string) => Promise<unknown>
  label: string
  placeholder?: string
  className?: string
  multiline?: boolean
}) {
  const [draft, setDraft] = useState<string | null>(null)
  const [failed, setFailed] = useState(false)
  const saved = useRef(value ?? '')
  const timer = useRef<number | undefined>(undefined)
  const focused = useRef(false)

  useEffect(() => {
    saved.current = value ?? ''
  }, [value])
  useEffect(() => () => window.clearTimeout(timer.current), [])

  const save = async (text: string) => {
    window.clearTimeout(timer.current)
    if (text.trim() !== saved.current) {
      try {
        await onSave(text.trim())
        saved.current = text.trim()
        setFailed(false)
      } catch {
        setFailed(true) // text zůstane v poli, důvod ukáže stránka
        return
      }
    }
    if (!focused.current) setDraft((current) => (current === text ? null : current))
  }

  return (
    <textarea
      rows={1}
      value={draft ?? value ?? ''}
      aria-label={label}
      placeholder={placeholder}
      onFocus={() => (focused.current = true)}
      onChange={(e) => {
        const text = multiline ? e.target.value : e.target.value.replace(/\n/g, ' ')
        setDraft(text)
        window.clearTimeout(timer.current)
        timer.current = window.setTimeout(() => void save(text), 1200)
      }}
      onKeyDown={(e) => {
        if (!multiline && e.key === 'Enter') {
          e.preventDefault()
          e.currentTarget.blur()
        }
      }}
      onBlur={() => {
        focused.current = false
        if (draft !== null) void save(draft)
      }}
      className={cx(
        'field-sizing-content w-full resize-none rounded-md border border-transparent bg-transparent px-2 py-1 text-sm hover:border-slate-300 focus:border-indigo-500 focus:bg-white focus:ring-2 focus:ring-indigo-200 focus:outline-none',
        failed && 'border-rose-400 bg-rose-50',
        className,
      )}
    />
  )
}
