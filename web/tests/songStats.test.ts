import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type SongSort, type SongStat, type SortDirection, sortSongStats } from '../src/lib/songStats.ts'

const rows: SongStat[] = [
  { name: 'Nikdy', count: 0, last: '' },
  { name: 'Čas', count: 2, last: '2026-12-20' },
  { name: 'Cesta', count: 5, last: '2026-11-01' },
  { name: 'Archa', count: 2, last: '2026-12-27' },
]
const order = (sort: SongSort, direction: SortDirection) => sortSongStats(rows, (r) => r, sort, direction).map((r) => r.name)

test('písně podle posledního zpívání oběma směry, nikdy nezpívané na konci', () => {
  assert.deepEqual(order('last', 'desc'), ['Archa', 'Čas', 'Cesta', 'Nikdy'])
  assert.deepEqual(order('last', 'asc'), ['Cesta', 'Čas', 'Archa', 'Nikdy'])
})

test('písně podle počtu a abecedy oběma směry', () => {
  assert.deepEqual(order('count', 'desc'), ['Cesta', 'Archa', 'Čas', 'Nikdy'])
  assert.deepEqual(order('count', 'asc'), ['Nikdy', 'Archa', 'Čas', 'Cesta'])
  assert.deepEqual(order('alpha', 'asc'), ['Archa', 'Cesta', 'Čas', 'Nikdy'])
  assert.deepEqual(order('alpha', 'desc'), ['Nikdy', 'Čas', 'Cesta', 'Archa'])
})
