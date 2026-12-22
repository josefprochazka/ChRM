/** Najde v textu (např. v buňce rozpisu) názvy písní, ať se na ně dá kliknout. */

export interface NamedSong {
  id: string
  name: string
}

export interface TextPart {
  text: string
  songId?: string
}

/** Text bez diakritiky a interpunkce + pozice každého znaku v původním textu. */
function simplify(text: string): { value: string; at: number[] } {
  let value = ''
  const at: number[] = []
  for (let i = 0; i < text.length; i++) {
    const plain = text[i].normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase()
    const char = /^[\p{L}\p{N}]$/u.test(plain) ? plain : ' '
    if (char === ' ' && (value === '' || value.endsWith(' '))) continue
    value += char
    at.push(i)
  }
  return { value, at }
}

/** Je to sloupec rozpisu s písněmi? Jinde by krátké názvy („Cesta“, „Znovu“) chytaly obyčejná slova. */
export const isSongColumn = (name: string) => /pisn|pisen|song|chval/.test(simplify(name).value)

export function linkSongs(text: string, songs: NamedSong[]): TextPart[] {
  const { value, at } = simplify(text)
  const padded = ` ${value.trimEnd()} `
  const found: { start: number; end: number; id: string }[] = []
  const names = songs.map((s) => ({ id: s.id, key: simplify(s.name).value.trim() })).filter((s) => s.key)
  // Delší názvy první – „Svatý, svatý, svatý“ má přednost před „Svatý“.
  names.sort((a, b) => b.key.length - a.key.length)
  for (const { id, key } of names) {
    for (let from = 0; ; ) {
      const index = padded.indexOf(` ${key} `, from)
      if (index < 0) break
      const start = at[index]
      const end = at[index + key.length - 1] + 1
      if (!found.some((f) => start < f.end && end > f.start)) found.push({ start, end, id })
      from = index + key.length
    }
  }

  const parts: TextPart[] = []
  let position = 0
  for (const { start, end, id } of found.sort((a, b) => a.start - b.start)) {
    if (start > position) parts.push({ text: text.slice(position, start) })
    parts.push({ text: text.slice(start, end), songId: id })
    position = end
  }
  if (position < text.length) parts.push({ text: text.slice(position) })
  return parts
}
