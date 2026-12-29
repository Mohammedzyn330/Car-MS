import { z } from 'zod'
import { request } from './apiClient'
import { lookupSchema, referenceSchema } from './pickLists'
import { blankToNull, createResource } from './resource'

const row = { id: z.number(), rowVersion: z.string() }
const text = z.string()
const optional = z.string().nullable()
const reference = referenceSchema.nullable()

const branchSchema = z.object({
  ...row, code: text, name: text, address: optional, phone: optional, email: optional, manager: reference,
  isActive: z.boolean(),
})
export type Branch = z.infer<typeof branchSchema>
export type BranchInput = Pick<Branch, 'code' | 'name' | 'address' | 'phone' | 'email' | 'isActive'> & {
  managerId?: number | null
}
export const branches = createResource<Branch, BranchInput>('/api/branches', branchSchema)

const departmentSchema = z.object({
  ...row, code: text, name: text, branch: reference, manager: reference, isActive: z.boolean(),
})
export type Department = z.infer<typeof departmentSchema>
export type DepartmentInput = Pick<Department, 'code' | 'name' | 'isActive'> & {
  branchId?: number | null
  managerId?: number | null
}
export const departments = createResource<Department, DepartmentInput>('/api/departments', departmentSchema)

export const employmentStatuses = ['Active', 'OnLeave', 'Left'] as const
const employeeSchema = z.object({
  ...row, employeeNo: text, name: text, nameAr: optional, nationalId: optional, company: lookupSchema.nullable(), branch: referenceSchema, department: referenceSchema, jobTitle: text,
  mobile: text, email: optional, employmentStatus: z.enum(employmentStatuses), reportingManager: reference,
  whatsAppOptIn: z.boolean(),
})
export type Employee = z.infer<typeof employeeSchema>
export type EmployeeInput = Pick<
  Employee,
  'name' | 'nameAr' | 'nationalId' | 'jobTitle' | 'mobile' | 'email' | 'employmentStatus' | 'whatsAppOptIn'
> & { employeeNo?: string | null; companyId?: number | null; branchId: number; departmentId: number; reportingManagerId?: number | null }
export const employees = createResource<Employee, EmployeeInput>('/api/employees', employeeSchema)

export const vendorTypes = ['Workshop', 'Supplier', 'Other'] as const
const vendorSchema = z.object({
  ...row, code: text, name: text, type: z.enum(vendorTypes), vatNumber: optional, contactName: optional,
  phone: optional, email: optional, isActive: z.boolean(),
})
export type Vendor = z.infer<typeof vendorSchema>
export type VendorInput = Omit<Vendor, 'id' | 'rowVersion'>
export const vendors = createResource<Vendor, VendorInput>('/api/vendors', vendorSchema)

const bankSchema = z.object({ bankName: text, accountName: text, iban: text, rowVersion: text })
export type VendorBank = z.infer<typeof bankSchema>
export type VendorBankInput = Omit<VendorBank, 'rowVersion'>

/** Undefined when nothing is saved yet. */
export function getVendorBank(vendorId: number): Promise<VendorBank | undefined> {
  return request(`/api/vendors/${vendorId}/bank`, {
    parse: (body) => (body === undefined ? undefined : bankSchema.parse(body)),
  })
}

export function saveVendorBank(vendorId: number, input: VendorBankInput, rowVersion?: string): Promise<VendorBank> {
  return request(`/api/vendors/${vendorId}/bank`, {
    method: 'PUT',
    body: { ...blankToNull(input), rowVersion },
    parse: (body) => bankSchema.parse(body),
  })
}
