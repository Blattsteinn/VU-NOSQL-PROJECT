import { useEffect, useState } from 'react'

// Returns the current time, refreshed every intervalMs, so countdowns and clocks re-render
export function useNow(intervalMs: number) {
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), intervalMs)
    return () => clearInterval(timer)
  }, [intervalMs])

  return now
}
