import { z } from 'zod'
import { request } from './apiClient'
import { toQuery } from './resource'

/** Another record, shown by its name. */
export const referenceSchema = z.object({ id: z.number(), name: z.string() })
export type Reference = z.infer<typeof referenceSchema>

/** A choice the admin made, with a name in both languages. */
export const lookupSchema = z.object({ id: z.number(), nameEn: z.string(), nameAr: z.string() })
export type Lookup = z.infer<typeof lookupSchema>

export function toReference({ id, nameEn, nameAr }: Lookup, language: string): Reference {
  return { id, name: language === 'ar' ? nameAr : nameEn }
}

const pickItemSchema = referenceSchema.extend({
  branchId: z.number().optional(), // Of an employee.
  requiresLastDay: z.boolean().optional(), // Of an assignment type.
})
export type PickItem = z.infer<typeof pickItemSchema>

export type PickListKind =
  | 'branches' | 'departments' | 'employees' | 'roles' | 'users' | 'vehicle-types' | 'companies' | 'vehicle-assignment-types'
  | 'expense-category-groups'

export function loadPickList(
  kind: PickListKind, search: string, language: string, branchId?: number,
): Promise<PickItem[]> {
  const item = z.union([pickItemSchema, lookupSchema
      .extend({ requiresLastDay: z.boolean().optional() })
      .transform(({ requiresLastDay, ...lookup }) => ({ ...toReference(lookup, language), requiresLastDay }))])
  return request(`/api/pick-lists/${kind}?${toQuery({ search, branchId })}`, {
    parse: (body) => z.array(item).parse(body),
  })
}
