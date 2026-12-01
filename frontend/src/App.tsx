import { useEffect, useState } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { getMe, logout, type User } from './api'
import { useHubConnection } from './hooks/useHubConnection'
import { LoginPage } from './LoginPage'
import { HomePage } from './HomePage'
import { GamePage } from './GamePage'

export default function App() {
  const [user, setUser] = useState<User | null>(null)
  const [loading, setLoading] = useState(true)

  const connection = useHubConnection(user)

  useEffect(() => {
    getMe()
      .then(setUser)
      .catch(() => setUser(null))
      .finally(() => setLoading(false))
  }, [])

  async function handleLogout() {
    try {
      await logout()
    } finally {
      setUser(null)
    }
  }

  if (loading) return null

  if (!user) {
    return (
      <Routes>
        <Route path="/login" element={<LoginPage onLogin={setUser} />} />
        <Route path="*" element={<Navigate to="/login" replace />} />
      </Routes>
    )
  }

  return (
    <>
      <header className="top-bar">
        <span>Logged in as <strong>{user.username}</strong></span>
        <button onClick={handleLogout}>Log out</button>
      </header>
      <Routes>
        <Route path="/" element={<HomePage connection={connection} />} />
        <Route path="/games/:id" element={<GamePage user={user} connection={connection} />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </>
  )
}
