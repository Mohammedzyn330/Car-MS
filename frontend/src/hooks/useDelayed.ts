import { useEffect, useState } from 'react'

/** Follows a value after a short pause, so a search does not start at every letter. */
export function useDelayed<T>(value: T, milliseconds = 300): T {
  const [delayed, setDelayed] = useState(value)
  useEffect(() => {
    const timer = setTimeout(() => setDelayed(value), milliseconds)
    return () => clearTimeout(timer)
  }, [value, milliseconds])
  return delayed
}
