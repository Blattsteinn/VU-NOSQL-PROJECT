import { useEffect, useState } from 'react'

export function useReport<T>(load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let stale = false

    load()
      .then(result => {
        if (stale) return
        setData(result)
        setError(null)
      })
      .catch(err => {
        if (stale) return
        setData(null)
        setError((err as Error).message)
      })

    return () => {
      stale = true
    }
  }, [load])

  return { data, error }
}
