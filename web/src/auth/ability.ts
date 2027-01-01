import { AbilityBuilder, createMongoAbility, type ForcedSubject, type MongoAbility } from '@casl/ability'
import type { ChurchMe } from '../api/types'

// Ukázka: řízení viditelnosti UI přes CASL. Pravidla se NEpočítají na klientu – jen se překládají
// z oprávnění, která vrátil server (/api/account → otevřený kostel). Server kontroluje vše znovu, UI jen skrývá.

type Action = 'read' | 'readDetails' | 'manage' | 'import' | 'lead' | 'view' | 'edit' | 'setup' | 'readHidden'
type SubjectName = 'Person' | 'Group' | 'Note' | 'Care' | 'ServiceType' | 'Access' | 'Audit' | 'Section' | 'Schedule' | 'Church' | 'Elders' | 'Song' | 'Band' | 'Team' | 'all'

// Konkrétní objekty pro podmínky: skupinka podle id, sekce podle klíče.
type Subject =
  | SubjectName
  | (ForcedSubject<'Group'> & { id: string })
  | (ForcedSubject<'Section'> & { key: string })

export type AppAbility = MongoAbility<[Action, Subject]>

export function defineAbilityFor(me: ChurchMe | null): AppAbility {
  const { can, build } = new AbilityBuilder<AppAbility>(createMongoAbility)
  if (!me) return build()

  const has = (permission: string) => me.permissions.includes(permission)

  if (has('people.directory')) can('read', 'Person')
  if (has('people.details')) can('readDetails', 'Person')
  if (has('people.manage')) can('manage', 'Person')
  if (has('people.import')) can('import', 'Person')

  if (has('groups.read')) can('read', 'Group')
  if (has('groups.manage')) {
    can('manage', 'Group')
    can('lead', 'Group')
  } else if (has('groups.lead')) {
    // Vedoucí jen svých skupinek – podmínka se vyhodnotí nad konkrétní skupinkou.
    can('lead', 'Group', { id: { $in: me.ledGroupIds } })
  }

  if (has('notes.all')) can('read', 'Note')
  if (has('care.manage')) can('manage', 'Care')
  if (has('servicetypes.manage')) can('manage', 'ServiceType')
  if (has('access.manage')) can('manage', 'Access')
  if (has('audit.read')) can('read', 'Audit')
  if (has('schedule.read')) can('read', 'Schedule')
  if (has('schedule.edit')) can('edit', 'Schedule')
  if (has('schedule.setup')) can('setup', 'Schedule')
  if (has('church.manage')) can('manage', 'Church')
  if (has('elders.notes')) can('read', 'Elders')
  if (has('songs.read')) can('read', 'Song')
  if (has('songs.hidden')) can('readHidden', 'Song')
  if (has('songs.edit')) can('edit', 'Song')
  if (has('teams.read')) can('read', 'Team')
  if (has('bands.read')) can('read', 'Band')
  if (has('bands.manage')) can('manage', 'Band')

  // Sekce podle služby (např. hudební sekce jen pro hudebníky).
  can('view', 'Section', { key: { $in: me.sections } })

  return build()
}
