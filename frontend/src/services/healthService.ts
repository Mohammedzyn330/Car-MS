import { ApiError, getJson, isRecord } from './apiClient'

export async function checkHealth(): Promise<void> {
  await getJson('/api/health', (body) => {
    if (!isRecord(body) || body.status !== 'ok') throw new ApiError('unexpected_error')
  })
}

/** Development only: asks the API to fail, to show the error handling. */
export async function triggerDemoError(): Promise<void> {
  await getJson('/api/dev/error', () => undefined)
}
