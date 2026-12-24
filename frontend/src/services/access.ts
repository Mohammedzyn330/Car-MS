import { z } from 'zod'
import { createDatedResource, period, type PeriodInput } from './dated'
import { referenceSchema } from './pickLists'
import { createResource } from './resource'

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
export const userRoles = createDatedResource<UserRole, UserRoleInput>((userId) => `/api/users/${userId}/roles`, userRoleSchema)

const backupSchema = z.object({ ...period, backup: referenceSchema })
export type Backup = z.infer<typeof backupSchema>
export type BackupInput = PeriodInput & { backupUserId: number }
export const backups = createDatedResource<Backup, BackupInput>(
  (userId) => `/api/users/${userId}/backups`, backupSchema,
)
