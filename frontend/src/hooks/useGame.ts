import { useCallback, useEffect, useState } from 'react'
import type { HubConnection } from '@microsoft/signalr'
import { getGame, makeMove, type Game, type GameEnded, type Move } from '../api'
import { useHubEvent } from './useHubEvent'

export type Clocks = {
  whiteMs: number
  blackMs: number
  since: number
}

// Loads a game and keeps it up to date from moves, game-end pushes and reconnects; sendMove submits a move
export function useGame(id: string | undefined, connection: HubConnection | null) {
  const [game, setGame] = useState<Game | null>(null)
  const [clocks, setClocks] = useState<Clocks | null>(null)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(() => {
    if (!id) return
    getGame(id)
      .then(g => {
        setGame(g)
        const since = g.status === 'playing' && g.lastMoveAt ? Date.parse(g.lastMoveAt) : Date.now()
        setClocks({ whiteMs: g.whiteMs, blackMs: g.blackMs, since })
      })
      .catch(err => setError((err as Error).message))
  }, [id])

  useEffect(load, [load])

  const applyMove = useCallback((move: Move) => {
    setGame(g => {
      if (!g || g.id !== move.gameId || move.ply <= g.moves.length) return g
      return {
        ...g,
        fen: move.fen,
        whiteMs: move.whiteMs,
        blackMs: move.blackMs,
        moves: [...g.moves, move.uci],
        status: move.status,
        result: move.result,
        termination: move.termination,
      }
    })
    setClocks(c => (c ? { whiteMs: move.whiteMs, blackMs: move.blackMs, since: Date.now() } : c))
  }, [])

  useHubEvent<Move>(connection, 'MoveMade', applyMove)

  useHubEvent<GameEnded>(connection, 'GameEnded', ended =>
    setGame(g => (g && g.id === ended.gameId
      ? { ...g, status: 'finished', result: ended.result, termination: ended.termination }
      : g)))

  useEffect(() => {
    if (!connection) return

    let active = true
    connection.onreconnected(() => {
      if (active) load()
    })

    return () => {
      active = false
    }
  }, [connection, load])

  const sendMove = useCallback((uci: string) => {
    if (!id) return
    setError(null)
    makeMove(id, uci)
      .then(applyMove)
      .catch(err => setError((err as Error).message))
  }, [id, applyMove])

  return { game, clocks, error, sendMove }
}
