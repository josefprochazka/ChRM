import { z } from 'zod'
import type { PersonInput } from '../api/types'
import { t } from '../i18n'

// Ukázka: validace formuláře přes Zod + React Hook Form (server validuje znovu přes FluentValidation).
export const personSchema = z.object({
  firstName: z.string().trim().min(1, t('validation.required')).max(100),
  lastName: z.string().trim().max(100),
  email: z.union([z.email(t('validation.email')), z.literal('')]),
  phone: z.string().trim().max(30),
  nickname: z.string().trim().max(200).optional(),
  membershipStatus: z.enum(['Member', 'NonMember']),
  firstVisitOn: z.string(),
})

export type PersonFormValues = z.infer<typeof personSchema>

export const toPersonInput = (v: PersonFormValues): PersonInput => ({
  firstName: v.firstName,
  lastName: v.lastName || null,
  email: v.email || null,
  phone: v.phone || null,
  membershipStatus: v.membershipStatus,
  firstVisitOn: v.firstVisitOn || null,
})
