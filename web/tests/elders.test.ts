import assert from 'node:assert/strict'
import { test } from 'node:test'
import type { ElderMeeting, ElderPerson } from '../src/api/types.ts'
import { formatMinutes, isFor, itemStarts, parseMinutes, sameWho, splitMeetings, whoLabel } from '../src/lib/elders.ts'

const meeting = (date: string): ElderMeeting => ({ id: date, date, startMinutes: 1200, items: [] })
const person = (id: string, firstName: string): ElderPerson => ({ id, firstName, lastName: 'X', nickname: null, shownAs: null, isElder: true, isArchived: false })

test('časy bodů navazují na sebe, bod bez délky nic neposune', () => {
  const starts = itemStarts(1200, [{ minutes: 5 }, { minutes: null }, { minutes: 50 }])
  assert.deepEqual(starts.map(formatMinutes), ['20:00', '20:05', '20:05', '20:55'])
  assert.equal(formatMinutes(1445), '00:05')
})

test('čas se čte jen platný', () => {
  assert.equal(parseMinutes('19:30'), 1170)
  assert.equal(parseMinutes('25:00'), null)
  assert.equal(parseMinutes(''), null)
})

test('aktuální je nejbližší setkání, dnešek se ještě počítá', () => {
  const { current, later, past } = splitMeetings(['2027-01-05', '2026-12-29', '2026-12-22', '2026-12-15'].map(meeting), '2026-12-29')
  assert.equal(current?.date, '2026-12-29')
  assert.deepEqual(later.map((m) => m.date), ['2027-01-05'])
  assert.deepEqual(past.map((m) => m.date), ['2026-12-22', '2026-12-15'])
  assert.equal(splitMeetings([meeting('2026-12-15')], '2026-12-29').current, undefined)
})

test('kdo: všichni, lidé i jen napsané jméno', () => {
  const people = new Map([person('1', 'Petr'), person('2', 'Jan')].map((p) => [p.id, p]))
  const label = (who: Parameters<typeof whoLabel>[0]) => whoLabel(who, people, 'Všichni', (p) => p.firstName)
  assert.equal(label({ everyone: true, personIds: [], text: null }), 'Všichni')
  assert.equal(label({ everyone: false, personIds: ['2', '1', 'neznámý'], text: 'soused' }), 'Jan, Petr, soused')
  assert.equal(isFor({ everyone: true, personIds: [], text: null }, '1'), true)
  assert.equal(isFor({ everyone: false, personIds: ['2'], text: null }, '1'), false)
  assert.equal(sameWho({ everyone: false, personIds: ['1'], text: null }, { everyone: false, personIds: ['1'], text: '' }), true)
})
