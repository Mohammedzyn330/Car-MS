import { z } from 'zod'
import { ApiError, request } from './apiClient'
import { lookupSchema, referenceSchema } from './pickLists'

const optional = z.string().nullable()
const attachmentSchema = z.object({ id: z.number(), kind: z.enum(['Invoice', 'Support']), fileName: z.string() })
export type Attachment = z.infer<typeof attachmentSchema>

export const fineSchema = z.enum(['Undecided', 'UnderInvestigation', 'CompanyCost', 'EmployeeLiability']).nullable()

export const statusSchema =
  z.enum(['Draft', 'Submitted', 'PendingApproval', 'CorrectionRequired', 'Resubmitted', 'Approved', 'Rejected'])

export const decisionSchema = z.object({
  action: z.enum([
    'Approve', 'Reject', 'RequestCorrection', 'RequestInformation', 'ProvideInformation', 'Resubmit', 'DecideFine',
  ]),
  by: z.string(), remarks: optional, at: z.string(), fineLiability: fineSchema,
})

const requestSchema = z.object({
  id: z.number(), requestNo: z.string().nullable(), requestType: z.enum(['Reimbursement', 'Advance']), 
  status: statusSchema, vehicle: referenceSchema.nullable(),
  category: lookupSchema.nullable(), expenseDate: optional, totalAmount: z.number().nullable(), hasVat: z.boolean(),
  vatRate: z.number().nullable(), taxableAmount: z.number().nullable(), vatAmount: z.number().nullable(),
  odometer: z.number().nullable(), supplier: referenceSchema.nullable(), supplierName: optional, remarks: optional,
  attachments: z.array(attachmentSchema), createdAt: z.string(), submittedAt: optional, rowVersion: z.string(),
  invoiceNumber: optional, invoiceDate: optional, duplicateSuspected: z.boolean(),
  decisions: z.array(decisionSchema),
  currentVersion: z.number(), isInvoiceException: z.boolean(), invoiceExceptionReason: optional, fineLiability: fineSchema,
})
export type ExpenseRequest = z.infer<typeof requestSchema>
export type RequestType = ExpenseRequest['requestType']

/** As far as the employee got; everything may still be empty in a draft. */
export interface ExpenseInput {
  requestType?: RequestType
  vehicleId?: number | null
  categoryId?: number | null
  expenseDate?: string | null
  totalAmount?: number | null
  hasVat: boolean
  odometer?: number | null
  supplierId?: number | null
  supplierName?: string | null
  remarks?: string | null
  invoiceNumber?: string | null
  invoiceDate?: string | null
  isInvoiceException?: boolean
  invoiceExceptionReason?: string | null
}

const choicesSchema = z.object({
  vehicles: z.array(referenceSchema),
  categories: z.array(z.object({
    id: z.number(), nameEn: z.string(), nameAr: z.string(), groupNameEn: optional, groupNameAr: optional,
    vatByDefault: z.boolean(), requiresSupplier: z.boolean(), advanceNeedsQuotation: z.boolean(),
  })),
  suppliers: z.array(referenceSchema),
  advancesOpen: z.boolean(), advanceMaxAmount: z.number().nullable(),
})
export type ExpenseChoices = z.infer<typeof choicesSchema>

const path = '/api/expense-requests'
const parse = (body: unknown) => requestSchema.parse(body)

export const listRequests = () => request(path, { parse: (body) => z.array(requestSchema).parse(body) })

export const loadChoices = () => request(`${path}/choices`, { parse: (body) => choicesSchema.parse(body) })

export const saveDraft = (input: ExpenseInput, draft?: ExpenseRequest) =>
  draft
    ? request(`${path}/${draft.id}`, { method: 'PUT', body: { ...input, rowVersion: draft.rowVersion }, parse })
    : request(path, { method: 'POST', body: input, parse })

export const submitRequest = ({ id, rowVersion }: ExpenseRequest) =>
  request(`${path}/${id}/submit`, { method: 'POST', body: { rowVersion }, parse })

/** The question of an approver, as long as nobody answered it or decided after it. The server checks it again. */
export function openQuestion({ status, decisions }: Pick<ExpenseRequest, 'status' | 'decisions'>) {
  const last = decisions.findLast(({ action }) => action !== 'DecideFine')
  const waits = status === 'Submitted' || status === 'PendingApproval' || status === 'Resubmitted'
  return waits && last?.action === 'RequestInformation' ? last : undefined
}

export const sendAnswer = (id: number, text: string) =>
  request(`${path}/${id}/answer`, { method: 'POST', body: { text }, parse })

export const versionSchema = z.object({
  versionNo: z.number(), sentAt: z.string(), vehicle: z.string(), category: lookupSchema, expenseDate: z.string(),
  totalAmount: z.number(), remarks: optional,
})

export type EarlierVersion = z.infer<typeof versionSchema>

export const listEarlierVersions = (id: number) =>
  request(`${path}/${id}/versions`, { parse: (body) => z.array(versionSchema).parse(body) })

export const deleteDraft = ({ id, rowVersion }: ExpenseRequest) =>
  request(`${path}/${id}/delete`, { method: 'POST', body: { rowVersion }, parse: () => undefined })

/** The server refuses more than the admin allows; above this it does not even read the file. */
const LARGEST_UPLOAD = 25 * 1024 * 1024

export function attachFile(id: number, kind: Attachment['kind'], file: File): Promise<ExpenseRequest> {
  if (file.size > LARGEST_UPLOAD) return Promise.reject(new ApiError('file_too_large'))
  const body = new FormData()
  body.append('file', file)
  return request(`${path}/${id}/attachments?kind=${kind}`, { method: 'POST', body, parse })
}

export const removeAttachment = (id: number, attachmentId: number) =>
  request(`${path}/${id}/attachments/${attachmentId}/remove`, { method: 'POST', parse })

export const attachmentUrl = (id: number, attachmentId: number) => `${path}/${id}/attachments/${attachmentId}`
