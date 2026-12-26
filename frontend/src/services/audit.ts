import { z } from 'zod'
import { request } from './apiClient'
import { toQuery } from './resource'

export const auditActions = ['Added', 'Changed', 'Removed', 'SignedIn', 'SignInFailed', 'SignedOut', 'Opened'] as const

const values = z.record(z.string(), z.string())
const entrySchema = z.object({
  id: z.number(),
  at: z.string(),
  user: z.string().nullable(),
  action: z.enum(auditActions),
  entityType: z.string(),
  entityName: z.string().nullable(),
  oldValues: values,
  newValues: values,
  ipAddress: z.string().nullable(),
  correlationId: z.string().nullable(),
})
export type AuditEntry = z.infer<typeof entrySchema>

export interface AuditQuery {
  search: string
  action?: string
  entityType?: string
  from?: string | null
  to?: string | null
  page: number
  pageSize: number
}

export function loadAuditLog(query: AuditQuery) {
  return request(`/api/audit-log?${toQuery({ ...query })}`, {
    parse: (body) => z.object({ items: z.array(entrySchema), total: z.number() }).parse(body),
  })
}
