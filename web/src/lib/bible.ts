export interface BibleBook {
  id: string
  name: string
  abbreviation: string
  isNewTestament: boolean
  chapters: number
}

export const splitChapter = (chapter: string): [string, number] => {
  const [book, number] = chapter.split('.')
  return [book, Number(number)]
}

/** „JHN“ = celá kniha, „JHN.3“ = kapitola. */
export const isWholeBook = (passage: string) => !passage.includes('.')

/** Kapitoly knihy od–do včetně. */
export const chapterRange = (book: string, from: number, to: number) => Array.from({ length: Math.max(0, to - from + 1) }, (_, i) => `${book}.${from + i}`)

/** Adresa čtečky. Bez tečky – cestu s tečkou server bere jako soubor a po obnovení stránky by ji nenašel. */
export const chapterPath = (chapter: string) => `/reading/${chapter.replace('.', '-')}`
export const chapterFromPath = (path: string) => path.replace('-', '.')

/** [16, 17, 18, 20] → ['16-18', '20'] */
export function verseRanges(verses: number[], dash = '-'): string[] {
  const sorted = [...new Set(verses)].sort((a, b) => a - b)
  const ranges: string[] = []
  for (let i = 0; i < sorted.length; i++) {
    const start = sorted[i]
    while (sorted[i + 1] === sorted[i] + 1) i++
    ranges.push(start === sorted[i] ? String(start) : `${start}${dash}${sorted[i]}`)
  }
  return ranges
}

/** Úsek pro server: „JHN.3“ (celá kapitola) nebo „JHN.3:16-18“. */
export const passageCode = (chapter: string, verses: number[] = []) => (verses.length ? `${chapter}:${verseRanges(verses).join(',')}` : chapter)

/** „Jan 3,16–18.20“, anglicky „John 3:16–18, 20“. */
export function passageLabel(passage: string, books: BibleBook[], language: 'cs' | 'en'): string {
  const [chapter, verses] = passage.split(':')
  if (isWholeBook(chapter)) return books.find((b) => b.id === chapter)?.name ?? chapter
  const [id, number] = splitChapter(chapter)
  const label = `${books.find((b) => b.id === id)?.name ?? id} ${number}`
  if (!verses) return label
  const list = verses.replaceAll('-', '–').split(',')
  return language === 'cs' ? `${label},${list.join('.')}` : `${label}:${list.join(', ')}`
}

/** „16-18,20“ → [16, 17, 18, 20] */
export const versesOf = (list: string): number[] =>
  list.split(',').flatMap((range) => {
    const [from, to = from] = range.split('-').map(Number)
    return Array.from({ length: to - from + 1 }, (_, i) => from + i)
  })

/** Klepnutí na verš: přidat, nebo ubrat. */
export const toggleVerse = (all: number[], verse: number) => (all.includes(verse) ? all.filter((n) => n !== verse) : [...all, verse])

/** Kapitola před a po (i přes hranici knihy). */
export function neighbours(chapter: string, books: BibleBook[]): { previous: string | null; next: string | null } {
  const [id, number] = splitChapter(chapter)
  const index = books.findIndex((b) => b.id === id)
  if (index < 0) return { previous: null, next: null }
  const before = books[index - 1]
  const after = books[index + 1]
  return {
    previous: number > 1 ? `${id}.${number - 1}` : before ? `${before.id}.${before.chapters}` : null,
    next: number < books[index].chapters ? `${id}.${number + 1}` : after ? `${after.id}.1` : null,
  }
}
