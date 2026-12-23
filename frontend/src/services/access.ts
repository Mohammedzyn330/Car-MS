import { z } from 'zod'
import { request } from './apiClient'
import { referenceSchema } from './pickLists'
import { blankToNull, createResource, type Row } from './resource'

const row = { id: z.number(), rowVersion: z.string() }

const roleSchema = z.object({
  ...row, name: z.string(), description: z.string().nullable(), permissions: z.array(z.string()), isActive: z.boolean(),
})
export type Role = z.infer<typeof roleSchema>
export type RoleInput = Omit<Role, 'id' | 'rowVersion'>
export const roles = createResource<Role, RoleInput>('/api/roles', roleSchema)

const userSchema = z.object({
  ...row, email: z.string(), employee: referenceSchema.nullable(), roles: z.array(z.string()),
  mustChangePassword: z.boolean(), isLocked: z.boolean(), isActive: z.boolean(),
})
export type User = z.infer<typeof userSchema>
export type UserInput = Pick<User, 'email' | 'isActive'> & {
  employeeId?: number | null
  /** For a new user, or to replace a forgotten password. */
  temporaryPassword?: string
}
export const users = createResource<User, UserInput>('/api/users', userSchema)

/** Something that holds from one day to another, such as a role of a user. Dates look like 2026-12-31. */
export interface DatedRow extends Row {
  validFrom: string
  validTo: string | null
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

const period = {
  ...row, validFrom: z.string(), validTo: z.string().nullable(), status: z.enum(['Active', 'Upcoming', 'Ended']),
}

function createDatedResource<View extends DatedRow, Input extends PeriodInput>(
  kind: string,
  schema: z.ZodType<View>,
): DatedResource<View, Input> {
  const path = (ownerId: number) => `/api/users/${ownerId}/${kind}`
  const parse = (body: unknown) => schema.parse(body)
  return {
    list: (ownerId) => request(path(ownerId), { parse: (body) => z.array(schema).parse(body) }),
    add: (ownerId, input) => request(path(ownerId), { method: 'POST', body: blankToNull(input), parse }),
    changeEnd: (ownerId, { id, rowVersion }, end) =>
      request(`${path(ownerId)}/${id}/end`, { method: 'PUT', body: { ...blankToNull(end), rowVersion }, parse }),
  }
}

export const scopeTypes = ['All', 'Branch', 'Department', 'Own'] as const
const userRoleSchema = z.object({
  ...period, role: referenceSchema, scopeType: z.enum(scopeTypes), branch: referenceSchema.nullable(),
  department: referenceSchema.nullable(),
})
export type UserRole = z.infer<typeof userRoleSchema>
export type UserRoleInput = PeriodInput & {
  roleId: number
  scopeType: UserRole['scopeType']
  branchId?: number | null
  departmentId?: number | null
}
export const userRoles = createDatedResource<UserRole, UserRoleInput>('roles', userRoleSchema)

const backupSchema = z.object({ ...period, backup: referenceSchema })
export type Backup = z.infer<typeof backupSchema>
export type BackupInput = PeriodInput & { backupUserId: number }
export const backups = createDatedResource<Backup, BackupInput>('backups', backupSchema)
