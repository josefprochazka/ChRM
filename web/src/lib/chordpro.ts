/**
 * Texty písní ve formátu ChordPro („[G]Ať pože[D]hnán“) – rozbor pro zobrazení a transpozice.
 * Zápis akordů je jednotný (stará se o to server, viz ChordNotation.cs): H = H, B = snížené H, moll „mi“.
 */

export interface Segment {
  chord: string | null
  /** Poznámka v závorce, která není akord („jen poprvé“) – netransponuje se. */
  isNote: boolean
  text: string
}

/** Slovo = díly, které se nesmí roztrhnout na konci řádku. */
export type Word = Segment[]

export interface SongLine {
  kind: 'lyrics' | 'tab' | 'empty'
  words: Word[]
  raw: string
}

export interface SongSection {
  label: string | null
  lines: SongLine[]
}

const SHARPS = ['C', 'C#', 'D', 'D#', 'E', 'F', 'F#', 'G', 'G#', 'A', 'A#', 'H']
const FLATS = ['C', 'Db', 'D', 'Eb', 'E', 'F', 'Gb', 'G', 'Ab', 'A', 'B', 'H']
const NATURAL: Record<string, number> = { C: 0, D: 2, E: 4, F: 5, G: 7, A: 9, B: 10, H: 11 }
/** Durové tóniny psané s béčky (F, B, Eb, Ab, Db). */
const FLAT_MAJOR_KEYS = new Set([5, 10, 3, 8, 1])

