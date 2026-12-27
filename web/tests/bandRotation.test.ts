import assert from 'node:assert/strict'
import { test } from 'node:test'
import { bandInCell, nextSundays, previewRotation, suggestOrder, withBand } from '../src/lib/bandRotation.ts'

test('další neděle začínají až po dnešku, i když je dnes neděle', () => {
  assert.deepEqual(nextSundays('2026-12-27', 2), ['2027-01-03', '2027-01-10'])
  assert.deepEqual(nextSundays('2026-12-28', 1), ['2027-01-03'])
})

test('náhled střídání jde dokola od zvolené neděle', () => {
  assert.deepEqual(
    previewRotation('2027-01-03', ['A', 'B', 'C'], 4).map((x) => `${x.date} ${x.band}`),
    ['2027-01-03 A', '2027-01-10 B', '2027-01-17 C', '2027-01-24 A'],
  )
  assert.deepEqual(previewRotation('2027-01-03', [], 4), [])
})

const member = (personId: string, firstName: string, isLeader = false) => ({ personId, firstName, isLeader })
const bands = [
  { id: 'A', name: 'Petr a Jana', members: [member('p', 'Petr', true), member('j', 'Jana')] },
  { id: 'B', name: 'Ranní kapela', members: [member('k', 'Kateřina', true), member('t', 'Tomáš')] },
  { id: 'C', name: 'Eva a Filip', members: [member('e', 'Eva', true)] },
]
const cell = (text: string | null, ...ids: string[]) => ({ text, people: ids.map((id) => ({ id })) })

test('kapela se v buňce pozná podle vedoucího, názvu i domáckých jmen', () => {
  assert.equal(bandInCell(cell(null, 'p'), bands), 'A')
  assert.equal(bandInCell(cell('Eva a Filip'), bands), 'C')
  assert.equal(bandInCell(cell('Katka + Tom'), bands), 'B')
  assert.equal(bandInCell(cell('Host'), bands), null)
  assert.equal(bandInCell(cell('Petr + Eva'), bands), null)
})

test('první v návrhu je kapela, která hrála nejdéle zpátky, nová jde na konec', () => {
  assert.deepEqual(suggestOrder(['C', 'A', 'B', null, 'A', 'C'], bands), ['B', 'A', 'C'])
  assert.deepEqual(suggestOrder(['C', 'A'], bands), ['C', 'A', 'B'])
})

test('u kapely ze střídání je vedoucí a v závorce název', () => {
  assert.equal(withBand(['Petr N.'], 'Petr a Jana'), 'Petr N. (Petr a Jana)')
  assert.equal(withBand([], 'Ranní kapela'), 'Ranní kapela')
})
