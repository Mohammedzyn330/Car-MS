import { z } from 'zod'
import { request } from './apiClient'

const sessionSchema = z.object({
  email: z.string(),
  /** The session ends after this many minutes without activity. */
  idleMinutes: z.number(),
  /** Decides what the menu shows. The server checks every request itself. */
  permissions: z.array(z.string()),
})

export type Session = z.infer<typeof sessionSchema>

const parse = (body: unknown) => sessionSchema.parse(body)

export function login(email: string, password: string): Promise<Session> {
  return request('/api/auth/login', { method: 'POST', body: { email, password }, parse })
}

export function getSession({ passive = false } = {}): Promise<Session> {
  return request('/api/auth/session', { passive, parse })
}

export function logout(): Promise<void> {
  return request('/api/auth/logout', { method: 'POST', parse: () => undefined })
}
