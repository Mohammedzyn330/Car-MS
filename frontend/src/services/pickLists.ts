import { z } from 'zod'
import { request } from './apiClient'
import { toQuery } from './resource'

/** Another record, shown by its name. */
export const referenceSchema = z.object({ id: z.number(), name: z.string() })
export type Reference = z.infer<typeof referenceSchema>

export type PickListKind = 'branches' | 'departments' | 'employees' | 'roles' | 'users'

export function loadPickList(kind: PickListKind, search: string, branchId?: number): Promise<Reference[]> {
  return request(`/api/pick-lists/${kind}?${toQuery({ search, branchId })}`, {
    parse: (body) => z.array(referenceSchema).parse(body),
  })
}
