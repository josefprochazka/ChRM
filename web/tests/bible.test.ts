import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type BibleBook, chapterFromPath, chapterPath, chapterRange, neighbours, passageCode, passageLabel, versesOf } from '../src/lib/bible.ts'
import { parseMarkdown } from '../src/lib/markdown.ts'

const books: BibleBook[] = [
  { id: 'LUK', name: 'Lukáš', abbreviation: 'L', isNewTestament: true, chapters: 24 },
  { id: 'JHN', name: 'Jan', abbreviation: 'J', isNewTestament: true, chapters: 21 },
]

test('vybrané verše se složí do rozsahů bez ohledu na pořadí', () => {
  assert.equal(passageCode('JHN.3', [18, 16, 17, 20]), 'JHN.3:16-18,20')
  assert.equal(passageCode('JHN.3'), 'JHN.3')
  assert.deepEqual(versesOf('16-18,20'), [16, 17, 18, 20])
  assert.equal(passageLabel('JHN.3:16-18,20', books, 'cs'), 'Jan 3,16–18.20')
  assert.equal(passageLabel('JHN.3:16-18,20', books, 'en'), 'Jan 3:16–18, 20')
})

test('celá kniha a rozsah kapitol', () => {
  assert.equal(passageLabel('JHN', books, 'cs'), 'Jan')
  assert.deepEqual(chapterRange('JHN', 2, 4), ['JHN.2', 'JHN.3', 'JHN.4'])
  assert.deepEqual(chapterRange('JHN', 3, 3), ['JHN.3'])
})

test('adresa kapitoly nemá tečku a jde převést zpátky', () => {
  assert.equal(chapterPath('1CO.13'), '/reading/1CO-13')
  assert.equal(chapterFromPath('1CO-13'), '1CO.13')
})

test('další a předchozí kapitola přes hranici knihy', () => {
  assert.deepEqual(neighbours('JHN.1', books), { previous: 'LUK.24', next: 'JHN.2' })
  assert.deepEqual(neighbours('JHN.21', books), { previous: 'JHN.20', next: null })
})

test('markdown od AI: nadpisy, odrážky, tučně; HTML zůstane obyčejný text', () => {
  assert.deepEqual(parseMarkdown('### Úvod\nPrvní **důležitý**\nřádek\n\n- a\n- b\n1. c\n<b>x</b>'), [
    { type: 'heading', content: [{ text: 'Úvod' }] },
    { type: 'paragraph', content: [{ text: 'První ' }, { text: 'důležitý', style: 'bold' }, { text: ' řádek' }] },
    { type: 'list', ordered: false, items: [[{ text: 'a' }], [{ text: 'b' }]] },
    { type: 'list', ordered: true, items: [[{ text: 'c' }]] },
    { type: 'paragraph', content: [{ text: '<b>x</b>' }] },
  ])
})
