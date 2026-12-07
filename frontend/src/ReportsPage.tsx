import { useCallback, useMemo, useState, type ReactNode } from 'react'
import {
  getColorReport,
  getGameLengthReport,
  getOpeningReport,
  getPuzzleReport,
  getTerminationReport,
  getThinkingTimeReport,
  type Period,
} from './api'
import { useReport } from './hooks/useReport'
import { terminationText } from './terminationText'

type Column<T> = {
  header: string
  value: (row: T) => ReactNode
  numeric?: boolean
}

export function ReportsPage({ isAdmin }: { isAdmin: boolean }) {
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const period = useMemo(() => ({ from, to }), [from, to])

  return (
    <main className="reports-page">
      <h1>Reports</h1>
      <div className="report-filters">
        <label>
          From
          <input type="date" value={from} onChange={e => setFrom(e.target.value)} />
        </label>
        <label>
          To
          <input type="date" value={to} onChange={e => setTo(e.target.value)} />
        </label>
      </div>

      <OpeningsReport period={period} />
      {isAdmin ? (
        <>
          <TerminationsReport period={period} />
          <ColorsReport period={period} />
          <GameLengthReport period={period} />
          <ThinkingTimeReport period={period} />
          <PuzzlesReport period={period} />
        </>
      ) : (
        <p>The other reports are only for admins.</p>
      )}
    </main>
  )
}

function OpeningsReport({ period }: { period: Period }) {
  const [minRating, setMinRating] = useState('')
  const [maxRating, setMaxRating] = useState('')
  const load = useCallback(
    () => getOpeningReport(period, ratingOrNull(minRating), ratingOrNull(maxRating)),
    [period, minRating, maxRating],
  )
  const { data, error } = useReport(load)

  return (
    <ReportSection title="Opening stats" description="The 20 most played opening families and white's score with each.">
      <div className="report-filters">
        <label>
          Min rating
          <input type="number" value={minRating} onChange={e => setMinRating(e.target.value)} />
        </label>
        <label>
          Max rating
          <input type="number" value={maxRating} onChange={e => setMaxRating(e.target.value)} />
        </label>
      </div>
      <ReportBody error={error} rows={data} columns={[
        { header: 'Opening', value: r => r.openingFamily },
        { header: 'Games', value: r => r.gameCount, numeric: true },
        { header: 'White wins', value: r => r.whiteWins, numeric: true },
        { header: 'Draws', value: r => r.draws, numeric: true },
        { header: 'Black wins', value: r => r.blackWins, numeric: true },
        { header: 'White score', value: r => `${r.whiteScorePercent}%`, numeric: true },
      ]} />
    </ReportSection>
  )
}

function TerminationsReport({ period }: { period: Period }) {
  const load = useCallback(() => getTerminationReport(period), [period])
  const { data, error } = useReport(load)

  return (
    <ReportSection title="How games end" description="Share of each ending, by category.">
      <ReportBody error={error} rows={data} columns={[
        { header: 'Category', value: r => r.category },
        { header: 'Ending', value: r => terminationText[r.termination] },
        { header: 'Games', value: r => r.gameCount, numeric: true },
        { header: 'Share', value: r => `${r.percent}%`, numeric: true },
      ]} />
    </ReportSection>
  )
}

function ColorsReport({ period }: { period: Period }) {
  const [bandSize, setBandSize] = useState(200)
  const load = useCallback(() => getColorReport(period, bandSize), [period, bandSize])
  const { data, error } = useReport(load)

  return (
    <ReportSection title="White vs black" description="Score for each colour by rating band (the two players' average Elo).">
      <div className="report-filters">
        <label>
          Band size
          <select value={bandSize} onChange={e => setBandSize(Number(e.target.value))}>
            {[100, 200, 500].map(size => <option key={size} value={size}>{size}</option>)}
          </select>
        </label>
      </div>
      <ReportBody error={error} rows={data} columns={[
        { header: 'Rating', value: r => `${r.bandFrom}–${r.bandTo}` },
        { header: 'Games', value: r => r.gameCount, numeric: true },
        { header: 'White wins', value: r => r.whiteWins, numeric: true },
        { header: 'Draws', value: r => r.draws, numeric: true },
        { header: 'Black wins', value: r => r.blackWins, numeric: true },
        { header: 'White score', value: r => `${r.whiteScorePercent}%`, numeric: true },
        { header: 'Black score', value: r => `${r.blackScorePercent}%`, numeric: true },
      ]} />
    </ReportSection>
  )
}

