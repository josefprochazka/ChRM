/**
 * Neoznačené kapitoly těsně před danou kapitolou, zpátky k poslední přečtené (v pořadí plánu, jen v jednom zákoně).
 * Starší mezera za přečtenou kapitolou zůstane: kdo ji jednou nechal schválně, tomu se už nedoplní.
 */
export function unreadBefore(track: readonly string[], chapter: string, read: ReadonlySet<string>): string[] {
  const end = track.indexOf(chapter)
  let start = end
  while (start > 0 && !read.has(track[start - 1])) start--
  return end < 0 ? [] : track.slice(start, end)
}
