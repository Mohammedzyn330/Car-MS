export type ApiErrorCode = 'unexpected_error' | 'bad_request' | 'server_unreachable'

/** A failed API call. `reference` finds the matching entry in the server log. */
export class ApiError extends Error {
  readonly code: ApiErrorCode
  readonly reference: string | undefined

  constructor(code: ApiErrorCode, reference?: string) {
    super(code)
    this.name = 'ApiError'
    this.code = code
    this.reference = reference
  }
}

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

/** Reads JSON from the API. `parse` checks the shape, so callers never handle untyped data. */
export async function getJson<T>(path: string, parse: (body: unknown) => T): Promise<T> {
  let response: Response
  let body: unknown
  try {
    response = await fetch(path, { headers: { Accept: 'application/json' } })
    body = await response.json()
  } catch {
    // No connection, or an answer that did not come from our API (for example a proxy page).
    throw new ApiError('server_unreachable')
  }

  if (!response.ok) throw toApiError(response.status, body)
  return parse(body)
}

function toApiError(status: number, body: unknown): ApiError {
  const reference = isRecord(body) && typeof body.traceId === 'string' ? body.traceId : undefined
  return new ApiError(status < 500 ? 'bad_request' : 'unexpected_error', reference)
}
