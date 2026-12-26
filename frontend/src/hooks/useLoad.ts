import { useCallback, useEffect, useState } from 'react'
import { toApiError, type ApiError } from '../services/apiClient'

interface Answer<T> {
  data?: T
  error?: ApiError
  /** What this answers. When something newer was asked, the screen is loading. */
  load?: () => Promise<T>
  round: number
}

/** Loads data for a screen, and again when `load` changes. Pass a function made with useCallback. */
export function useLoad<T>(load: () => Promise<T>) {
  const [answer, setAnswer] = useState<Answer<T>>({ round: 0 })
  const [round, setRound] = useState(0)

  useEffect(() => {
    let ignore = false // An older, slower answer must not replace a newer one.
    load().then(
      (data) => !ignore && setAnswer({ data, load, round }),
      (error: unknown) => !ignore && setAnswer({ error: toApiError(error), load, round }),
    )
    return () => {
      ignore = true
    }
  }, [load, round])

  const loading = answer.load !== load || answer.round !== round
  return {
    data: answer.data,
    error: loading ? undefined : answer.error,
    loading,
    reload: useCallback(() => setRound((current) => current + 1), []),
  }
}
