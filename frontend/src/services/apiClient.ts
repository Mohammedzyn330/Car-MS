const errorCodes = [
  'unexpected_error',
  'bad_request',
  'server_unreachable',
  'unauthorized',
  'forbidden',
  'invalid_credentials',
  'account_locked',
  'account_deactivated',
  'too_many_requests',
  'not_found',
  'duplicate',
  'changed_by_someone_else',
  'unknown_reference',
  'outside_your_scope',
  'department_not_in_branch',
  'own_manager',
  'invalid_iban',
  'wrong_password',
  'weak_password',
  'same_password',
  'last_admin',
  'own_role',
  'own_role_permissions',
  'already_has_role',
  'own_backup',
  'backup_overlaps',
  'date_in_past',
  'end_before_start',
  'already_ended',
] as const

export type ApiErrorCode = (typeof errorCodes)[number]

interface ApiErrorDetails {
  /** Finds the matching entry in the server log. */
  reference?: string
  /** Minutes until a locked account opens again. */
  minutes?: number
  /** The form field to correct. */
  field?: string
}

export class ApiError extends Error {
  readonly code: ApiErrorCode
  readonly details: ApiErrorDetails

  constructor(code: ApiErrorCode, details: ApiErrorDetails = {}) {
    super(code)
    this.name = 'ApiError'
    this.code = code
    this.details = details
  }
}

export function toApiError(error: unknown): ApiError {
  return error instanceof ApiError ? error : new ApiError('unexpected_error')
}

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

interface RequestOptions<T> {
  method?: 'GET' | 'POST' | 'PUT'
  body?: unknown
  /** The page asks by itself, so this must not keep the session alive. */
  passive?: boolean
  /** Checks the shape of the answer, so callers never handle untyped data. */
  parse: (body: unknown) => T
}

let onSignedOut: (() => void) | undefined

/** Called when the server says that the session has ended, whatever page is open. */
export function setSignedOutHandler(handler: (() => void) | undefined) {
  onSignedOut = handler
}

export async function request<T>(path: string, { method = 'GET', body, passive, parse }: RequestOptions<T>): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (passive) headers['X-Fems-Passive'] = '1'

  let response: Response
  let answer: unknown
  try {
    response = await fetch(path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
    answer = response.status === 204 ? undefined : await response.json()
  } catch {
    // No connection, or an answer that did not come from our API (for example a proxy page).
    throw new ApiError('server_unreachable')
  }

  if (!response.ok) {
    const error = readError(response.status, answer)
    if (error.code === 'unauthorized') onSignedOut?.()
    throw error
  }
  return parse(answer)
}

function readError(status: number, answer: unknown): ApiError {
  const body = isRecord(answer) ? answer : {}
  return new ApiError(errorCodes.find((code) => code === body.code) ?? codeForStatus(status), {
    reference: typeof body.traceId === 'string' ? body.traceId : undefined,
    minutes: typeof body.minutes === 'number' ? body.minutes : undefined,
    field: typeof body.field === 'string' ? body.field : undefined,
  })
}

function codeForStatus(status: number): ApiErrorCode {
  if (status === 401) return 'unauthorized'
  if (status === 403) return 'forbidden'
  if (status === 404) return 'not_found'
  return status < 500 ? 'bad_request' : 'unexpected_error'
}
