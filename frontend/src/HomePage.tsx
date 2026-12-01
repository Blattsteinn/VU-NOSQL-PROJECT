import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import type { HubConnection } from '@microsoft/signalr'
import {
  acceptChallenge,
  cancelChallenge,
  createChallenge,
  declineChallenge,
  getChallenges,
  getCurrentGame,
  type Challenge,
  type Color,
  type Game,
} from './api'
import { useHubEvent } from './hooks/useHubEvent'
import { useNow } from './hooks/useNow'

type Props = {
  connection: HubConnection | null
}

export function HomePage({ connection }: Props) {
  const navigate = useNavigate()
  const [incoming, setIncoming] = useState<Challenge[]>([])
  const [outgoing, setOutgoing] = useState<Challenge[]>([])
  const [username, setUsername] = useState('')
  const [color, setColor] = useState<Color>('white')
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [currentGame, setCurrentGame] = useState<Game | null>(null)
  const now = useNow(1000)

  useEffect(() => {
    getChallenges()
      .then(list => {
        setIncoming(list.incoming)
        setOutgoing(list.outgoing)
      })
      .catch(err => setError((err as Error).message))

    getCurrentGame()
      .then(setCurrentGame)
      .catch(() => setCurrentGame(null))
  }, [])

  useHubEvent<Challenge>(connection, 'ChallengeReceived', c =>
    setIncoming(list => [...list.filter(x => x.id !== c.id), c]))

  useHubEvent<Challenge>(connection, 'ChallengeCancelled', c =>
    setIncoming(list => list.filter(x => x.id !== c.id)))

  useHubEvent<Challenge>(connection, 'ChallengeDeclined', c => {
    setOutgoing(list => list.filter(x => x.id !== c.id))
    setNotice(`${c.toUsername} declined your challenge`)
  })

  useHubEvent<Game>(connection, 'GameStarted', game => navigate(`/games/${game.id}`))

  async function run(action: () => Promise<void>) {
    setError(null)
    setNotice(null)
    try {
      await action()
    } catch (err) {
      setError((err as Error).message)
    }
  }

  function handleChallenge(e: FormEvent) {
    e.preventDefault()
    run(async () => {
      const challenge = await createChallenge(username, color)
      setOutgoing(list => [...list, challenge])
      setUsername('')
    })
  }

  const handleAccept = (c: Challenge) => run(async () => {
    const game = await acceptChallenge(c.id)
    navigate(`/games/${game.id}`)
  })

  const handleDecline = (c: Challenge) => run(async () => {
    await declineChallenge(c.id)
    setIncoming(list => list.filter(x => x.id !== c.id))
  })

  const handleCancel = (c: Challenge) => run(async () => {
    await cancelChallenge(c.id)
    setOutgoing(list => list.filter(x => x.id !== c.id))
  })

  const secondsLeft = (c: Challenge) => Math.max(0, Math.ceil((Date.parse(c.expiresAt) - now) / 1000))
  const live = (list: Challenge[]) => list.filter(c => secondsLeft(c) > 0)

  return (
    <main>
      {currentGame && (
        <p className="current-game">
          You're playing {currentGame.whiteUsername} vs {currentGame.blackUsername}.{' '}
          <Link to={`/games/${currentGame.id}`}>Return to your game</Link>
        </p>
      )}

      <form onSubmit={handleChallenge}>
        <h2>Challenge a player</h2>
        <label>
          Username
          <input value={username} onChange={e => setUsername(e.target.value)} required />
        </label>
        <label>
          Your colour
          <select value={color} onChange={e => setColor(e.target.value as Color)}>
            <option value="white">White</option>
            <option value="black">Black</option>
          </select>
        </label>
        <p className="muted">Classic: 30 minutes per player</p>
        <button type="submit">Send challenge</button>
      </form>

      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      <section>
        <h2>Incoming challenges</h2>
        {live(incoming).length === 0 && <p className="muted">None</p>}
        <ul className="challenges">
          {live(incoming).map(c => (
            <li key={c.id}>
              <span>
                <strong>{c.fromUsername}</strong> plays {c.color} · {secondsLeft(c)} s
              </span>
              <span className="actions">
                <button onClick={() => handleAccept(c)}>Accept</button>
                <button className="secondary" onClick={() => handleDecline(c)}>Decline</button>
              </span>
            </li>
          ))}
        </ul>
      </section>

      <section>
        <h2>Outgoing challenges</h2>
        {live(outgoing).length === 0 && <p className="muted">None</p>}
        <ul className="challenges">
          {live(outgoing).map(c => (
            <li key={c.id}>
              <span>
                To <strong>{c.toUsername}</strong>, you play {c.color} · {secondsLeft(c)} s
              </span>
              <span className="actions">
                <button className="secondary" onClick={() => handleCancel(c)}>Cancel</button>
              </span>
            </li>
          ))}
        </ul>
      </section>
    </main>
  )
}
