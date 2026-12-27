/** Dokument editoru (ProseMirror JSON) – jen to, co tu potřebujeme. */
export interface DocNode {
  type: string
  attrs?: Record<string, unknown>
  content?: DocNode[]
  text?: string
  marks?: { type: string; attrs?: Record<string, unknown> }[]
}

export const emptyDoc: DocNode = { type: 'doc', content: [{ type: 'paragraph' }] }

/** Uložený text zápisu → dokument. Starší zápisy jsou obyčejný text, každý řádek je odstavec. */
export function parseNote(body: string): DocNode {
  if (body.startsWith('{')) {
    try {
      const doc = JSON.parse(body) as DocNode
      if (doc.type === 'doc') return doc
    } catch {
      // není to dokument, ale text začínající závorkou
    }
  }
  return { type: 'doc', content: body.split(/\r?\n/).map((line) => (line ? { type: 'paragraph', content: [{ type: 'text', text: line }] } : { type: 'paragraph' })) }
}

/** Kopie pro další schůzi: stejný obsah, jen všechna políčka odškrtnutá. */
export const uncheckAll = (node: DocNode): DocNode => ({
  ...node,
  ...(node.type === 'taskItem' ? { attrs: { ...node.attrs, checked: false } } : {}),
  ...(node.content ? { content: node.content.map(uncheckAll) } : {}),
})

/** „Zápis #089 | 15. 12. 2026“ → „Zápis #090 | 27. 12. 2026“ (den = RRRR-MM-DD). */
export function nextTitle(title: string, day: string): string {
  const [y, m, d] = day.split('-').map(Number)
  return title
    .replace(/#(\d+)/, (_, n: string) => `#${String(Number(n) + 1).padStart(n.length, '0')}`)
    .replace(/\d{1,2}\.\s?\d{1,2}\.\s?\d{4}/, `${d}. ${m}. ${y}`)
}
