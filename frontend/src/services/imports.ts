import { z } from 'zod'
import { ApiError, request } from './apiClient'
import { lookupSchema } from './pickLists'
import { toQuery } from './resource'

const LARGEST_FILE = 5 * 1024 * 1024 - 10_000 // The server counts the wrapping of the upload too.

const problems = [
  'Required', 'WrongValue', 'ExcelError', 'NotActive', 'TwiceInFile', 'WrongDate', 'DateInFuture', 'EndBeforeStart',
  'OtherEmployeeNo', 'OtherCompany', 'DifferentVehicles', 'Refused',
] as const

const names = z.array(z.string())
const common = {
  saved: z.boolean(), added: z.number(), changed: z.number(), unchanged: z.number(),
  issues: z.array(z.object({ row: z.number(), column: z.string(), problem: z.enum(problems) })),
}
const employeeResultSchema = z.object({ ...common, newCompanies: names, newBranches: names, newDepartments: names })
const tammResultSchema = z.object({
  ...common, company: lookupSchema.nullable(), recognised: z.boolean(), expected: z.number().nullable(), rows: z.number(), documents: z.number(), missing: names,
})

export type EmployeeImportResult = z.infer<typeof employeeResultSchema>
export type TammImportResult = z.infer<typeof tammResultSchema>
export type ImportResult = Pick<EmployeeImportResult, keyof typeof common>
export type ImportIssue = ImportResult['issues'][number]

/** What the Tamm file does not say. The types are only for new vehicles, the company only for its first file. */
export interface TammChoices {
  companyId?: number
  carTypeId?: number
  otherTypeId?: number
}

function upload<T>(path: string, file: File, schema: z.ZodType<T>): Promise<T> {
  if (file.size > LARGEST_FILE) return Promise.reject(new ApiError('file_too_large'))
  const body = new FormData()
  body.append('file', file)
  return request(path, { method: 'POST', body, parse: (answer) => schema.parse(answer) })
}

/** Both only check the file, unless `save` is true. With a mistake in it, nothing is saved. */
export const importEmployees = (file: File, save: boolean) =>
  upload(`/api/employees/import?${toQuery({ save })}`, file, employeeResultSchema)

export const importTamm = (file: File, choices: TammChoices, save: boolean) =>
  upload(`/api/vehicles/import?${toQuery({ ...choices, save })}`, file, tammResultSchema)