function GameLengthReport({ period }: { period: Period }) {
  const load = useCallback(() => getGameLengthReport(period), [period])
  const { data, error } = useReport(load)

  return (
    <ReportSection title="Game length" description="Average moves and duration by category.">
      <ReportBody error={error} rows={data} columns={[
        { header: 'Category', value: r => r.category },
        { header: 'Games', value: r => r.gameCount, numeric: true },
        { header: 'Average moves', value: r => r.averageMoves, numeric: true },
        { header: 'Average duration', value: r => formatDuration(r.averageDurationSeconds), numeric: true },
      ]} />
    </ReportSection>
  )
}

function ThinkingTimeReport({ period }: { period: Period }) {
  const load = useCallback(() => getThinkingTimeReport(period), [period])
  const { data, error } = useReport(load)

  return (
    <ReportSection
      title="Thinking time"
      description="Average thinking time per move by category and phase (opening: moves 1–10, middlegame: 11–30, endgame: the rest)."
    >
      <ReportBody error={error} rows={data} columns={[
        { header: 'Category', value: r => r.category },
        { header: 'Phase', value: r => r.phase },
        { header: 'Moves', value: r => r.moveCount.toLocaleString(), numeric: true },
        { header: 'Average think', value: r => `${(r.averageThinkMs / 1000).toFixed(1)} s`, numeric: true },
      ]} />
    </ReportSection>
  )
}

function PuzzlesReport({ period }: { period: Period }) {
  const load = useCallback(() => getPuzzleReport(period), [period])
  const { data, error } = useReport(load)

  const columns = (first: string): Column<{ name: string; attemptCount: number; solvedPercent: number; averageWrongMoves: number }>[] => [
    { header: first, value: r => r.name },
    { header: 'Attempts', value: r => r.attemptCount, numeric: true },
    { header: 'Solved', value: r => `${r.solvedPercent}%`, numeric: true },
    { header: 'Average wrong moves', value: r => r.averageWrongMoves, numeric: true },
  ]

  return (
    <ReportSection title="Puzzle solve rate" description="Share of puzzles solved (not given up) and average wrong moves.">
      <ReportBody error={error} rows={data?.byDifficulty ?? null} columns={columns('Difficulty')} />
      {data && <ReportBody error={null} rows={data.byTheme} columns={columns('Theme')} />}
    </ReportSection>
  )
}

function ReportSection({ title, description, children }: { title: string; description: string; children: ReactNode }) {
  return (
    <section className="report">
      <h2>{title}</h2>
      <p className="muted">{description}</p>
      {children}
    </section>
  )
}

function ReportBody<T>({ error, rows, columns }: { error: string | null; rows: T[] | null; columns: Column<T>[] }) {
  if (error) return <p className="error">{error}</p>
  if (!rows) return <p className="muted">Loading…</p>
  if (rows.length === 0) return <p className="muted">No data for this period.</p>

  return (
    <table className="stats-table">
      <thead>
        <tr>
          {columns.map(c => <th key={c.header} className={c.numeric ? 'numeric' : undefined}>{c.header}</th>)}
        </tr>
      </thead>
      <tbody>
        {rows.map((row, i) => (
          <tr key={i}>
            {columns.map(c => <td key={c.header} className={c.numeric ? 'numeric' : undefined}>{c.value(row)}</td>)}
          </tr>
        ))}
      </tbody>
    </table>
  )
}

function ratingOrNull(value: string) {
  return value === '' ? null : Number(value)
}

function formatDuration(totalSeconds: number) {
  const minutes = Math.floor(totalSeconds / 60)
  const seconds = Math.round(totalSeconds % 60)
  return `${minutes}:${seconds.toString().padStart(2, '0')}`
}
