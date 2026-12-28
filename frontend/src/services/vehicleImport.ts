import { z } from 'zod'
import { ApiError, request } from './apiClient'

/** Made for this version of the import. The server checks the names of its sheets and headings. */
export const templateUrl = '/templates/vehicle-import.xlsx'

const LARGEST_FILE = 5 * 1024 * 1024 - 10_000 // The server counts the wrapping of the upload too.

const problems = [
  'Required', 'WrongValue', 'ExcelError', 'NotInList', 'TwiceInFile', 'AlreadyInSystem', 'WrongDate', 'DateInFuture',
  'EndBeforeStart', 'ExpiryNeeded', 'OdometerIncomplete', 'DepartmentNotInBranch', 'OtherBranchReason', 'UnknownEmployee',
  'VehicleNotInUse', 'Refused',
] as const

const names = z.array(z.string())
const resultSchema = z.object({
  saved: z.boolean(), vehicles: z.number(), drivers: z.number(), documents: z.number(), newEmployees: z.number(),
  knownEmployees: z.number(), newCompanies: names, newVehicleTypes: names, newBranches: names, newDepartments: names,
  issues: z.array(z.object({ sheet: z.string(), row: z.number(), column: z.string(), problem: z.enum(problems) })),
})
export type ImportResult = z.infer<typeof resultSchema>
export type ImportIssue = ImportResult['issues'][number]

/** Only checks the file, unless `save` is true. With a mistake in it, nothing is saved. */
export function importVehicles(file: File, save: boolean): Promise<ImportResult> {
  if (file.size > LARGEST_FILE) return Promise.reject(new ApiError('file_too_large'))
  const body = new FormData()
  body.append('file', file)
  return request(`/api/vehicles/import?save=${save}`, {
    method: 'POST', body, parse: (answer) => resultSchema.parse(answer),
  })
}
