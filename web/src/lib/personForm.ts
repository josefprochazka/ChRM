import { z } from 'zod'
import type { PersonInput } from '../api/types'

// Ukázka: validace formuláře přes Zod + React Hook Form (server validuje znovu přes FluentValidation).
export const personSchema = z.object({
  firstName: z.string().trim().min(1, 'Povinné').max(100),
  lastName: z.string().trim().min(1, 'Povinné').max(100),
  email: z.union([z.email('Neplatný e-mail'), z.literal('')]),
  membershipStatus: z.enum(['Member', 'NonMember']),
  firstVisitOn: z.string(),
})

export type PersonFormValues = z.infer<typeof personSchema>

export const toPersonInput = (v: PersonFormValues): PersonInput => ({
  firstName: v.firstName,
  lastName: v.lastName,
  email: v.email || null,
  membershipStatus: v.membershipStatus,
  firstVisitOn: v.firstVisitOn || null,
})
