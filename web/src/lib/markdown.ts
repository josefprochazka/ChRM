// Malý převod Markdownu od AI na bloky, které vykreslí React – nikdy se z toho nedělá HTML, takže v odpovědi nemůže být nic nebezpečného.

export type Inline = { text: string; style?: 'bold' | 'italic' }
export type Block = { type: 'heading'; content: Inline[] } | { type: 'paragraph'; content: Inline[] } | { type: 'list'; ordered: boolean; items: Inline[][] }

export function parseInline(text: string): Inline[] {
  return text
    .split(/(\*\*[^*]+\*\*|\*[^*\s][^*]*\*|(?<![\p{L}\p{N}])_[^_]+_(?![\p{L}\p{N}]))/u)
    .filter(Boolean)
    .map((part): Inline => {
      if (part.length > 4 && part.startsWith('**') && part.endsWith('**')) return { text: part.slice(2, -2), style: 'bold' }
      if (part.length > 2 && ((part.startsWith('*') && part.endsWith('*')) || (part.startsWith('_') && part.endsWith('_')))) return { text: part.slice(1, -1), style: 'italic' }
      return { text: part }
    })
}

export function parseMarkdown(source: string): Block[] {
  const blocks: Block[] = []
  let paragraph: string[] = []
  const flush = () => {
    if (paragraph.length) blocks.push({ type: 'paragraph', content: parseInline(paragraph.join(' ')) })
    paragraph = []
  }
  for (const raw of source.split('\n')) {
    const line = raw.trim()
    const heading = /^#{1,6}\s+(.+?)\s*#*$/.exec(line)
    const bullet = /^[-*•]\s+(.+)$/.exec(line)
    const numbered = /^\d+[.)]\s+(.+)$/.exec(line)
    if (!line || /^(-{3,}|\*{3,})$/.test(line)) flush()
    else if (heading) {
      flush()
      blocks.push({ type: 'heading', content: parseInline(heading[1]) })
    } else if (bullet || numbered) {
      flush()
      const last = blocks.at(-1)
      const item = parseInline((bullet ?? numbered)![1])
      if (last?.type === 'list' && last.ordered === !!numbered) last.items.push(item)
      else blocks.push({ type: 'list', ordered: !!numbered, items: [item] })
    } else paragraph.push(line)
  }
  flush()
  return blocks
}
