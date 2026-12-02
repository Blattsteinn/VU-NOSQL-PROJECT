import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { getNextPuzzle, getPuzzleProgress, type PuzzleDifficulty, type PuzzleProgress } from './api'

const difficulties: { value: PuzzleDifficulty; label: string; ratings: string }[] = [
  { value: 'easy', label: 'Easy', ratings: 'under 1200' },
  { value: 'medium', label: 'Medium', ratings: '1200–1800' },
  { value: 'hard', label: 'Hard', ratings: 'over 1800' },
]

export function PuzzlesPage() {
  const navigate = useNavigate()
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [progress, setProgress] = useState<PuzzleProgress[]>([])

  useEffect(() => {
    getPuzzleProgress()
      .then(setProgress)
      .catch(err => setError((err as Error).message))
  }, [])

  function progressText(difficulty: PuzzleDifficulty) {
    const p = progress.find(item => item.difficulty === difficulty)
    return p ? `${p.solved.toLocaleString()} / ${p.total.toLocaleString()} solved` : ''
  }

  function start(difficulty: PuzzleDifficulty) {
    setLoading(true)
    setError(null)
    getNextPuzzle(difficulty)
      .then(puzzle => navigate(`/puzzles/${puzzle.id}`))
      .catch(err => setError((err as Error).message))
      .finally(() => setLoading(false))
  }

  return (
    <main>
      <h1>Puzzles</h1>
      <p className="muted">Pick a difficulty to get a puzzle you haven't solved yet.</p>
      <div className="difficulties">
        {difficulties.map(d => (
          <button key={d.value} disabled={loading} onClick={() => start(d.value)}>
            {d.label}
            <span className="difficulty-ratings">{d.ratings}</span>
            <span className="difficulty-ratings">{progressText(d.value)}</span>
          </button>
        ))}
      </div>
      {error && <p className="error">{error}</p>}
    </main>
  )
}
