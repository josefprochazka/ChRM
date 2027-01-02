// Typy odpovídají DTO recordům v ChRM.Application.

export type MembershipStatus = 'Member' | 'NonMember'
export type DayOfWeek = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday'
/** Role v kostele. Seznam a pořadí: lib/roles.ts. Vedoucí není role, ale označení (viz Team). */
export type BuiltInRole = 'Neclen' | 'Clen' | 'Hudebnik' | 'VedouciKapely' | 'Sluzba' | 'Starsi' | 'Vikar' | 'Admin'

/** Služba (vítač…), nebo vedení (starší, vedoucí kapely…). */
export type ServiceKind = 'Service' | 'Leadership' | 'Role'

/** Vestavěná role, nebo kód vlastní role kostela („role-…“). */
export type Role = BuiltInRole | `role-${string}`

/** Část aplikace – nadpisy v „Co kdo smí“. */
export type PermissionArea = 'schedule' | 'songs' | 'bands' | 'people' | 'groups' | 'elders'

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/** Já v otevřeném kostele. */
export interface ChurchMe {
  churchId: string
  churchName: string
  personId: string
  firstName: string
  lastName: string
  email: string | null
  roles: Role[]
  permissions: string[]
  serviceCodes: string[]
  sections: string[]
  ledGroupIds: string[]
  memberGroupIds: string[]
  privacyNoticePending: boolean
  pendingJoinRequests: number
  pendingRoleRequests: number
  /** Co v tomhle kostele smí role vysvětlené v návodu. */
  roleGuide: Partial<Record<Role, string[]>>
  /** Moje štítky – služby, vedení i vlastní role kostela. */
  tags: ServiceTag[]
  nickname: string | null
  showNickname: boolean
  /** Potvrdil(a), že má všechny role – otázka na ně se už neukazuje. */
  rolesChecked: boolean
}

export interface MyChurch {
  id: string
  name: string
  city: string | null
  roles: Role[]
  isCurrent: boolean
}

/** Já jako účet + moje kostely + otevřený kostel. */
export interface Me {
  userId: string
  email: string
  firstName: string
  lastName: string
  language: 'cs' | 'en'
  isPlatformAdmin: boolean
  hasPassword: boolean
  hasGoogleLogin: boolean
  aiKey: { provider: string; hint: string } | null
  churches: MyChurch[]
  church: ChurchMe | null
}

export interface PersonRef {
  id: string
  firstName: string
  lastName: string
  /** Přezdívka, když se jí člověk nechává ukazovat ostatním. */
  shownAs?: string | null
}

export interface ServiceTag {
  id: string
  code: string
  name: string
  kind: ServiceKind
  color: string
}

/** Skupina na stránce „Role a štítky“. */
/** Skupina v „Role a štítky“. Bez id = vestavěná role (kód je název role), lidé v ní plynou z rolí a služeb. */
export interface Team extends Omit<ServiceTag, 'id'> {
  id: string | null
  people: PersonRef[]
}

export interface PersonListItem {
  id: string
  firstName: string
  lastName: string
  nickname: string | null
  email: string | null
  phone: string | null
  membershipStatus: MembershipStatus
  firstVisitOn: string | null
  hasAccess: boolean
  hasAccount: boolean
  isArchived: boolean
  services: ServiceTag[]
}

export interface PersonDetail {
  id: string
  firstName: string
  lastName: string
  email: string | null
  phone: string | null
  membershipStatus: MembershipStatus
  firstVisitOn: string | null
  hasAccess: boolean
  hasAccount: boolean
  roles: Role[]
  isArchived: boolean
  createdAt: string
  version: string
  services: { serviceTypeId: string; code: string; name: string; kind: ServiceKind; color: string; assignedOn: string }[]
  groups: { groupId: string; name: string; isLeader: boolean; joinedOn: string | null }[]
  caregivers: PersonRef[]
  nickname: string | null
}

export interface PersonFilter {
  search?: string
  membership?: MembershipStatus | ''
  serviceTypeId?: string
  groupId?: string
  hasAccess?: boolean | ''
  firstVisitFrom?: string
  includeArchived?: boolean
  page?: number
  pageSize?: number
}

