import { z } from 'zod'
import { request } from './apiClient'
import { lookupSchema } from './pickLists'
import { createResource } from './resource'

const categorySchema = z.object({
  id: z.number(),
  rowVersion: z.string(),
  nameEn: z.string(),
  nameAr: z.string(),
  description: z.string().nullable(),
  parent: lookupSchema.nullable(),
  vatApplicableByDefault: z.boolean(),
  requiresSupplier: z.boolean(),
  advanceNeedsQuotation: z.boolean(),
  isFine: z.boolean(),
  policyVersion: z.number(),
  isActive: z.boolean(),
  isGroupActive: z.boolean(),
})
export type Category = z.infer<typeof categorySchema>
export type CategoryInput =
  Omit<Category, 'id' | 'rowVersion' | 'parent' | 'policyVersion' | 'isGroupActive'> & { parentId: number | null }
export const categories = createResource<Category, CategoryInput>('/api/expense-categories', categorySchema)

const settingSchema = z.object({
  key: z.enum([
    'Vat.Rate', 'Advance.MaxAmount', 'Advance.SettlementDays', 'Advance.RestrictWhenOverdue',
    'Approval.SeparatePayerFromApprover', 'Files.MaxSizeMb',
  ]),
  valueType: z.enum(['Number', 'Boolean']),
  value: z.string().nullable(),
  required: z.boolean(),
  min: z.number(),
  max: z.number(),
  decimals: z.number(),
  rowVersion: z.string(),
})
export type Setting = z.infer<typeof settingSchema>

export function loadSettings(): Promise<Setting[]> {
  return request('/api/settings', { parse: (body) => z.array(settingSchema).parse(body) })
}

export function saveSetting({ key, rowVersion }: Setting, value: string | null): Promise<Setting> {
  return request(`/api/settings/${key}`, {
    method: 'PUT', body: { value, rowVersion }, parse: (body) => settingSchema.parse(body),
  })
}
