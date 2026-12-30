import assert from 'node:assert/strict'
import { test } from 'node:test'
import { matchPeople, mentionQuery, splitMentions, toTokens } from '../src/lib/mentions.ts'

const id = (n: number) => `0000000${n}-0000-0000-0000-000000000000`
const jan = { id: id(1), firstName: 'Jan', lastName: '' }
const jana = { id: id(2), firstName: 'Jana', lastName: 'Šťastná' }
const pepik = { id: id(3), firstName: 'Josef', lastName: 'Malý', shownAs: 'Pepík' }
const people = [jan, jana, pepik]

test('rozepsané označení se pozná jen po mezeře nebo na začátku', () => {
  assert.equal(mentionQuery('@'), '')
  assert.equal(mentionQuery('Ahoj @jana š'), 'jana š')
  assert.equal(mentionQuery('jan@kostel'), null)
  assert.equal(mentionQuery('Ahoj'), null)
})

test('hledá bez háčků podle jména, příjmení i přezdívky', () => {
  assert.deepEqual(matchPeople(people, 'stas'), [jana])
  assert.deepEqual(matchPeople(people, 'pep'), [pepik])
  assert.deepEqual(matchPeople(people, 'josef m'), [pepik])
  assert.deepEqual(matchPeople(people, 'jana stastna '), [])
})

test('jméno se vymění za značku a zpátky, kratší jméno nesebere delší', () => {
  const body = toTokens('Ahoj @Jana Šťastná, @Jan a @Pepík! jan@Jan @Janek', people)
  assert.equal(body, `Ahoj @[${id(2)}], @[${id(1)}] a @[${id(3)}]! jan@Jan @Janek`)
  assert.equal(splitMentions(body, people).map((p) => p.text).join(''), 'Ahoj @Jana Šťastná, @Jan a @Pepík! jan@Jan @Janek')
  assert.equal(splitMentions(`@[${id(9)}]`, people)[0].text, '@?')
})

test('mezi dvěma stejnými jmény rozhodne vybraný', () => {
  const twin = { ...jan, id: id(4) }
  assert.equal(toTokens('@Jan', [jan, twin], { Jan: twin.id }), `@[${id(4)}]`)
})