export interface PersonInput {
  firstName: string
  lastName: string | null
  email: string | null
  phone: string | null
  membershipStatus: MembershipStatus
  firstVisitOn: string | null
}

export interface ServiceType {
  id: string
  code: string
  name: string
  description: string | null
  isActive: boolean
  peopleCount: number
  kind: ServiceKind
  color: string
}

export interface GroupListItem {
  id: string
  name: string
  description: string | null
  meetingDay: DayOfWeek | null
  leader: PersonRef
  memberCount: number
  isArchived: boolean
}

export interface GroupDetail {
  id: string
  name: string
  description: string | null
  meetingDay: DayOfWeek | null
  leader: PersonRef
  isArchived: boolean
  members: { personId: string; firstName: string; lastName: string; shownAs: string | null; membershipStatus: MembershipStatus | null; joinedOn: string | null }[]
}

export interface GroupInput {
  name: string
  description: string | null
  meetingDay: DayOfWeek | null
  leaderPersonId: string
}

export interface Note {
  id: string
  personId: string
  text: string
  author: PersonRef
  createdAt: string
  updatedAt: string | null
  canEdit: boolean
}

export interface CareAssignment {
  id: string
  personId: string
  caregiver: PersonRef
  assignedOn: string
  endedOn: string | null
}

export interface AdminUser {
  personId: string
  firstName: string
  lastName: string
  nickname: string | null
  email: string | null
  membershipStatus: MembershipStatus
  hasAccess: boolean
  hasAccount: boolean
  isArchived: boolean
  /** Kdy tu naposledy byl (s přesností na pár minut). */
  lastSeenAt: string | null
  services: ServiceTag[]
  roles: Role[]
  account: { hasPassword: boolean; hasGoogleLogin: boolean; emailConfirmed: boolean; isLockedOut: boolean } | null
  permissions: string[]
  sections: string[]
}

export interface PermissionInfo {
  key: string
  description: string
  area: PermissionArea | null
  /** Zapne se spolu s ním. */
  requires: string[]
  /** Jde dát jen těmto rolím; null = kterékoli. */
  onlyRoles: string[] | null
}

export interface PermissionOverview {
  permissions: PermissionInfo[]
  roles: { role: Role; name: string | null; isCustom: boolean; permissions: string[] }[]
  activeAdminCount: number
}

export interface AuditEntry {
  id: string
  occurredAt: string
  action: string
  actor: PersonRef | null
  target: PersonRef | null
  details: string | null
}

export type ImportRowStatus = 'Create' | 'Update' | 'Unchanged' | 'PossibleDuplicate' | 'DuplicateInFile' | 'Invalid'

export interface ImportResult {
  committed: boolean
  created: number
  updated: number
  unchanged: number
  skipped: number
  rows: { rowNumber: number; status: ImportRowStatus; name: string | null; message: string | null }[]
}

export interface GrantAccessResult {
  accountLinked: boolean
  invitationSent: boolean
}

// --- Kostel ---

export interface InviteInfo {
  churchName: string
  city: string | null
  isMember: boolean
  hasPendingRequest: boolean
}

export interface JoinResult {
  joined: boolean
  pending: boolean
}

/** O co si můžu říct: role Člen a štítky. */
export interface RoleOption {
  code: string
  name: string
  kind: ServiceKind
  color: string
  state: 'Free' | 'Pending' | 'Owned'
}

export interface RoleRequest {
  id: string
  personId: string
  firstName: string
  lastName: string
  nickname: string | null
  code: string
  name: string
  color: string
  createdAt: string
}

export interface JoinRequest {
  id: string
  firstName: string
  lastName: string
  email: string
  message: string | null
  createdAt: string
  suggestedPerson: { personId: string; firstName: string; lastName: string; byEmail: boolean; claimed: boolean } | null
}

/** „Nejste to vy?“ – jméno a iniciála příjmení osoby ze seznamu. */
export interface PersonSuggestion {
  personId: string
  displayName: string
}

