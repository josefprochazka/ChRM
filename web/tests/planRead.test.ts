import assert from 'node:assert/strict'
import { test } from 'node:test'
import { unreadBefore } from '../src/lib/planRead.ts'

const track = ['MAT.1', 'MAT.2', 'MAT.3', 'MAT.4', 'MAT.5']

test('bez označených kapitol se doplní všechny předchozí', () => {
  assert.deepEqual(unreadBefore(track, 'MAT.4', new Set()), ['MAT.1', 'MAT.2', 'MAT.3'])
})

test('doplní se jen k poslední přečtené, starší mezera zůstane', () => {
  assert.deepEqual(unreadBefore(track, 'MAT.5', new Set(['MAT.3'])), ['MAT.4'])
  assert.deepEqual(unreadBefore(track, 'MAT.5', new Set(['MAT.4'])), [])
})

test('první a neznámá kapitola nedoplní nic', () => {
  assert.deepEqual(unreadBefore(track, 'MAT.1', new Set()), [])
  assert.deepEqual(unreadBefore(track, 'GEN.1', new Set()), [])
})
