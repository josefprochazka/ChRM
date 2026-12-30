import assert from 'node:assert/strict'
import { test } from 'node:test'
import { chordsAboveToChordPro, hasChordsAbove, isChord, parseSong, songKey, transposeChord, songToText } from '../src/lib/chordpro.ts'
import { isSongColumn, linkSongs } from '../src/lib/songLinks.ts'

const all = (chords: string, semitones: number, key: string) => chords.split(' ').map((c) => transposeChord(c, semitones, key)).join(' ')

test('transpozice používá H/B a píše křížky nebo béčka podle cílové tóniny', () => {
  assert.equal(all('G D Emi C D/F#', 2, 'G'), 'A E F#mi D E/G#')
  assert.equal(all('G D Emi C', 4, 'G'), 'H F# G#mi E')
  assert.equal(all('G D Emi C', -2, 'G'), 'F C Dmi B')
  assert.equal(all('A E F#mi7 D', 1, 'A'), 'B F Gmi7 Eb')
  assert.equal(all('Ami F C G/H', 3, 'Ami'), 'Cmi Ab Eb B/D')
  assert.equal(transposeChord('Emaj7', 1, 'E'), 'Fmaj7')
})

test('transpozice tam a zpět vrátí stejné akordy a o oktávu se nic nemění', () => {
  for (const chord of ['C', 'F#mi7', 'Asus2/C#', 'H7', 'A(add2)', 'G/H']) {
    assert.equal(transposeChord(chord, 12, 'D'), chord)
    for (let i = 1; i < 12; i++) {
      const there = transposeChord(chord, i, 'D')
      assert.ok(isChord(there), there)
      assert.equal(transposeChord(transposeChord(there, -i, transposeChord('D', i, 'D')), 0), transposeChord(chord, 24, 'D'))
    }
  }
})

test('s capem se hrají akordy o tolik půltónů níž, i po transpozici', () => {
  assert.equal(all('D A Hmi G/H', 0 - 2, 'D'), 'C G Ami F/A')
  assert.equal(all('D A Hmi G', 2 - 4, 'D'), 'C G Ami F')
  assert.equal(all('C G Ami F', 0 - 3, 'C'), 'A E F#mi D')
})

test('poznámky v závorkách se netransponují', () => {
  assert.equal(transposeChord('jen poprvé', 2, 'G'), 'jen poprvé')
  assert.equal(parseSong('Jse[*jen poprvé]m')[0].lines[0].words[0][1].isNote, true)
})

test('rozbor drží slabiky jednoho slova pohromadě a neztratí text', () => {
  const [verse, chorus] = parseSong('{c: Sloka 1}\n\n[G]Ať pože[D]hnán je [Emi] [C]\n\n{c: Refrén}\n[G][D]Vše')
  assert.equal(verse.label, 'Sloka 1')
  assert.equal(chorus.label, 'Refrén')
  assert.equal(verse.lines.length, 1)
  const words = verse.lines[0].words
  assert.deepEqual(words[1].map((s) => [s.chord, s.text]), [[null, 'pože'], ['D', 'hnán ']])
  assert.equal(words.flat().map((s) => s.text).join(''), 'Ať požehnán je  ')
  assert.deepEqual(chorus.lines[0].words[0].map((s) => s.chord), ['G', 'D'])
})

test('tabulatura zůstane, jak je', () => {
  const [section] = parseSong('{sot}\nE|--0--2--|\n{eot}\n[E]Text')
  assert.deepEqual(section.lines.map((l) => l.kind), ['tab', 'lyrics'])
})

test('tónina se vezme z písně, jinak z prvního akordu', () => {
  assert.equal(songKey('Emi', '[G]a'), 'Emi')
  assert.equal(songKey(null, '[2x] [G]a'), 'G')
  assert.equal(songKey(null, 'bez akordů'), null)
})

test('akordy nad textem se převedou do závorek', () => {
  const above = '1. sloka\nG       D\nAť požehnán je Bůh\n\nC  F'
  assert.ok(hasChordsAbove(above))
  assert.equal(chordsAboveToChordPro(above), '1. sloka\n[G]Ať požeh[D]nán je Bůh\n\n[C] [F]')
  assert.ok(!hasChordsAbove('[G]Ať je\na e'))
  assert.ok(!hasChordsAbove('Obyčejný text\nbez akordů'))
})

test('názvy písní v rozpisu', () => {
  const songs = [
    { id: '1', name: 'Svatý' },
    { id: '2', name: 'Svatý, svatý, svatý' },
    { id: '3', name: 'Hle náš Bůh' },
    { id: '4', name: 'Ty´s řek' },
  ]
  assert.deepEqual(linkSongs('1) Hle, náš bůh (G)\nSvatý svatý svatý, Svatý', songs), [
    { text: '1) ' },
    { text: 'Hle, náš bůh', songId: '3' },
    { text: ' (G)\n' },
    { text: 'Svatý svatý svatý', songId: '2' },
    { text: ', ' },
    { text: 'Svatý', songId: '1' },
  ])
  assert.deepEqual(linkSongs("ty's rek", songs), [{ text: "ty's rek", songId: '4' }])
  assert.deepEqual(linkSongs('Nesvatý', songs), [{ text: 'Nesvatý' }])
  assert.deepEqual(linkSongs('', songs), [])
  assert.ok(isSongColumn('První píseň') && isSongColumn('Písně po kázání') && !isSongColumn('Kázání'))
})

test('kopírování textu písně', () => {
  const song = '{c: Sloka 1}\n[G]Ať pože[D]hnán je [Emi][C]Bůh\n\nbez akordů\n{c: Refrén}\n[G] [D]\n[A]Haleluja'
  assert.equal(songToText(song, { chords: false }), 'Sloka 1\nAť požehnán je Bůh\n\nbez akordů\n\nRefrén\nHaleluja')
  assert.equal(
    songToText(song, { chords: true, semitones: 2, key: 'G' }),
    'Sloka 1\nA      E       F#mi D\nAť požehnán je Bůh\n\nbez akordů\n\nRefrén\nA E\nH\nHaleluja',
  )
})
