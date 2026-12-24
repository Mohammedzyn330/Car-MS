import { z } from 'zod'
import { request } from './apiClient'
import { blankToNull, type Row } from './resource'

/** Something that holds from one day to another, such as a role of a user. Dates look like 2026-12-31. */
export interface DatedRow extends Row {
  validFrom: string
  validTo: string | null
  /** The moment when someone stopped it by hand, maybe before the last day. */
  endedAt: string | null
  status: 'Active' | 'Upcoming' | 'Ended'
}

export interface PeriodInput {
  validFrom: string
  validTo?: string | null
}

export interface DatedResource<View extends DatedRow, Input extends PeriodInput> {
  list: (ownerId: number) => Promise<View[]>
  add: (ownerId: number, input: Input) => Promise<View>
  changeEnd: (ownerId: number, record: View, end: { validTo?: string | null; endNow: boolean }) => Promise<View>
}

export const period = {
  id: z.number(), rowVersion: z.string(), validFrom: z.string(), validTo: z.string().nullable(),
  endedAt: z.string().nullable(), status: z.enum(['Active', 'Upcoming', 'Ended']),
}

export function createDatedResource<View extends DatedRow, Input extends PeriodInput>(
  path: (ownerId: number) => string,
  schema: z.ZodType<View>,
): DatedResource<View, Input> {
  const parse = (body: unknown) => schema.parse(body)
  return {
    list: (ownerId) => request(path(ownerId), { parse: (body) => z.array(schema).parse(body) }),
    add: (ownerId, input) => request(path(ownerId), { method: 'POST', body: blankToNull(input), parse }),
    changeEnd: (ownerId, { id, rowVersion }, end) =>
      request(`${path(ownerId)}/${id}/end`, { method: 'PUT', body: { ...blankToNull(end), rowVersion }, parse }),
  }
}
