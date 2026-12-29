import { z } from 'zod'
import { ApiError, request } from './apiClient'
import { createDatedResource, period, type PeriodInput } from './dated'
import { lookupSchema, referenceSchema } from './pickLists'
import { blankToNull, createResource, type Row } from './resource'

const row = { id: z.number(), rowVersion: z.string() }
const text = z.string()
const optional = z.string().nullable()

const vehicleTypeSchema = z.object({ ...row, nameEn: text, nameAr: text, isActive: z.boolean() })
export type VehicleType = z.infer<typeof vehicleTypeSchema>
export type VehicleTypeInput = Omit<VehicleType, 'id' | 'rowVersion'>
export const vehicleTypes = createResource<VehicleType, VehicleTypeInput>('/api/vehicle-types', vehicleTypeSchema)

const companySchema = vehicleTypeSchema.extend({ moiNumber: optional })
export type Company = z.infer<typeof companySchema>
export type CompanyInput = Omit<Company, 'id' | 'rowVersion'>
export const companies = createResource<Company, CompanyInput>('/api/companies', companySchema)

const assignmentTypeSchema = vehicleTypeSchema.extend({ requiresLastDay: z.boolean() })
export type AssignmentType = z.infer<typeof assignmentTypeSchema>
export type AssignmentTypeInput = Omit<AssignmentType, 'id' | 'rowVersion'>
export const assignmentTypes = createResource<AssignmentType, AssignmentTypeInput>(
  '/api/vehicle-assignment-types', assignmentTypeSchema,
)

export const vehicleStatuses = ['Active', 'UnderMaintenance', 'Unavailable', 'Inactive', 'Disposed'] as const
export const ownerships = ['Company', 'Leased', 'Other'] as const
const vehicleSchema = z.object({
  ...row, vehicleNo: text, plateNumber: text, brand: text, model: text, year: z.number(), color: optional, vin: optional,
  sequenceNumber: optional,
  vehicleType: lookupSchema, company: lookupSchema.nullable(), branch: referenceSchema.nullable(), department: referenceSchema.nullable(), ownership: z.enum(ownerships),
  status: z.enum(vehicleStatuses), latestOdometer: z.number().nullable(), latestOdometerDate: optional,
  hasExpiredDocument: z.boolean(), photoFileId: z.number().nullable(),
})
export type Vehicle = z.infer<typeof vehicleSchema>
export type VehicleInput = Omit<
  Vehicle, 'id' | 'rowVersion' | 'vehicleNo' | 'vehicleType' | 'company' | 'branch' | 'department' | 'hasExpiredDocument' | 'photoFileId'
> & { vehicleTypeId: number; companyId?: number }
export const vehicles = createResource<Vehicle, VehicleInput>('/api/vehicles', vehicleSchema)

const assignmentSchema = z.object({
  ...period, employee: referenceSchema, isPrimary: z.boolean(),
  remarks: optional, assignmentType: lookupSchema.extend({ requiresLastDay: z.boolean() }),
})
export type Assignment = z.infer<typeof assignmentSchema>
export type AssignmentInput = PeriodInput & {
  employeeId: number
  assignmentTypeId: number
  isPrimary: boolean
  remarks?: string | null
}
export const assignments = createDatedResource<Assignment, AssignmentInput>(
  (vehicleId) => `/api/vehicles/${vehicleId}/assignments`, assignmentSchema,
)

export const documentTypes = ['Istimara', 'Fahas', 'Insurance', 'Other'] as const
const documentSchema = z.object({
  ...row, type: z.enum(documentTypes), name: optional, provider: optional, reference: optional, issueDate: optional,
  expiryDate: text, responsibleEmployee: referenceSchema.nullable(), status: z.enum(['Valid', 'Expired', 'Replaced']),
  fileName: optional,
})
export type VehicleDocument = z.infer<typeof documentSchema>
export type VehicleDocumentInput = Omit<VehicleDocument, 'id' | 'rowVersion' | 'status' | 'responsibleEmployee' | 'fileName'> & {
  responsibleEmployeeId?: number | null
}

const documentsPath = (vehicleId: number) => `/api/vehicles/${vehicleId}/documents`

export function listDocuments(vehicleId: number): Promise<VehicleDocument[]> {
  return request(documentsPath(vehicleId), { parse: (body) => z.array(documentSchema).parse(body) })
}

/** Replaces the current document of the same kind, if there is one. The old one stays as history. */
export function addDocument(vehicleId: number, input: VehicleDocumentInput): Promise<VehicleDocument> {
  return request(documentsPath(vehicleId), {
    method: 'POST', body: blankToNull(input), parse: (body) => documentSchema.parse(body),
  })
}

export function correctDocument(
  vehicleId: number, { id, rowVersion }: Row, input: VehicleDocumentInput,
): Promise<VehicleDocument> {
  return request(`${documentsPath(vehicleId)}/${id}`, {
    method: 'PUT', body: { ...blankToNull(input), rowVersion }, parse: (body) => documentSchema.parse(body),
  })
}

/** The server refuses more than the admin allows; above this it does not even read the file. */
const LARGEST_UPLOAD = 25 * 1024 * 1024

function upload(path: string, file: File): Promise<void> {
  if (file.size > LARGEST_UPLOAD) return Promise.reject(new ApiError('file_too_large'))
  const body = new FormData()
  body.append('file', file)
  return request(path, { method: 'POST', body, parse: () => undefined })
}

export const documentFileUrl = (vehicleId: number, documentId: number) =>
  `${documentsPath(vehicleId)}/${documentId}/file`

export const uploadDocumentFile = (vehicleId: number, documentId: number, file: File) =>
  upload(documentFileUrl(vehicleId, documentId), file)

/** The number of the file is in the address, so a new photo is never confused with the old one. */
export const photoUrl = (vehicle: Pick<Vehicle, 'id' | 'photoFileId'>) =>
  `/api/vehicles/${vehicle.id}/photo?file=${vehicle.photoFileId}`

export const uploadPhoto = (vehicleId: number, file: File) => upload(`/api/vehicles/${vehicleId}/photo`, file)
