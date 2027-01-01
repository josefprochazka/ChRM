import assert from 'node:assert/strict'
import { test } from 'node:test'
import { planYearOf, storedYear, storeYear, yearChoices } from '../src/lib/planYear.ts'

test('přelom roku: plán se mění v pondělí, kdy začíná první týden', () => {
  assert.equal(planYearOf('2027-01-01'), 2026)
  assert.equal(planYearOf('2027-01-03'), 2026)
  assert.equal(planYearOf('2027-01-04'), 2027)
  assert.equal(planYearOf('2025-12-29'), 2026)
  assert.equal(planYearOf('2027-07-15'), 2027)
})

test('uprostřed nabídky je rok z kalendáře', () => {
  assert.deepEqual(yearChoices('2027-01-01'), [2026, 2027, 2028])
  assert.deepEqual(yearChoices('2026-12-27'), [2025, 2026, 2027])
  assert.deepEqual(yearChoices('2025-12-29'), [2025, 2026, 2027])
})

test('vybraný rok se pamatuje, ale s novým plánem přestane platit', () => {
  const stored = storeYear('2027-01-01', 2027)
  assert.equal(storedYear(stored, '2027-01-02'), 2027)
  assert.equal(storedYear(stored, '2027-01-04'), null)
  assert.equal(storedYear(storeYear('2027-02-01', 2026), '2027-12-01'), 2026)
  assert.equal(storedYear(null, '2027-01-01'), null)
  assert.equal(storedYear('nesmysl', '2027-01-01'), null)
})
