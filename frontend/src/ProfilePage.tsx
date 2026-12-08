import { Link, useParams } from 'react-router-dom'
import type { Color, PlayerResult, ResultCounts } from './api'
import { useProfile } from './hooks/useProfile'
import { useMatchHistory } from './hooks/useMatchHistory'
import { terminationText } from './terminationText'

const resultLabel: Record<PlayerResult, string> = { win: 'Won', draw: 'Draw', loss: 'Lost' }

export function ProfilePage() {
  const { username } = useParams<{ username: string }>()
  if (!username) return null

  return <Profile key={username} username={username} />
}

function Profile({ username }: { username: string }) {
  const { profile, stats, error } = useProfile(username)

  if (error && !profile) return <main><p className="error">{error}</p></main>
  if (!profile) return null

  return (
    <main className="profile-page">
      <div>
        <h1>{profile.username}</h1>
        <p className="muted center">Member since {new Date(profile.createdAt).toLocaleDateString()}</p>
      </div>

      <div className="record">
        <RecordTile label="Wins" value={profile.wins} />
        <RecordTile label="Draws" value={profile.draws} />
        <RecordTile label="Losses" value={profile.losses} />
      </div>

      {stats && (
        <>
          <section>
            <h2>By colour</h2>
            {stats.byColor.length === 0
              ? <p className="muted">No games yet.</p>
              : <ResultsTable firstColumn="Colour" rows={stats.byColor.map(r => ({ ...r, name: capitalize(r.color) }))} />}
          </section>
          <section>
            <h2>Openings</h2>
            {stats.openings.length === 0
              ? <p className="muted">No games with a known opening yet.</p>
              : <ResultsTable firstColumn="Opening" rows={stats.openings.map(r => ({ ...r, name: r.openingFamily }))} />}
          </section>
        </>
      )}

      <MatchHistory username={profile.username} />
    </main>
  )
}

function RecordTile({ label, value }: { label: string; value: number }) {
  return (
    <div className="record-tile">
      <span className="record-value">{value.toLocaleString()}</span>
      <span className="muted">{label}</span>
    </div>
  )
}

function ResultsTable({ firstColumn, rows }: { firstColumn: string; rows: (ResultCounts & { name: string })[] }) {
  return (
    <table className="stats-table">
      <thead>
        <tr>
          <th>{firstColumn}</th>
          <th>Games</th>
          <th>W</th>
          <th>D</th>
          <th>L</th>
          <th>Score</th>
        </tr>
      </thead>
      <tbody>
        {rows.map(r => (
          <tr key={r.name}>
            <td>{r.name}</td>
            <td>{r.gameCount}</td>
            <td>{r.wins}</td>
            <td>{r.draws}</td>
            <td>{r.losses}</td>
            <td>{r.scorePercent}%</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}

function MatchHistory({ username }: { username: string }) {
  const { history, result, color, page, pageCount, error, filterByResult, filterByColor, setPage } = useMatchHistory(username)

  return (
    <section>
      <h2>Match history</h2>
      <div className="history-filters">
        <select value={result ?? ''} onChange={e => filterByResult((e.target.value || null) as PlayerResult | null)}>
          <option value="">All results</option>
          <option value="win">Wins</option>
          <option value="draw">Draws</option>
          <option value="loss">Losses</option>
        </select>
        <select value={color ?? ''} onChange={e => filterByColor((e.target.value || null) as Color | null)}>
          <option value="">Both colours</option>
          <option value="white">White</option>
          <option value="black">Black</option>
        </select>
      </div>

      {error && <p className="error">{error}</p>}
      {history && history.items.length === 0 && <p className="muted">No games found.</p>}

      {history && history.items.length > 0 && (
        <ul className="challenges">
          {history.items.map(g => (
            <li key={g.gameId}>
              <span>
                <strong className={`result-${g.result}`}>{resultLabel[g.result]}</strong>
                {' as '}{g.color}{' vs '}
                <Link to={`/users/${g.opponentUsername}`}>{g.opponentUsername}</Link>
                <span className="muted history-details">
                  {g.opening && `${g.opening} · `}
                  {terminationText[g.termination]} · {g.moveCount} moves · {new Date(g.finishedAt).toLocaleDateString()}
                </span>
              </span>
              <Link to={`/games/${g.gameId}`}>View</Link>
            </li>
          ))}
        </ul>
      )}

      {pageCount > 1 && (
        <div className="pager">
          <button className="secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</button>
          <span className="muted">Page {page} of {pageCount}</span>
          <button className="secondary" disabled={page >= pageCount} onClick={() => setPage(page + 1)}>Next</button>
        </div>
      )}
    </section>
  )
}

function capitalize(text: string) {
  return text[0].toUpperCase() + text.slice(1)
}
