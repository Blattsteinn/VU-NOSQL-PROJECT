import { useState, type FormEvent } from 'react'
import { login, register, type User } from './api'

type Props = {
  onLogin: (user: User) => void
}

export function LoginPage({ onLogin }: Props) {
  const [mode, setMode] = useState<'login' | 'register'>('login')
  const [username, setUsername] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [birthYear, setBirthYear] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function handleSubmit(e: FormEvent) {
    e.preventDefault()
    setError(null)
    setBusy(true)
    try {
      if (mode === 'register') {
        await register({ username, email, password, birthYear: Number(birthYear) })
      }
      onLogin(await login(username, password))
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  function switchMode() {
    setMode(mode === 'login' ? 'register' : 'login')
    setError(null)
  }

  return (
    <main className="login">
      <h1>Chessing</h1>
      <form onSubmit={handleSubmit}>
        <h2>{mode === 'login' ? 'Log in' : 'Create account'}</h2>

        <label>
          Username
          <input value={username} onChange={e => setUsername(e.target.value)} required autoComplete="username" />
        </label>

        {mode === 'register' && (
          <label>
            Email
            <input type="email" value={email} onChange={e => setEmail(e.target.value)} required autoComplete="email" />
          </label>
        )}

        <label>
          Password
          <input
            type="password"
            value={password}
            onChange={e => setPassword(e.target.value)}
            required
            autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
          />
        </label>

        {mode === 'register' && (
          <label>
            Birth year
            <input type="number" value={birthYear} onChange={e => setBirthYear(e.target.value)} required min={1900} max={2026} />
          </label>
        )}

        {error && <p className="error">{error}</p>}

        <button type="submit" disabled={busy}>
          {mode === 'login' ? 'Log in' : 'Register'}
        </button>

        <button type="button" className="link" onClick={switchMode}>
          {mode === 'login' ? 'No account? Register' : 'Have an account? Log in'}
        </button>
      </form>
    </main>
  )
}
