import { ApiError, isRecord, request } from './apiClient'

export interface Session {
  email: string
  /** The session ends after this many minutes without activity. */
  idleMinutes: number
}

function parseSession(body: unknown): Session {
  if (!isRecord(body) || typeof body.email !== 'string' || typeof body.idleMinutes !== 'number') {
    throw new ApiError('unexpected_error')
  }
  return { email: body.email, idleMinutes: body.idleMinutes }
}

export function login(email: string, password: string): Promise<Session> {
  return request('/api/auth/login', { method: 'POST', body: { email, password }, parse: parseSession })
}

export function getSession({ passive = false } = {}): Promise<Session> {
  return request('/api/auth/session', { passive, parse: parseSession })
}

export function logout(): Promise<void> {
  return request('/api/auth/logout', { method: 'POST', parse: () => undefined })
}
