import { useEffect, useState } from 'react'
import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr'
import type { User } from '../api'

// Opens one SignalR connection while a user is logged in and closes it on logout
export function useHubConnection(user: User | null) {
  const [connection, setConnection] = useState<HubConnection | null>(null)

  useEffect(() => {
    if (!user) return

    const hub = new HubConnectionBuilder()
      .withUrl('/hubs/play')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    hub.start().catch(err => console.warn('Hub connection failed', err))
    setConnection(hub)

    return () => {
      hub.stop()
      setConnection(null)
    }
  }, [user])

  return connection
}
