import { useState } from 'react'
import { Chess } from 'chess.js'
import { Chessboard, type PieceDropHandlerArgs } from 'react-chessboard'
import { logout, type User } from './api'

type Props = {
  user: User
  onLogout: () => void
}

export function BoardPage({ user, onLogout }: Props) {
  const [game] = useState(() => new Chess())
  const [fen, setFen] = useState(game.fen())

  function handlePieceDrop({ sourceSquare, targetSquare }: PieceDropHandlerArgs) {
    if (!targetSquare) return false
    try {
      game.move({ from: sourceSquare, to: targetSquare, promotion: 'q' })
    } catch {
      return false
    }
    setFen(game.fen())
    return true
  }

  function handleReset() {
    game.reset()
    setFen(game.fen())
  }

  async function handleLogout() {
    try {
      await logout()
    } finally {
      onLogout()
    }
  }

  return (
    <main className="board-page">
      <header>
        <span>Logged in as <strong>{user.username}</strong></span>
        <button onClick={handleLogout}>Log out</button>
      </header>

      <div className="board">
        <Chessboard options={{ position: fen, onPieceDrop: handlePieceDrop }} />
      </div>

      <p>{game.isGameOver() ? 'Game over' : `${game.turn() === 'w' ? 'White' : 'Black'} to move`}</p>
      <button onClick={handleReset}>New board</button>
    </main>
  )
}
