import { useCallback, useEffect, useState } from 'react'
import { getMatchHistory, type Color, type MatchHistoryItem, type Paged, type PlayerResult } from '../api'

export function useMatchHistory(username: string) {
  const [result, setResult] = useState<PlayerResult | null>(null)
  const [color, setColor] = useState<Color | null>(null)
  const [page, setPage] = useState(1)
  const [history, setHistory] = useState<Paged<MatchHistoryItem> | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let stale = false

    getMatchHistory(username, result, color, page)
      .then(h => {
        if (!stale) setHistory(h)
      })
      .catch(err => setError((err as Error).message))

    return () => {
      stale = true
    }
  }, [username, result, color, page])

  const filterByResult = useCallback((value: PlayerResult | null) => {
    setResult(value)
    setPage(1)
  }, [])

  const filterByColor = useCallback((value: Color | null) => {
    setColor(value)
    setPage(1)
  }, [])

  const pageCount = history ? Math.max(1, Math.ceil(history.total / history.pageSize)) : 1

  return { history, result, color, page, pageCount, error, filterByResult, filterByColor, setPage }
}
