import { z } from 'zod'
import { request } from './apiClient'

export interface ListQuery {
  search?: string
  includeInactive?: boolean
  page: number
  pageSize: number
}

export interface Page<T> {
  items: T[]
  total: number
}

export interface Row {
  id: number
  /** Sent back with a change, so nobody overwrites the work of someone else. */
  rowVersion: string
}

export interface Resource<View extends Row, Input> {
  list: (query: ListQuery) => Promise<Page<View>>
  create: (input: Input) => Promise<View>
  update: (record: Row, input: Input) => Promise<View>
}

/** The four endpoints that every kind of master data has. */
export function createResource<View extends Row, Input extends object>(
  path: string,
  schema: z.ZodType<View>,
): Resource<View, Input> {
  const page = z.object({ items: z.array(schema), total: z.number() })
  const parse = (body: unknown) => schema.parse(body)

  return {
    list: (query) => request(`${path}?${toQuery({ ...query })}`, { parse: (body) => page.parse(body) }),
    create: (input) => request(path, { method: 'POST', body: blankToNull(input), parse }),
    update: ({ id, rowVersion }, input) =>
      request(`${path}/${id}`, { method: 'PUT', body: { ...blankToNull(input), rowVersion }, parse }),
  }
}

export function toQuery(values: Record<string, string | number | boolean | null | undefined>): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(values)) {
    if (value !== undefined && value !== null && value !== '') query.set(key, String(value))
  }
  return query.toString()
}

/** An empty text box means "no value". */
export function blankToNull(input: object): object {
  return Object.fromEntries(
    Object.entries(input).map(([key, value]: [string, unknown]) => [
      key,
      value === undefined || (typeof value === 'string' && value.trim() === '') ? null : value,
    ]),
  )
}
