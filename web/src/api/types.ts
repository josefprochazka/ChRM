// Typy odpovídají DTO recordům v ChRM.Application.

export type MembershipStatus = 'Member' | 'NonMember'
export type DayOfWeek = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday'
/** Role v kostele. Nečlen a služebník se nepřidělují, plynou samy. Vedoucí není role, ale označení (viz Team). */
export type BuiltInRole = 'Neclen' | 'Clen' | 'Hudebnik' | 'Sluzba' | 'Starsi' | 'Admin'

/** Služba (vítač…), nebo vedení (starší, vedoucí kapely…). */
export type ServiceKind = 'Service' | 'Leadership' | 'Role'

/** Vestavěná role, nebo kód vlastní role kostela („role-…“). */
export type Role = BuiltInRole | `role-${string}`

/** Moduly kostela – admin zapíná jen to, co sbor používá. */
export type ChurchModule = 'schedule' | 'songs' | 'bands' | 'people' | 'groups' | 'elders'
export const allModules: ChurchModule[] = ['schedule', 'songs', 'bands', 'people', 'groups', 'elders']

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
  modules: ChurchModule[]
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
}

export interface ServiceTag {
  id: string
  code: string
  name: string
  kind: ServiceKind
  color: string
}

/** Skupina na stránce „Kdo je kdo“. */
/** Skupina v „Kdo je kdo“. Bez id = vestavěná role (kód je název role), lidé v ní plynou z rolí a služeb. */
export interface Team extends Omit<ServiceTag, 'id'> {
  id: string | null
  people: PersonRef[]
}

export interface PersonListItem {
  id: string
  firstName: string
  lastName: string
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
  members: { personId: string; firstName: string; lastName: string; membershipStatus: MembershipStatus | null; joinedOn: string | null }[]
}

export interface GroupInput {
  name: string
  description: string | null
  meetingDay: DayOfWeek | null
  leaderPersonId: string
}

export interface WeekAttendance {
  groupId: string
  weekStart: string
  rows: { personId: string; firstName: string; lastName: string; present: boolean | null }[]
}

export interface AttendanceOverview {
  groupId: string
  weeks: string[]
  people: { personId: string; firstName: string; lastName: string; weeks: (boolean | null)[]; presentCount: number }[]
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
  email: string | null
  membershipStatus: MembershipStatus
  hasAccess: boolean
  hasAccount: boolean
  isArchived: boolean
  services: ServiceTag[]
  roles: Role[]
  account: { hasPassword: boolean; hasGoogleLogin: boolean; emailConfirmed: boolean; isLockedOut: boolean } | null
  permissions: string[]
  sections: string[]
}

export interface PermissionInfo {
  key: string
  description: string
  module: ChurchModule | null
  /** Smí ho mít jen správce. */
  adminOnly: boolean
  /** Zapne se spolu s ním. */
  requires: string[]
  /** Vypnuté moduly, bez kterých nefunguje. */
  missingModules: ChurchModule[]
}

export interface PermissionOverview {
  permissions: PermissionInfo[]
  roles: { role: Role; name: string | null; isEditable: boolean; isCustom: boolean; permissions: string[] }[]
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

export interface ForumTopicListItem {
  id: string
  title: string
  author: PersonRef
  createdAt: string
  lastActivityAt: string
  replyCount: number
}

export interface ForumTopic {
  id: string
  title: string
  body: string
  author: PersonRef
  createdAt: string
  replies: { id: string; body: string; author: PersonRef; createdAt: string }[]
}

export interface ElderNote {
  id: string
  meetingOn: string
  title: string
  body: string
  author: PersonRef
  createdAt: string
  updatedAt: string | null
}

export interface ChurchSettings {
  id: string
  name: string
  city: string | null
  inviteCode: string
  pendingRequests: number
  createdAt: string
  modules: ChurchModule[]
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
}

export interface ScheduleSong {
  id: string
  name: string
}

export interface SchedulePerson {
  id: string
  firstName: string
  lastName: string
  /** Přezdívky oddělené čárkou, první se ukazuje v rozpisu. */
  nickname: string | null
  declined: boolean
}

export interface ScheduleCell {
  columnId: string
  text: string | null
  people: SchedulePerson[]
  /** Buňka je ze zápisu písní (stejná data jako v Písních). */
  fromSongs: boolean
  songs: ScheduleSong[]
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
  /** Kdy sloužím s kapelou: v těchto sloupcích je zapsaný některý z těchto vedoucích. */
  myBands: { columnIds: string[]; leaderIds: string[] }
}

export interface ScheduleCandidate {
  id: string
  firstName: string
  lastName: string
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
  canWithdraw: boolean
  with: PersonRef[]
  /** Název kapely, když v rozpisu nejsem já, ale její vedoucí. */
  band: string | null
}

export interface MySchedule {
  duties: MyDuty[]
  unavailableDates: string[]
  upcomingSundays: string[]
  openSlots: { date: string; columnId: string; columnName: string; color: string }[]
}

export interface ColumnInput {
  name: string
  hint: string | null
  color: string
  kind: ColumnKind
  serviceTypeId: string | null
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
  instrument: string | null
  isLeader: boolean
}

export interface Band {
  id: string
  name: string
  note: string | null
  members: BandMember[]
}