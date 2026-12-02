import { Link, useParams } from 'react-router-dom'
import type { HubConnection } from '@microsoft/signalr'
import { Chessboard, type PieceDropHandlerArgs, type PieceHandlerArgs } from 'react-chessboard'
import type { Game, User } from './api'
import { useGame } from './hooks/useGame'
import { useNow } from './hooks/useNow'

type Props = {
  user: User
  connection: HubConnection | null
}

const terminationText: Record<string, string> = {
  checkmate: 'checkmate',
  stalemate: 'stalemate',
  repetition: 'threefold repetition',
  insufficientMaterial: 'insufficient material',
  timeout: 'timeout',
  resignation: 'resignation',
  agreement: 'agreement',
  abandoned: 'abandonment',
}

export function GamePage({ user, connection }: Props) {
  const { id } = useParams<{ id: string }>()
  const { game, clocks, error, sendMove, resign, abort } = useGame(id, connection)
  const now = useNow(250)

  if (error && !game) return <main><p className="error">{error}</p><Link to="/">Back</Link></main>
  if (!game || !clocks) return null

  const myColor = user.username === game.whiteUsername ? 'white' : user.username === game.blackUsername ? 'black' : null
  const turn = game.fen.split(' ')[1] === 'w' ? 'white' : 'black'
  const over = game.status === 'finished' || game.status === 'aborted'
  const myTurn = !over && myColor === turn

  function clockMs(color: 'white' | 'black') {
    const base = color === 'white' ? clocks!.whiteMs : clocks!.blackMs
    const running = game!.status === 'playing' && turn === color
    return Math.max(0, running ? base - (now - clocks!.since) : base)
  }

  function canDragPiece({ piece }: PieceHandlerArgs) {
    return myTurn && piece.pieceType[0] === myColor![0]
  }

  function handlePieceDrop({ piece, sourceSquare, targetSquare }: PieceDropHandlerArgs) {
    if (!targetSquare || !myTurn || sourceSquare === targetSquare) return false

    const promotes = piece.pieceType[1] === 'P' && (targetSquare[1] === '8' || targetSquare[1] === '1')
    const uci = sourceSquare + targetSquare + (promotes ? 'q' : '')

    sendMove(uci)

    return false
  }

  const canResign = myColor !== null && game.status === 'playing'
  const canAbort = myColor !== null && game.status === 'created'

  function handleResign() {
    if (window.confirm('Resign this game?')) resign()
  }

  const top = myColor === 'black' ? 'white' : 'black'
  const bottom = top === 'white' ? 'black' : 'white'
  const name = (color: 'white' | 'black') => (color === 'white' ? game.whiteUsername : game.blackUsername)

  return (
    <main className="game-page">
      <PlayerBar name={name(top)} ms={clockMs(top)} active={!over && turn === top} />

      <div className="board">
        <Chessboard
          options={{
            position: game.fen,
            boardOrientation: myColor ?? 'white',
            canDragPiece,
            onPieceDrop: handlePieceDrop,
          }}
        />
      </div>

      <PlayerBar name={name(bottom)} ms={clockMs(bottom)} active={!over && turn === bottom} />

      <p className="status">{statusText(game, turn, myColor)}</p>
      {(canResign || canAbort) && (
        <div className="game-actions">
          {canResign && <button className="secondary" onClick={handleResign}>Resign</button>}
          {canAbort && <button className="secondary" onClick={abort}>Abort</button>}
        </div>
      )}
      {error && <p className="error">{error}</p>}
      {over && <Link to="/">Back to challenges</Link>}
    </main>
  )
}

function PlayerBar({ name, ms, active }: { name: string; ms: number; active: boolean }) {
  return (
    <div className={`player-bar${active ? ' active' : ''}`}>
      <span>{name}</span>
      <span className="clock">{formatClock(ms)}</span>
    </div>
  )
}

function formatClock(ms: number) {
  const totalSeconds = Math.ceil(ms / 1000)
  const minutes = Math.floor(totalSeconds / 60)
  const seconds = totalSeconds % 60
  return `${minutes}:${seconds.toString().padStart(2, '0')}`
}

function statusText(game: Game, turn: 'white' | 'black', myColor: 'white' | 'black' | null) {
  if (game.status === 'finished' && game.result) {
    const how = game.termination ? ` by ${terminationText[game.termination]}` : ''
    if (game.result === 'draw') return `Draw${how}`
    const winner = game.result === 'whiteWins' ? game.whiteUsername : game.blackUsername
    return `${winner} wins${how}`
  }
  if (game.status === 'aborted') return 'Game aborted'
  if (myColor === null) return `${turn === 'white' ? 'White' : 'Black'} to move`
  const waitingForFirstMoves = game.status === 'created' ? ' (clocks start after both first moves)' : ''
  return (turn === myColor ? 'Your move' : 'Opponent to move') + waitingForFirstMoves
}
