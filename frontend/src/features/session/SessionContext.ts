import { createContext, useContext } from 'react'
import type { Session } from '../../services/authService'

export const SessionContext = createContext<Session | undefined>(undefined)

export function useCurrentSession(): Session {
  const session = useContext(SessionContext)
  if (!session) throw new Error('This page needs a signed-in user')
  return session
}

/** Hides what the user may not do. The server refuses it as well. */
export function useCan(...anyOf: string[]): boolean {
  const { permissions } = useCurrentSession()
  return anyOf.some((key) => permissions.includes(key))
}
