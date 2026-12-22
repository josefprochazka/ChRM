import { useMemo } from 'react'
import { parseSong, transposeChord, type Word } from '../lib/chordpro'
import { cx } from './ui'

/** Text písně s akordy nad slabikami. Slova se na konci řádku nelámou uprostřed, takže akord zůstane u své slabiky i na mobilu. */
export function SongText({ text, songKey, semitones = 0, showChords = true, fontSize = 16 }: { text: string; songKey?: string | null; semitones?: number; showChords?: boolean; fontSize?: number }) {
  const sections = useMemo(() => parseSong(text), [text])

  return (
    <div className="space-y-5 leading-snug text-slate-900" style={{ fontSize }}>
      {sections.map((section, i) => (
        <section key={i} className="break-inside-avoid">
          {section.label && <h3 className="mb-1 text-[0.8em] font-semibold text-emerald-700">{section.label}</h3>}
          {section.lines.map((line, j) => {
            if (line.kind === 'empty') return <div key={j} className="h-[0.8em]" />
            if (line.kind === 'tab') return showChords ? <pre key={j} className="overflow-x-auto font-mono text-[0.8em]">{line.raw}</pre> : null
            const hasChords = line.words.some((w) => w.some((s) => s.chord))
            if (!showChords || !hasChords) {
              const plain = line.words.flat().map((s) => s.text).join('')
              // Řádek jen s akordy (předehra) nemá bez akordů co ukázat.
              return plain.trim() ? <p key={j} className="whitespace-pre-wrap">{plain}</p> : null
            }
            return (
              <p key={j} className="flex flex-wrap items-end">
                {line.words.map((word, k) => (
                  <ChordWord key={k} word={word} semitones={semitones} songKey={songKey} />
                ))}
              </p>
            )
          })}
        </section>
      ))}
    </div>
  )
}

function ChordWord({ word, semitones, songKey }: { word: Word; semitones: number; songKey?: string | null }) {
  return (
    <span className="inline-flex items-end">
      {word.map((segment, i) => (
        <span key={i} className="inline-flex flex-col">
          {segment.chord && (
            <span className={cx('pr-[0.35em] text-[0.85em] whitespace-pre', segment.isNote ? 'text-slate-500 italic' : 'font-semibold text-indigo-700')}>
              {segment.isNote ? segment.chord : transposeChord(segment.chord, semitones, songKey)}
            </span>
          )}
          <span className="whitespace-pre">{segment.text || '\u200b'}</span>
        </span>
      ))}
    </span>
  )
}
