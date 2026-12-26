import { z } from 'zod'
import { request } from './apiClient'
import { lookupSchema, referenceSchema } from './pickLists'

const optionalNumber = z.number().nullable()
const ruleSchema = z.object({
  priority: z.number(), minAmount: optionalNumber, maxAmount: optionalNumber, branchId: optionalNumber,
  departmentId: optionalNumber, categoryId: optionalNumber, requestType: z.enum(['Reimbursement', 'Advance']).nullable(),
})
const stepSchema = z.object({
  approverType: z.enum(['Role', 'SpecificUser', 'RequesterManager', 'DepartmentManager', 'BranchManager']),
  roleId: optionalNumber, userId: optionalNumber, scopeRule: z.enum(['Any', 'SameBranch', 'SameDepartment']),
  minAmount: optionalNumber,
})
const workflowSchema = z.object({
  id: z.number(), name: z.string(), isActive: z.boolean(), version: z.number(), validFrom: z.string(),
  rules: z.array(ruleSchema), steps: z.array(stepSchema), rowVersion: z.string(),
})
export type Workflow = z.infer<typeof workflowSchema>
export type WorkflowStep = Workflow['steps'][number]
export type WorkflowRule = Workflow['rules'][number]
export type WorkflowInput = Pick<Workflow, 'name' | 'isActive' | 'rules' | 'steps'>

const approverSchema = referenceSchema.extend({ canApprove: z.boolean() })
export type ApproverChoice = z.infer<typeof approverSchema>
const choicesSchema = z.object({
  roles: z.array(approverSchema), users: z.array(approverSchema), branches: z.array(referenceSchema),
  departments: z.array(referenceSchema), categories: z.array(lookupSchema),
})
export type WorkflowChoices = z.infer<typeof choicesSchema>

const path = '/api/approval-workflows'
const parse = (body: unknown) => workflowSchema.parse(body)

export const listWorkflows = () => request(path, { parse: (body) => z.array(workflowSchema).parse(body) })

export const loadWorkflowChoices = () => request(`${path}/choices`, { parse: (body) => choicesSchema.parse(body) })

/** Saving an existing workflow makes a new version of it. */
export const saveWorkflow = (input: WorkflowInput, workflow?: Workflow) =>
  workflow
    ? request(`${path}/${workflow.id}`, { method: 'PUT', body: { ...input, rowVersion: workflow.rowVersion }, parse })
    : request(path, { method: 'POST', body: input, parse })