export interface ChatMessage {
  id: string
  body: string
  author: PersonRef
  createdAt: string
  /** Jen v chatu u čtení Bible: k čemu zpráva je a v číslování které Bible. */
  passages: string[]
  translation: string | null
  /** Označení lidé; v textu je na jejich místě „@[id]“. */
  mentions: PersonRef[]
}

export interface Unread {
  count: number
  mentions: number
}

export interface ChatUnread {
  common: Unread
  bible: Unread
}

/** Od nejstarší zprávy po nejnovější. */
export interface ChatPage {
  messages: ChatMessage[]
  hasOlder: boolean
}

/** „Kdo“ ve staršovstvu: všichni, vybraní lidé, nebo jen napsané jméno. */
export interface ElderWho {
  everyone: boolean
  personIds: string[]
  text: string | null
}

export interface ElderPerson extends PersonRef {
  nickname: string | null
  /** Starší nebo vikář. */
  isElder: boolean
  isArchived: boolean
}

export interface ElderAgendaItem {
  id: string
  meetingId: string | null
  sortOrder: number
  topic: string | null
  who: ElderWho
  comment: string | null
  minutes: number | null
  done: boolean
  decision: string | null
}

export interface ElderMeeting {
  id: string
  date: string
  /** Minuty od půlnoci (20:00 = 1200). */
  startMinutes: number
  items: ElderAgendaItem[]
}

export interface ElderAgenda {
  meetings: ElderMeeting[]
  hasMore: boolean
  backlog: ElderAgendaItem[]
}

export type ElderCaseKind = 'Question' | 'Newcomer' | 'Lost'

export interface ElderCase {
  id: string
  kind: ElderCaseKind
  subject: ElderWho
  responsible: ElderWho
  step1: ElderWho
  step2: ElderWho
  step3: ElderWho
  note: string | null
}

export interface ElderTask {
  id: string
  date: string
  who: ElderWho
  text: string
  note: string | null
  done: boolean
}

export interface ElderImportResult {
  committed: boolean
  meetings: number
  items: number
  topics: number
  cases: number
  tasks: number
  skipped: number
  unknownNames: string[]
  warnings: string[]
}

export interface ElderNoteListItem {
  id: string
  meetingOn: string
  title: string
  author: PersonRef
  createdAt: string
  updatedAt: string | null
}

export interface ElderNote extends ElderNoteListItem {
  body: string
  /** Posílá se zpátky při uložení, ať se nepřepíše cizí změna. */
  revision: number
}

export interface ChurchSettings {
  id: string
  name: string
  city: string | null
  inviteCode: string
  pendingRequests: number
  createdAt: string
}

// --- Rozpis ---

export type ColumnKind = 'People' | 'Text'

export interface ScheduleColumn {
  id: string
  name: string
  hint: string | null
  color: string
  kind: ColumnKind
  sortOrder: number
  serviceTypeId: string | null
  serviceTypeName: string | null
  allowSelfSignup: boolean
  isActive: boolean
  entryCount: number
  /** Sloupec s písněmi: první, druhá, zbytek (po kázání). */
  songSlot: 'First' | 'Second' | 'Rest' | null
  /** Druhý štítek, ze kterého se vybírá (Starší nebo Vikář). */
  secondServiceTypeId: string | null
  secondServiceTypeName: string | null
  /** Pod seznamem je i „Přidat někoho jiného“. */
  allowOthers: boolean
}

export interface ScheduleSong {
  id: string
  name: string
  isBanned?: boolean
}

export interface SchedulePerson {
  id: string
  firstName: string
  lastName: string
  /** Přezdívky oddělené čárkou – podle nich se pozná jméno v textu buňky. */
  nickname: string | null
  shownAs: string | null
  declined: boolean
}

export interface ScheduleCell {
  columnId: string
  text: string | null
  people: SchedulePerson[]
  /** Buňka je ze zápisu písní (stejná data jako v Písních). */
  fromSongs: boolean
  songs: ScheduleSong[]
  /** Kapela dopočítaná podle střídání, v buňce nic zapsaného není. */
  bandId: string | null
}

