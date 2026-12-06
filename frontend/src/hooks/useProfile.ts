import { useEffect, useState } from 'react'
import { getPersonalStats, getProfile, type PersonalStats, type Profile } from '../api'

export function useProfile(username: string) {
  const [profile, setProfile] = useState<Profile | null>(null)
  const [stats, setStats] = useState<PersonalStats | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    getProfile(username)
      .then(setProfile)
      .catch(err => setError((err as Error).message))
    getPersonalStats(username)
      .then(setStats)
      .catch(err => setError((err as Error).message))
  }, [username])

  return { profile, stats, error }
}
