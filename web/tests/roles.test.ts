import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { builtInRoles, songBanRoles } from '../src/lib/roles.ts'

const read = (path: string) => readFileSync(new URL(path, import.meta.url), 'utf8')
const server = read('../../src/ChRM.Domain/Access/Roles.cs')
const wellKnown = read('../../src/ChRM.Domain/Services/ServiceKind.cs')
const constants = (source: string) => new Map([...source.matchAll(/public const string (\w+) = "([^"]+)"/g)].map((m) => [m[1], m[2]]))
const roleCodes = constants(server.slice(0, server.indexOf('class PlatformRoles')))
const list = (name: string) => server.match(new RegExp(`${name} \\{ get; \\} = \\[([^\\]]+)\\]`))![1].split(',').map((n) => roleCodes.get(n.trim())!)

test('web zná přesně ty role, které má server, ve stejném pořadí', () => {
  assert.deepEqual(builtInRoles.map((r) => r.role), [...list('Configurable'), 'Admin'])
  assert.deepEqual(new Set(builtInRoles.map((r) => r.role)), new Set(roleCodes.values()))
})

test('role plynoucí ze štítku sedí se serverem', () => {
  const tags = constants(wellKnown)
  const pairs = [...server.matchAll(/(\w+) => WellKnownServices\.(\w+),/g)].map((m) => [roleCodes.get(m[1]), tags.get(m[2])])
  assert.deepEqual(builtInRoles.filter((r) => r.tag).map((r) => [r.role, r.tag]), pairs)
})

test('štítek Nehrát vidí ve webu stejné role jako na serveru', () => {
  const rule = read('../../src/ChRM.Application/Songs/SongService.cs').match(/r is (.+?)\);/)![1]
  assert.deepEqual([...rule.matchAll(/Roles\.(\w+)/g)].map((m) => roleCodes.get(m[1])), songBanRoles)
})

test('každá role má název a popis v obou jazycích', () => {
  for (const language of ['cs', 'en']) {
    const texts = read(`../src/i18n/${language}.ts`)
    const names = texts.match(/\n {2}roles: \{(.+?)\}/s)![1]
    const hints = texts.match(/\n {4}roleHint: \{(.+?)\n {4}\}/s)![1]
    for (const { role } of builtInRoles) {
      assert.match(names, new RegExp(`\\b${role}: '`), `${language}: název ${role}`)
      assert.match(hints, new RegExp(`\\b${role}: '`), `${language}: popis ${role}`)
    }
  }
})