const CHORD = /^([A-H])(#|b)?((?:maj|min|mi|m|dim|aug|sus|add|[0-9]|[+#()-]|b(?=[0-9]))*)(?:\/([A-H])(#|b)?)?$/

const pitchOf = (letter: string, accidental?: string) => (NATURAL[letter] + (accidental === '#' ? 1 : accidental === 'b' ? 11 : 0)) % 12

export const isChord = (text: string) => CHORD.test(text)

/** Píše se tahle tónina s béčky? (moll podle své paralelní durové) */
function usesFlats(pitch: number, minor: boolean) {
  return FLAT_MAJOR_KEYS.has(minor ? (pitch + 3) % 12 : pitch)
}

/** Posune akord o půltóny. `key` je původní tónina písně – podle cílové tóniny se volí křížky, nebo béčka. */
export function transposeChord(chord: string, semitones: number, key?: string | null): string {
  const shift = ((semitones % 12) + 12) % 12
  const match = CHORD.exec(chord)
  if (!match || shift === 0) return chord
  const [, root, accidental, suffix, bass, bassAccidental] = match
  const tonic = CHORD.exec(key ?? '') ?? match
  const target = (pitchOf(tonic[1], tonic[2]) + shift) % 12
  const names = usesFlats(target, /^m(?!aj)/.test(tonic[3])) ? FLATS : SHARPS
  const move = (letter: string, acc?: string) => names[(pitchOf(letter, acc) + shift) % 12]
  return move(root, accidental) + suffix + (bass ? `/${move(bass, bassAccidental)}` : '')
}

function parseLine(raw: string): SongLine {
  const words: Word[] = []
  let word: Word = []
  const endWord = () => {
    if (word.length) words.push(word)
    word = []
  }

  // Dělí na [závorky] a text; text pak na slova i s mezerou za nimi.
  for (const part of raw.matchAll(/\[([^[\]]*)\]|[^[]+|\[/g)) {
    if (part[1] !== undefined) {
      const chord = part[1].trim().replace(/^\*/, '')
      if (chord) word.push({ chord, isNote: !isChord(chord), text: '' })
      continue
    }
    for (const piece of part[0].match(/\s+|\S+\s*/g) ?? []) {
      const last = word.at(-1)
      if (last?.chord && !last.text) last.text = piece
      else word.push({ chord: null, isNote: false, text: piece })
      if (/\s$/.test(piece)) endWord()
    }
  }
  endWord()
  return { kind: words.length ? 'lyrics' : 'empty', words, raw }
}

export function parseSong(text: string): SongSection[] {
  const sections: SongSection[] = []
  let current: SongSection = { label: null, lines: [] }
  let inTab = false
  const push = () => {
    while (current.lines.at(-1)?.kind === 'empty') current.lines.pop()
    if (current.label || current.lines.length) sections.push(current)
  }

  for (const raw of text.replace(/\r\n?/g, '\n').split('\n')) {
    const directive = /^\s*\{\s*([a-z_]+)\s*(?::\s*(.*?)\s*)?\}\s*$/i.exec(raw)
    if (directive) {
      const name = directive[1].toLowerCase()
      if (name === 'sot' || name === 'start_of_tab') inTab = true
      else if (name === 'eot' || name === 'end_of_tab') inTab = false
      else if (name === 'c' || name === 'comment') {
        push()
        current = { label: directive[2] ?? '', lines: [] }
      }
      continue
    }
    const line: SongLine = inTab || /^\s*[A-Ha-h]?\|[-\d|]/.test(raw) ? { kind: 'tab', words: [], raw } : parseLine(raw)
    if (line.kind !== 'empty' || current.lines.length) current.lines.push(line)
  }
  push()
  return sections
}

/** Píseň jako obyčejný text ke zkopírování – stejně, jak je na obrazovce: s akordy nad slabikami (i transponovanými), nebo jen slova. */
export function songToText(text: string, options: { chords: boolean; semitones?: number; key?: string | null }): string {
  const { chords, semitones = 0, key } = options
  return parseSong(text)
    .map((section) => {
      const lines = section.lines.flatMap((line) => {
        if (line.kind === 'empty') return ['']
        if (line.kind === 'tab') return chords ? [line.raw] : []
        let above = ''
        let words = ''
        for (const segment of line.words.flat()) {
          if (segment.chord) {
            const chord = segment.isNote ? segment.chord : transposeChord(segment.chord, semitones, key)
            // Dva akordy těsně u sebe se nesmí slít – druhý se kousek posune, slova zůstanou celá.
            above = `${above.padEnd(Math.max(words.length, above ? above.length + 1 : 0))}${chord}`
          }
          words += segment.text
        }
        return [chords ? above : '', words.trimEnd()].filter((l) => l.trim())
      })
      return [section.label, ...lines].filter((l) => l !== null && (l !== '' || lines.length > 0)).join('\n').trim()
    })
    .filter(Boolean)
    .join('\n\n')
}

/** Tónina písně: vyplněná, jinak první akord v textu. */
export function songKey(key: string | null | undefined, text: string | null | undefined): string | null {
  if (key && isChord(key)) return key
  for (const match of (text ?? '').matchAll(/\[([^[\]]*)\]/g)) if (isChord(match[1].trim())) return match[1].trim()
  return null
}

/** Volnější akord pro rozpoznání řádku s akordy při vkládání („Em“, „fis“, „A/cis“). */
const LOOSE_CHORD = /^[A-Ha-h](?:#|b|is|es|s(?!us))?(?:maj|min|mi|m|dim|aug|sus|add|[0-9]|[+#()-])*(?:\/[A-Ha-h](?:#|b|is|es|s)?)?$/
const isChordLine = (line: string) => line.trim() !== '' && line.trim().split(/\s+/).every((word) => LOOSE_CHORD.test(word))

/** Je v textu řádek s akordy nad slovy (a žádné závorky)? Pak se nabídne převod. */
export function hasChordsAbove(text: string): boolean {
  if (/\[[^[\]]+\]/.test(text)) return false
  const lines = text.split('\n')
  return lines.some((line, i) => isChordLine(line) && !!lines[i + 1]?.trim() && !isChordLine(lines[i + 1]))
}

/** „Akordy nad textem“ → ChordPro: každý akord se vloží do řádku pod ním na stejné místo. */
export function chordsAboveToChordPro(text: string): string {
  const lines = text.replace(/\r\n?/g, '\n').replace(/\t/g, '    ').split('\n')
  const result: string[] = []
  for (let i = 0; i < lines.length; i++) {
    if (!isChordLine(lines[i])) {
      result.push(lines[i])
      continue
    }
    const next = lines[i + 1]
    const chords = [...lines[i].matchAll(/\S+/g)]
    if (!next?.trim() || isChordLine(next)) {
      result.push(chords.map((c) => `[${c[0]}]`).join(' '))
      continue
    }
    let line = next.padEnd(chords.at(-1)!.index)
    for (const chord of chords.reverse()) line = `${line.slice(0, chord.index)}[${chord[0]}]${line.slice(chord.index)}`
    result.push(line)
    i++
  }
  return result.join('\n')
}
