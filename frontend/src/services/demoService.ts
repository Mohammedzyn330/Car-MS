import { request } from './apiClient'

/** Development only: asks the API to fail, to show the error handling. */
export function triggerDemoError(): Promise<void> {
  return request('/api/dev/error', { parse: () => undefined })
}
