import assert from 'node:assert/strict'
import { test } from 'node:test'
import { nextTitle, parseNote, uncheckAll } from '../src/lib/noteDoc.ts'

test('starý zápis psaný jako text se otevře po odstavcích', () => {
  assert.deepEqual(parseNote('Ahoj\n\n{nic}'), {
    type: 'doc',
    content: [{ type: 'paragraph', content: [{ type: 'text', text: 'Ahoj' }] }, { type: 'paragraph' }, { type: 'paragraph', content: [{ type: 'text', text: '{nic}' }] }],
  })
  assert.equal(parseNote('{nic}').content?.[0].content?.[0].text, '{nic}')
})

test('uložený dokument se načte beze změny', () => {
  const doc = { type: 'doc', content: [{ type: 'heading', attrs: { level: 2 }, content: [{ type: 'text', text: 'I. Vize' }] }] }
  assert.deepEqual(parseNote(JSON.stringify(doc)), doc)
})

test('kopie zápisu má odškrtnutá políčka, další číslo a dnešní datum', () => {
  const item = (checked: boolean) => ({ type: 'doc', content: [{ type: 'taskList', content: [{ type: 'taskItem', attrs: { checked }, content: [{ type: 'paragraph' }] }] }] })
  assert.deepEqual(uncheckAll(item(true)), item(false))
  assert.equal(nextTitle('Zápis #089 | 15. 12. 2026', '2027-01-05'), 'Zápis #090 | 5. 1. 2027')
  assert.equal(nextTitle('Kostra', '2027-01-05'), 'Kostra')
})