export interface ScheduleDay {
  date: string
  title: string | null
  note: string | null
  isExtra: boolean
  cells: ScheduleCell[]
}

export interface Unavailability {
  personId: string
  date: string
  note: string | null
}

export interface Schedule {
  from: string
  to: string
  columns: ScheduleColumn[]
  days: ScheduleDay[]
  unavailability: Unavailability[]
  canEdit: boolean
  canSetup: boolean
  /** Kdy sloužím s kapelou: v těchto sloupcích je některý z těchto vedoucích, nebo tam vychází moje kapela. */
  myBands: { columnIds: string[]; leaderIds: string[]; bandIds: string[] }
  /** Smí plánovat a prohazovat kapely. */
  canSwapBands: boolean
  bandColumnId: string | null
}

export interface ScheduleCandidate {
  id: string
  firstName: string
  lastName: string
  nickname: string | null
  serviceTypeIds: string[]
  hasAccess: boolean
}

export interface MyDuty {
  date: string
  dayTitle: string | null
  columnId: string
  columnName: string
  color: string
  text: string | null
  declined: boolean
  with: PersonRef[]
  /** Název kapely, když v rozpisu nejsem já, ale její vedoucí. */
  band: string | null
}

export interface MySchedule {
  duties: MyDuty[]
  unavailableDates: string[]
  upcomingSundays: string[]
}

export interface ColumnInput {
  name: string
  hint: string | null
  color: string
  kind: ColumnKind
  serviceTypeId: string | null
  secondServiceTypeId: string | null
  allowOthers: boolean
  allowSelfSignup: boolean
  isActive: boolean
}

export interface ScheduleImportResult {
  committed: boolean
  days: number
  filledCells: number
  skippedCells: number
  unchangedCells: number
  matchedPeople: number
  songDays: number
  newPeople: string[]
  unknownNames: string[]
  columns: { header: string; columnName: string; isNew: boolean; isSkipped: boolean; kind: ColumnKind }[]
  changes: { date: string; column: string; old: string | null; new: string | null }[]
  warnings: string[]
  weekCells: { date: string; column: string; current: string | null; sheet: string | null; state: 'New' | 'Changed' | 'Same' | 'Kept' | 'Songs' }[]
}

// --- Platforma ---

export interface PlatformOverview {
  users: number
  churches: number
  items: { id: string; name: string; city: string | null; createdAt: string; isBlocked: boolean; membersWithAccess: number; peopleCount: number }[]
}

// --- Písně a kapely ---

export interface SongListItem {
  id: string
  name: string
  author: string | null
  key: string | null
  hasLyrics: boolean
  isArchived: boolean
  playedOn: string[]
  /** Po položkách k playedOn: kolikátá píseň dne to byla (0 = neznámé). */
  playPositions: number[]
  /** Nemá se hrát. Komu to nepřísluší vidět, tomu server pošle vždy false. */
  isBanned: boolean
}

export interface SongDetail {
  id: string
  name: string
  author: string | null
  key: string | null
  link: string | null
  note: string | null
  lyrics: string | null
  isArchived: boolean
  playedOn: string[]
  isBanned: boolean
}

export interface SongInput {
  name: string
  author: string | null
  key: string | null
  link: string | null
  note: string | null
  lyrics: string | null
}

export interface SongImportResult {
  songsCreated: number
  songsMatched: number
  playsAdded: number
  playsSkipped: number
  unknownReferences: number
}

export interface ChordProImportResult {
  created: number
  filled: number
  alreadyHadLyrics: string[]
  unreadable: string[]
}

export interface BandMember {
  personId: string
  firstName: string
  lastName: string
  shownAs: string | null
  instrument: string | null
  isLeader: boolean
}

export interface BandRotation {
  startsOn: string | null
  bands: { id: string; name: string }[]
  upcoming: { date: string; bandId: string; bandName: string }[]
}

export interface Band {
  id: string
  name: string
  note: string | null
  members: BandMember[]
}