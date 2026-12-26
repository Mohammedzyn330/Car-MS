import { z } from 'zod'
import { request } from './apiClient'
import { decisionSchema, fineSchema, statusSchema, versionSchema } from './expenses'
import { lookupSchema, referenceSchema } from './pickLists'

const optional = z.string().nullable()
const typeSchema = z.enum(['Reimbursement', 'Advance'])

const itemSchema = z.object({
  requestId: z.number(), requestNo: optional, status: statusSchema, requestType: typeSchema, requester: z.string(),
  vehicle: z.string(), category: lookupSchema, totalAmount: z.number(), sentAt: z.string(),
  duplicateSuspected: z.boolean(), isInvoiceException: z.boolean(), fineLiability: fineSchema,
  waitsForAnswer: z.boolean(), myAction: decisionSchema.shape.action.nullable(), myActionAt: optional,
})
export type ApprovalItem = z.infer<typeof itemSchema>

const approvalSchema = z.object({
  requestId: z.number(), requestNo: optional, status: statusSchema, requester: z.string(),
  /** The step that waits for this user. Null when there is nothing to decide. */
  stepId: z.number().nullable(),
  steps: z.array(z.object({
    stepOrder: z.number(), state: z.enum(['Waiting', 'Active', 'Skipped', 'Approved', 'Rejected']),
    approvers: z.array(z.string()), isInvoiceException: z.boolean(), isFineDecision: z.boolean(),
  })),
  decisions: z.array(decisionSchema.extend({ onBehalfOf: optional })),
  isInvoiceException: z.boolean(), invoiceExceptionReason: optional, fineLiability: fineSchema,
  content: z.object({
    requestType: typeSchema, vehicle: referenceSchema, category: lookupSchema, expenseDate: z.string(),
    totalAmount: z.number(), hasVat: z.boolean(), vatRate: z.number().nullable(), taxableAmount: z.number().nullable(),
    vatAmount: z.number().nullable(), odometer: z.number().nullable(), supplierName: optional, invoiceNumber: optional,
    invoiceDate: optional, remarks: optional, sentAt: z.string(),
  }),
  attachments: z.array(z.object({
    id: z.number(), kind: z.enum(['Invoice', 'Support']), fileName: z.string(), isImage: z.boolean(),
  })),
  duplicateSuspected: z.boolean(),
  sameReceipts: z.array(z.object({
    requestNo: optional, status: statusSchema, expenseDate: optional, totalAmount: z.number().nullable(),
  })),
  earlierVersions: z.array(versionSchema),
})
export type Approval = z.infer<typeof approvalSchema>

export interface Decision {
  stepId: number
  action: 'Approve' | 'Reject' | 'RequestCorrection' | 'RequestInformation' | 'DecideFine'
  remarks?: string
  fineLiability?: Exclude<Approval['fineLiability'], null>
}

const path = '/api/approvals'
const parse = (body: unknown) => approvalSchema.parse(body)

/** How many the server puts on a page. */
export const PAGE_SIZE = 20

export const listWaiting = () => request(path, { parse: (body) => z.array(itemSchema).parse(body) })

export const listDecided = (page: number) => request(`${path}/decided?page=${page}`, {
  parse: (body) => z.object({ items: z.array(itemSchema), total: z.number() }).parse(body),
})

export const loadApproval = (id: number) => request(`${path}/${id}`, { parse })

export const decide = (id: number, decision: Decision) =>
  request(`${path}/${id}/decisions`, { method: 'POST', body: decision, parse })

export const receiptUrl = (id: number, attachmentId: number) => `${path}/${id}/attachments/${attachmentId}`
