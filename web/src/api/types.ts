// Typy odpovídají DTO recordům v ChRM.Application.

export type MembershipStatus = 'Member' | 'NonMember'
export type DayOfWeek = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday'
export type Role = 'Admin' | 'Vedouci' | 'Clen'

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface Me {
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
}

export interface PersonListItem {
  id: string
  firstName: string
  lastName: string
  email: string | null
  membershipStatus: MembershipStatus
  firstVisitOn: string | null
  hasAccess: boolean
  isArchived: boolean
  services: ServiceTag[]
}

export interface PersonDetail {
  id: string
  firstName: string
  lastName: string
  email: string | null
  membershipStatus: MembershipStatus
  firstVisitOn: string | null
  hasAccess: boolean
  isArchived: boolean
  createdAt: string
  version: string
  services: { serviceTypeId: string; code: string; name: string; assignedOn: string }[]
  groups: { groupId: string; name: string; isLeader: boolean; joinedOn: string | null }[]
  caregivers: PersonRef[]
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
  lastName: string
  email: string | null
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
  members: { personId: string; firstName: string; lastName: string; membershipStatus: MembershipStatus; joinedOn: string }[]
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
  isArchived: boolean
  services: ServiceTag[]
  roles: Role[]
  account: { hasPassword: boolean; hasGoogleLogin: boolean; emailConfirmed: boolean; isLockedOut: boolean } | null
  permissions: string[]
  sections: string[]
}

export interface PermissionOverview {
  roles: { role: Role; permissions: { key: string; description: string }[] }[]
  sections: { section: string; serviceCode: string }[]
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
