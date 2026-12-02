export type User = {
  id: string
  username: string
  email: string
  birthYear: number
  createdAt: string
}

export type RegisterRequest = {
  username: string
  email: string
  password: string
  birthYear: number
}

export type Color = 'white' | 'black'
export type GameStatus = 'created' | 'playing' | 'finished' | 'aborted'
export type GameResult = 'whiteWins' | 'blackWins' | 'draw'
export type Termination = 'checkmate' | 'stalemate' | 'repetition' | 'insufficientMaterial' | 'timeout' | 'resignation' | 'agreement' | 'abandoned'

export type Challenge = {
  id: string
  fromUsername: string
  toUsername: string
  preset: 'classic'
  color: Color
  expiresAt: string
}

export type ChallengeList = {
  incoming: Challenge[]
  outgoing: Challenge[]
}

export type Game = {
  id: string
  whiteUsername: string
  blackUsername: string
  preset: 'classic' | null
  status: GameStatus
  fen: string
  whiteMs: number
  blackMs: number
  moves: string[]
  createdAt: string
  lastMoveAt: string | null
  result: GameResult | null
  termination: Termination | null
}

export type Move = {
  gameId: string
  uci: string
  san: string
  fen: string
  whiteMs: number
  blackMs: number
  ply: number
  status: GameStatus
  result: GameResult | null
  termination: Termination | null
}

export type GameAborted = {
  gameId: string
}

export type GameEnded = {
  gameId: string
  result: GameResult
  termination: Termination
}

type ProblemDetails = {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const response = await fetch(`/api/v1${path}`, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  })

  if (!response.ok) {
    const problem: ProblemDetails = await response.json().catch(() => ({}))
    const firstValidationError = problem.errors ? Object.values(problem.errors)[0]?.[0] : undefined
    throw new Error(firstValidationError ?? problem.detail ?? problem.title ?? `Request failed (${response.status})`)
  }

  return response.status === 204 ? (undefined as T) : response.json()
}

export const getMe = () => request<User>('GET', '/auth/me')
export const login = (username: string, password: string) => request<User>('POST', '/auth/login', { username, password })
export const register = (req: RegisterRequest) => request<User>('POST', '/auth/register', req)
export const logout = () => request<void>('POST', '/auth/logout')

export const getChallenges = () => request<ChallengeList>('GET', '/challenges')
export const createChallenge = (username: string, color: Color) => request<Challenge>('POST', '/challenges', { username, color })
export const acceptChallenge = (id: string) => request<Game>('POST', `/challenges/${id}/accept`)
export const declineChallenge = (id: string) => request<void>('POST', `/challenges/${id}/decline`)
export const cancelChallenge = (id: string) => request<void>('DELETE', `/challenges/${id}`)

export const getGame = (id: string) => request<Game>('GET', `/games/${id}`)
export const getCurrentGame = () => request<Game>('GET', '/games/current')
export const makeMove = (id: string, uci: string) => request<Move>('POST', `/games/${id}/moves`, { uci })
export const resignGame = (id: string) => request<void>('POST', `/games/${id}/resign`)
export const abortGame = (id: string) => request<void>('POST', `/games/${id}/abort`)
