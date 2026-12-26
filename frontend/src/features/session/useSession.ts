import { useEffect, useRef, useState } from 'react'
import i18n, { type Language } from '../../i18n'
import { setSignedOutHandler, toApiError, type ApiError } from '../../services/apiClient'
import { changePassword, getSession, login, logout, saveLanguage, type Session } from '../../services/authService'

export type SessionState =
  | { kind: 'loading' }
  | { kind: 'signedOut'; expired: boolean }
  | { kind: 'signedIn'; session: Session }
  | { kind: 'failed'; error: ApiError }

const MINUTE = 60_000

/** Someone filling in a long form sends no requests, so tell the server at most once a minute that they are active. */
const KEEP_ALIVE_AFTER = MINUTE

/** Every page after the login is in the language of the user. */
async function toState(session: Session): Promise<SessionState> {
  if (session.language) await i18n.changeLanguage(session.language)
  return { kind: 'signedIn', session }
}

async function loadSession(): Promise<SessionState> {
  try {
    return await toState(await getSession())
  } catch (caught) {
    const error = toApiError(caught)
    return error.code === 'unauthorized' ? { kind: 'signedOut', expired: false } : { kind: 'failed', error }
  }
}

export function useSession() {
  const [state, setState] = useState<SessionState>({ kind: 'loading' })
  const lastActivity = useRef(0)

  useEffect(() => {
    let ignore = false
    void loadSession().then((next) => {
      if (!ignore) setState(next)
    })
    return () => {
      ignore = true
    }
  }, [])

  const signedIn = state.kind === 'signedIn'
  useEffect(() => {
    if (!signedIn) return
    setSignedOutHandler(() => setState({ kind: 'signedOut', expired: true }))
    return () => setSignedOutHandler(undefined)
  }, [signedIn])

  const idleMinutes = state.kind === 'signedIn' ? state.session.idleMinutes : undefined
  useEffect(() => {
    if (idleMinutes === undefined) return
    lastActivity.current = Date.now()

    const check = async (passive: boolean) => {
      try {
        await getSession({ passive })
      } catch {
        // An ended session is handled above. Other failures, such as a lost connection, do not end it.
      }
    }

    const onActivity = () => {
      if (Date.now() - lastActivity.current < KEEP_ALIVE_AFTER) return
      lastActivity.current = Date.now()
      void check(false)
    }

    // Hides the page when the time is up. Asks the server, because the user may be active in another tab.
    const timer = setInterval(() => {
      if (Date.now() - lastActivity.current >= idleMinutes * MINUTE) void check(true)
    }, MINUTE)

    window.addEventListener('pointerdown', onActivity)
    window.addEventListener('keydown', onActivity)
    return () => {
      clearInterval(timer)
      window.removeEventListener('pointerdown', onActivity)
      window.removeEventListener('keydown', onActivity)
    }
  }, [idleMinutes])

  return {
    state,
    signIn: async (email: string, password: string) =>
      setState(await toState(await login(email, password))),
    changePassword: async (currentPassword: string, newPassword: string) =>
      setState(await toState(await changePassword(currentPassword, newPassword))),
    chooseLanguage: async (language: Language) => {
      await saveLanguage(language)
      setState((current) =>
        current.kind === 'signedIn' ? { ...current, session: { ...current.session, language } } : current)
    },
    signOut: async () => {
      await logout()
      setState({ kind: 'signedOut', expired: false })
    },
    retry: async () => {
      setState({ kind: 'loading' })
      setState(await loadSession())
    },
  }
}
