import { Extension } from '@tiptap/core'
import { Highlight } from '@tiptap/extension-highlight'
import { TaskItem, TaskList } from '@tiptap/extension-list'
import { TableCell, TableKit } from '@tiptap/extension-table'
import { TextAlign } from '@tiptap/extension-text-align'
import { Color, TextStyle } from '@tiptap/extension-text-style'
import { type Editor, useEditorState } from '@tiptap/react'
import { StarterKit } from '@tiptap/starter-kit'
import {
  AlignCenter,
  AlignLeft,
  AlignRight,
  Baseline,
  Bold,
  Highlighter,
  IndentDecrease,
  IndentIncrease,
  Italic,
  Link2,
  List,
  ListChecks,
  ListOrdered,
  PaintBucket,
  Redo2,
  RemoveFormatting,
  Strikethrough,
  Table,
  Trash2,
  Underline,
  Undo2,
} from 'lucide-react'
import { type ReactNode, useState } from 'react'
import { useTranslation } from 'react-i18next'
import i18n from '../i18n'
import { cx } from './ui'

const isColor = (value: unknown): value is string => typeof value === 'string' && /^(#[0-9a-f]{3,8}|rgba?\([\d., ]+\))$/i.test(value)

/** Buňka tabulky s barvou pozadí. */
const ColoredCell = TableCell.extend({
  addAttributes() {
    return {
      ...this.parent?.(),
      background: {
        default: null,
        parseHTML: (element: HTMLElement) => element.style.backgroundColor || null,
        renderHTML: ({ background }: Record<string, unknown>) => (isColor(background) ? { style: `background-color: ${background}` } : {}),
      },
    }
  },
})

/** Tab v seznamu odsazuje a nikdy neuteče z editoru; Ctrl+K vloží odkaz jako v Google Docs. */
const DocKeys = Extension.create({
  name: 'docKeys',
  priority: 10,
  addKeyboardShortcuts() {
    const inList = () => this.editor.isActive('listItem') || this.editor.isActive('taskItem')
    return {
      Tab: inList,
      'Shift-Tab': inList,
      'Mod-k': () => {
        askLink(this.editor)
        return true
      },
    }
  },
})

export const docExtensions = [
  StarterKit.configure({ heading: { levels: [1, 2, 3] }, link: { openOnClick: true, defaultProtocol: 'https' } }),
  TextStyle,
  Color,
  Highlight.configure({ multicolor: true }),
  TextAlign.configure({ types: ['heading', 'paragraph'] }),
  TaskList,
  TaskItem.configure({ nested: true }),
  TableKit.configure({ table: { resizable: true, cellMinWidth: 72 }, tableCell: false }),
  ColoredCell,
  DocKeys,
]



function askLink(editor: Editor) {
  const current = (editor.getAttributes('link').href as string | undefined) ?? ''
  const answer = prompt(i18n.t('doc.linkQuestion'), current)
  if (answer === null) return
  const chain = editor.chain().focus().extendMarkRange('link')
  const url = answer.trim()
  if (!url) return void chain.unsetLink().run()
  const href = /^[a-z][a-z0-9+.-]*:/i.test(url) ? url : `https://${url}`
  if (editor.state.selection.empty && !current) chain.insertContent({ type: 'text', text: url, marks: [{ type: 'link', attrs: { href } }] }).run()
  else chain.setLink({ href }).run()
}

const textColors = ['#0f172a', '#64748b', '#dc2626', '#ea580c', '#15803d', '#1b5e98', '#7c3aed']
const backColors = ['#fff2cc', '#fde2e2', '#d9f2e0', '#d0f0f2', '#d9ebfa', '#e9dffc', '#e2e8f0']

type Panel = 'text' | 'highlight' | 'cell' | null

/** Lišta jako v Google Docs. V tabulce se pod ní ukážou tlačítka pro řádky a sloupce. */
export function DocToolbar({ editor }: { editor: Editor }) {
  const { t } = useTranslation()
  const [panel, setPanel] = useState<Panel>(null)
  const s = useEditorState({
    editor,
    selector: ({ editor: e }) => ({
      block: e.isActive('heading', { level: 1 }) ? '1' : e.isActive('heading', { level: 2 }) ? '2' : e.isActive('heading', { level: 3 }) ? '3' : '0',
      bold: e.isActive('bold'),
      italic: e.isActive('italic'),
      underline: e.isActive('underline'),
      strike: e.isActive('strike'),
      link: e.isActive('link'),
      bullet: e.isActive('bulletList'),
      ordered: e.isActive('orderedList'),
      tasks: e.isActive('taskList'),
      center: e.isActive({ textAlign: 'center' }),
      right: e.isActive({ textAlign: 'right' }),
      list: e.isActive('listItem') || e.isActive('taskItem'),
      item: e.isActive('taskItem') ? 'taskItem' : 'listItem',
      table: e.isActive('table'),
      undo: e.can().undo(),
      redo: e.can().redo(),
    }),
  })
  const run = () => editor.chain().focus()
  const toggle = (next: Panel) => setPanel(panel === next ? null : next)
  const openPanel = panel === 'cell' && !s.table ? null : panel

  return (
    <div className="sticky top-14 z-20 border-b border-slate-200 bg-white/95 backdrop-blur print:hidden" role="toolbar" aria-label={t('doc.toolbar')}>
      <div className="flex items-center gap-0.5 overflow-x-auto px-2 py-1.5 lg:flex-wrap">
        <Tool label={t('doc.undo')} disabled={!s.undo} onClick={() => run().undo().run()} icon={<Undo2 size={17} />} />
        <Tool label={t('doc.redo')} disabled={!s.redo} onClick={() => run().redo().run()} icon={<Redo2 size={17} />} />
        <Gap />
        <select
          aria-label={t('doc.style')}
          value={s.block}
          onChange={(e) => {
            const level = Number(e.target.value)
            if (level === 0) run().setParagraph().run()
            else run().setHeading({ level: level as 1 | 2 | 3 }).run()
          }}
          className="h-9 shrink-0 rounded-md bg-transparent px-1.5 text-sm hover:bg-slate-100"
        >
          <option value="0">{t('doc.normal')}</option>
          {[1, 2, 3].map((level) => (
            <option key={level} value={level}>
              {t('doc.heading', { level })}
            </option>
          ))}
        </select>
        <Gap />
        <Tool label={t('doc.bold')} active={s.bold} onClick={() => run().toggleBold().run()} icon={<Bold size={17} />} />
        <Tool label={t('doc.italic')} active={s.italic} onClick={() => run().toggleItalic().run()} icon={<Italic size={17} />} />
        <Tool label={t('doc.underline')} active={s.underline} onClick={() => run().toggleUnderline().run()} icon={<Underline size={17} />} />
        <Tool label={t('doc.strike')} active={s.strike} onClick={() => run().toggleStrike().run()} icon={<Strikethrough size={17} />} />
        <Tool label={t('doc.textColor')} active={openPanel === 'text'} onClick={() => toggle('text')} icon={<Baseline size={17} />} />
        <Tool label={t('doc.highlight')} active={openPanel === 'highlight'} onClick={() => toggle('highlight')} icon={<Highlighter size={17} />} />
        <Tool label={t('doc.link')} active={s.link} onClick={() => askLink(editor)} icon={<Link2 size={17} />} />
        <Gap />
        <Tool label={t('doc.bullets')} active={s.bullet} onClick={() => run().toggleBulletList().run()} icon={<List size={17} />} />
        <Tool label={t('doc.numbers')} active={s.ordered} onClick={() => run().toggleOrderedList().run()} icon={<ListOrdered size={17} />} />
        <Tool label={t('doc.tasks')} active={s.tasks} onClick={() => run().toggleTaskList().run()} icon={<ListChecks size={17} />} />
        <Tool label={t('doc.outdent')} disabled={!s.list} onClick={() => run().liftListItem(s.item).run()} icon={<IndentDecrease size={17} />} />
        <Tool label={t('doc.indent')} disabled={!s.list} onClick={() => run().sinkListItem(s.item).run()} icon={<IndentIncrease size={17} />} />
        <Gap />
        <Tool label={t('doc.left')} active={!s.center && !s.right} onClick={() => run().setTextAlign('left').run()} icon={<AlignLeft size={17} />} />
        <Tool label={t('doc.center')} active={s.center} onClick={() => run().setTextAlign('center').run()} icon={<AlignCenter size={17} />} />
        <Tool label={t('doc.right')} active={s.right} onClick={() => run().setTextAlign('right').run()} icon={<AlignRight size={17} />} />
        <Gap />
        <Tool label={t('doc.table')} disabled={s.table} onClick={() => run().insertTable({ rows: 3, cols: 3, withHeaderRow: false }).run()} icon={<Table size={17} />} />
        <Tool label={t('doc.clear')} onClick={() => run().unsetAllMarks().setParagraph().run()} icon={<RemoveFormatting size={17} />} />
      </div>
      {openPanel && (
        <Swatches
          colors={openPanel === 'text' ? textColors : backColors}
          noneLabel={t('doc.noColor')}
          onPick={(color) => {
            if (openPanel === 'text') (color ? run().setColor(color) : run().unsetColor()).run()
            else if (openPanel === 'highlight') (color ? run().setHighlight({ color }) : run().unsetHighlight()).run()
            else run().setCellAttribute('background', color).run()
            setPanel(null)
          }}
        />
      )}
      {s.table && (
        <div className="flex items-center gap-1 overflow-x-auto border-t border-slate-100 px-2 py-1 text-xs">
          <TableTool onClick={() => run().addRowAfter().run()}>{t('doc.addRow')}</TableTool>
          <TableTool onClick={() => run().addColumnAfter().run()}>{t('doc.addColumn')}</TableTool>
          <TableTool onClick={() => run().deleteRow().run()}>{t('doc.deleteRow')}</TableTool>
          <TableTool onClick={() => run().deleteColumn().run()}>{t('doc.deleteColumn')}</TableTool>
          <TableTool onClick={() => run().mergeOrSplit().run()}>{t('doc.merge')}</TableTool>
          <TableTool onClick={() => toggle('cell')}>
            <PaintBucket size={14} /> {t('doc.cellColor')}
          </TableTool>
          <TableTool onClick={() => run().deleteTable().run()} danger>
            <Trash2 size={14} /> {t('doc.deleteTable')}
          </TableTool>
        </div>
      )}
    </div>
  )
}

const Gap = () => <span className="mx-1 h-5 w-px shrink-0 bg-slate-200" />

/** Klik na tlačítko nesmí sebrat výběr v textu, proto preventDefault na stisk. */
function Tool({ label, icon, active, disabled, onClick }: { label: string; icon: ReactNode; active?: boolean; disabled?: boolean; onClick: () => void }) {
  return (
    <button
      type="button"
      title={label}
      aria-label={label}
      aria-pressed={active}
      disabled={disabled}
      onMouseDown={(e) => e.preventDefault()}
      onClick={onClick}
      className={cx('flex h-9 w-9 shrink-0 items-center justify-center rounded-md disabled:opacity-30 lg:w-8', active ? 'bg-indigo-100 text-indigo-800' : 'text-slate-700 hover:bg-slate-100')}
    >
      {icon}
    </button>
  )
}

function TableTool({ children, danger, onClick }: { children: ReactNode; danger?: boolean; onClick: () => void }) {
  return (
    <button
      type="button"
      onMouseDown={(e) => e.preventDefault()}
      onClick={onClick}
      className={cx('inline-flex shrink-0 items-center gap-1 rounded-md px-2 py-1.5 whitespace-nowrap', danger ? 'text-rose-700 hover:bg-rose-50' : 'text-slate-700 hover:bg-slate-100')}
    >
      {children}
    </button>
  )
}

function Swatches({ colors, noneLabel, onPick }: { colors: string[]; noneLabel: string; onPick: (color: string | null) => void }) {
  return (
    <div className="flex items-center gap-2 overflow-x-auto border-t border-slate-100 px-3 py-2">
      {colors.map((color) => (
        <button
          key={color}
          type="button"
          aria-label={color}
          onMouseDown={(e) => e.preventDefault()}
          onClick={() => onPick(color)}
          className="h-7 w-7 shrink-0 rounded-full border border-slate-300"
          style={{ backgroundColor: color }}
        />
      ))}
      <TableTool onClick={() => onPick(null)}>{noneLabel}</TableTool>
    </div>
  )
}
