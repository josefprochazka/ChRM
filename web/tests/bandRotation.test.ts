import assert from 'node:assert/strict'
import { test } from 'node:test'
import { nextSundays, previewRotation } from '../src/lib/bandRotation.ts'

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
