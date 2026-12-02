import { useEffect } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { Chessboard, type PieceDropHandlerArgs, type PieceHandlerArgs } from 'react-chessboard'
import { usePuzzle, type PlayerColor, type PuzzleStatus } from './hooks/usePuzzle'

const backToPuzzlesAfterMs = 1500

export function PuzzlePage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { puzzle, fen, playerColor, status, movesPlayed, solution, lastMoveWasWrong, error, playMove, showSolution } = usePuzzle(id)

  useEffect(() => {
    if (status !== 'solved') return
    const timer = setTimeout(() => navigate('/puzzles'), backToPuzzlesAfterMs)
    return () => clearTimeout(timer)
  }, [status, navigate])

  if (error && !puzzle) return <main><p className="error">{error}</p><Link to="/puzzles">Back to puzzles</Link></main>
  if (!puzzle || !fen) return null

  function canDragPiece({ piece }: PieceHandlerArgs) {
    return status === 'playing' && piece.pieceType[0] === playerColor[0]
  }

  function handlePieceDrop({ piece, sourceSquare, targetSquare }: PieceDropHandlerArgs) {
    if (!targetSquare || sourceSquare === targetSquare) return false

    const promotes = piece.pieceType[1] === 'P' && (targetSquare[1] === '8' || targetSquare[1] === '1')
    playMove(sourceSquare + targetSquare + (promotes ? 'q' : ''))

    return false
  }

  return (
    <main className="game-page">
      <div className="puzzle-info">
        <span>Rating <strong>{puzzle.rating}</strong> · {puzzle.difficulty}</span>
        <span className="muted">{puzzle.themes.join(', ')}</span>
      </div>

      <div className="board">
        <Chessboard
          options={{
            position: fen,
            boardOrientation: playerColor,
            canDragPiece,
            onPieceDrop: handlePieceDrop,
          }}
        />
      </div>

      <p className="status">{statusText(status, playerColor, movesPlayed, puzzle.playerMoveCount)}</p>
      {lastMoveWasWrong && <p className="error status-note">Wrong move, try again</p>}
      {status === 'revealed' && solution && <p className="muted solution">Solution: {solution.join(' ')}</p>}
      {error && <p className="error">{error}</p>}
      {status === 'playing' && (
        <div className="game-actions">
          <button className="secondary" onClick={showSolution}>Show solution</button>
        </div>
      )}
      {status === 'revealed' && <Link to="/puzzles">Back to puzzles</Link>}
    </main>
  )
}

function statusText(status: PuzzleStatus, playerColor: PlayerColor, movesPlayed: number, playerMoveCount: number) {
  if (status === 'solved') return 'Solved! Back to puzzles…'
  if (status === 'revealed') return 'Solution shown'
  if (status === 'checking') return 'Checking…'
  return `Find the best move for ${playerColor} (${movesPlayed + 1} of ${playerMoveCount})`
}
