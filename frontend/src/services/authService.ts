import { z } from 'zod'
import type { Language } from '../i18n'
import { request } from './apiClient'

const sessionSchema = z.object({
  email: z.string(),
  /** Null for an account that is not an employee. */
  name: z.string().nullable(),
  roles: z.array(z.string()),
  /** The session ends after this many minutes without activity. */
  idleMinutes: z.number(),
  /** The password is a temporary one from the admin. Nothing else works until the user changes it. */
  mustChangePassword: z.boolean(),
  /** Null until the user chooses at the first login. */
  language: z.enum(['en', 'ar']).nullable(),
  /** Decides what the menu shows. The server checks every request itself. */
  permissions: z.array(z.string()),
})

export type Session = z.infer<typeof sessionSchema>

const parse = (body: unknown) => sessionSchema.parse(body)

export function login(email: string, password: string): Promise<Session> {
  return request('/api/auth/login', { method: 'POST', body: { email, password }, parse })
}

/** Answers with a new session; the user's other sessions end. */
export function changePassword(currentPassword: string, newPassword: string): Promise<Session> {
  return request('/api/auth/password', { method: 'POST', body: { currentPassword, newPassword }, parse })
}

export function getSession({ passive = false } = {}): Promise<Session> {
  return request('/api/auth/session', { passive, parse })
}

export function saveLanguage(language: Language): Promise<void> {
  return request('/api/auth/language', { method: 'PUT', body: { language }, parse: () => undefined })
}

export function logout(): Promise<void> {
  return request('/api/auth/logout', { method: 'POST', parse: () => undefined })
}
