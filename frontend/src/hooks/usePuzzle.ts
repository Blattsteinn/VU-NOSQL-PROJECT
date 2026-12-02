import { useCallback, useEffect, useRef, useState } from 'react'
import { Chess } from 'chess.js'
import { attemptPuzzle, getPuzzle, showPuzzleSolution, type Puzzle } from '../api'

export type PuzzleStatus = 'playing' | 'checking' | 'solved' | 'revealed'
export type PlayerColor = 'white' | 'black'

function playUci(chess: Chess, uci: string) {
  return chess.move({ from: uci.slice(0, 2), to: uci.slice(2, 4), promotion: uci[4] })
}

function solutionInSan(puzzle: Puzzle, solution: string[]) {
  const chess = new Chess(puzzle.fen)
  playUci(chess, puzzle.opponentMove)
  return solution.map(uci => playUci(chess, uci).san)
}

export function usePuzzle(id: string | undefined) {
  const [puzzle, setPuzzle] = useState<Puzzle | null>(null)
  const [fen, setFen] = useState<string | null>(null)
  const [playerColor, setPlayerColor] = useState<PlayerColor>('white')
  const [status, setStatus] = useState<PuzzleStatus>('playing')
  const [movesPlayed, setMovesPlayed] = useState(0)
  const [solution, setSolution] = useState<string[] | null>(null)
  const [lastMoveWasWrong, setLastMoveWasWrong] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const chess = useRef(new Chess())
  const playerMoves = useRef<string[]>([])
  const wrongMoves = useRef(0)
  const startedAt = useRef(0)

  useEffect(() => {
    if (!id) return

    getPuzzle(id)
      .then(p => {
        chess.current = new Chess(p.fen)
        playUci(chess.current, p.opponentMove)
        setFen(chess.current.fen())
        setPlayerColor(chess.current.turn() === 'w' ? 'white' : 'black')
        setPuzzle(p)
        startedAt.current = Date.now()
      })
      .catch(err => setError((err as Error).message))
  }, [id])

  const takeBackLastMove = useCallback(() => {
    chess.current.undo()
    playerMoves.current = playerMoves.current.slice(0, -1)
    setFen(chess.current.fen())
    setMovesPlayed(playerMoves.current.length)
    setStatus('playing')
  }, [])

  const playMove = useCallback((uci: string) => {
    if (!puzzle || status !== 'playing') return false

    try {
      playUci(chess.current, uci)
    } catch {
      return false
    }

    setFen(chess.current.fen())
    playerMoves.current = [...playerMoves.current, uci]
    setMovesPlayed(playerMoves.current.length)
    setStatus('checking')
    setLastMoveWasWrong(false)
    setError(null)

    attemptPuzzle(puzzle.id, playerMoves.current, wrongMoves.current, Date.now() - startedAt.current)
      .then(result => {
        if (result.status === 'wrong') {
          wrongMoves.current += 1
          takeBackLastMove()
          setLastMoveWasWrong(true)
          return
        }

        if (result.status === 'continue' && result.opponentMove) {
          playUci(chess.current, result.opponentMove)
          setFen(chess.current.fen())
          setStatus('playing')
          return
        }

        setStatus('solved')
      })
      .catch(err => {
        takeBackLastMove()
        setError((err as Error).message)
      })

    return true
  }, [puzzle, status, takeBackLastMove])

  const showSolution = useCallback(() => {
    if (!puzzle || status !== 'playing') return

    setError(null)
    showPuzzleSolution(puzzle.id, wrongMoves.current, Date.now() - startedAt.current)
      .then(result => {
        setSolution(solutionInSan(puzzle, result.solution))
        setLastMoveWasWrong(false)
        setStatus('revealed')
      })
      .catch(err => setError((err as Error).message))
  }, [puzzle, status])

  return { puzzle, fen, playerColor, status, movesPlayed, solution, lastMoveWasWrong, error, playMove, showSolution }
}
