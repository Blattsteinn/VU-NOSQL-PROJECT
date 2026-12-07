export type User = {
  id: string
  username: string
  email: string
  birthYear: number
  role: 'user' | 'admin'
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

export type PuzzleDifficulty = 'easy' | 'medium' | 'hard'

export type Puzzle = {
  id: string
  fen: string
  opponentMove: string
  rating: number
  difficulty: PuzzleDifficulty
  themes: string[]
  playerMoveCount: number
}

export type PuzzleProgress = {
  difficulty: PuzzleDifficulty
  solved: number
  total: number
}

export type PuzzleAttemptResult = {
  status: 'continue' | 'solved' | 'wrong'
  opponentMove: string | null
  solution: string[] | null
}

export type PlayerResult = 'win' | 'draw' | 'loss'

export type Profile = {
  username: string
  createdAt: string
  wins: number
  draws: number
  losses: number
}

export type Paged<T> = {
  items: T[]
  page: number
  pageSize: number
  total: number
}

export type MatchHistoryItem = {
  gameId: string
  color: Color
  opponentUsername: string
  result: PlayerResult
  termination: Termination
  moveCount: number
  opening: string | null
  finishedAt: string
}

export type ResultCounts = {
  gameCount: number
  wins: number
  draws: number
  losses: number
  scorePercent: number
}

export type PersonalStats = {
  byColor: (ResultCounts & { color: Color })[]
  openings: (ResultCounts & { openingFamily: string })[]
}

export type Period = {
  from: string
  to: string
}

export type TerminationShare = {
  category: string
  termination: Termination
  gameCount: number
  percent: number
}

export type ColorScore = {
  bandFrom: number
  bandTo: number
  gameCount: number
  whiteWins: number
  draws: number
  blackWins: number
  whiteScorePercent: number
  blackScorePercent: number
}

export type OpeningStats = {
  openingFamily: string
  gameCount: number
  whiteWins: number
  draws: number
  blackWins: number
  whiteScorePercent: number
}

export type GameLength = {
  category: string
  gameCount: number
  averageMoves: number
  averageDurationSeconds: number
}

export type ThinkingTime = {
  category: string
  phase: 'opening' | 'middlegame' | 'endgame'
  moveCount: number
  averageThinkMs: number
}

export type PuzzleSolveRate = {
  name: string
  attemptCount: number
  solvedPercent: number
  averageWrongMoves: number
}

export type PuzzleSolveRates = {
  byDifficulty: PuzzleSolveRate[]
  byTheme: PuzzleSolveRate[]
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

export const getNextPuzzle = (difficulty: PuzzleDifficulty) => request<Puzzle>('GET', `/puzzles/next?difficulty=${difficulty}`)
export const getPuzzleProgress = () => request<PuzzleProgress[]>('GET', '/puzzles/progress')
export const getPuzzle = (id: string) => request<Puzzle>('GET', `/puzzles/${id}`)
export const attemptPuzzle = (id: string, moves: string[], wrongMoves: number, timeMs: number) =>
  request<PuzzleAttemptResult>('POST', `/puzzles/${id}/attempts`, { moves, wrongMoves, timeMs })
export const showPuzzleSolution = (id: string, wrongMoves: number, timeMs: number) =>
  request<{ solution: string[] }>('POST', `/puzzles/${id}/solution`, { wrongMoves, timeMs })

export const getProfile = (username: string) => request<Profile>('GET', `/users/${encodeURIComponent(username)}`)
export const getPersonalStats = (username: string) => request<PersonalStats>('GET', `/users/${encodeURIComponent(username)}/stats`)
export const getMatchHistory = (username: string, result: PlayerResult | null, color: Color | null, page: number) => {
  const params = new URLSearchParams({ page: String(page), pageSize: '20' })
  if (result) params.set('result', result)
  if (color) params.set('color', color)
  return request<Paged<MatchHistoryItem>>('GET', `/users/${encodeURIComponent(username)}/games?${params}`)
}

function analyticsPath(report: string, params: Record<string, string | number | null>) {
  const query = new URLSearchParams()
  for (const [name, value] of Object.entries(params)) {
    if (value !== null && value !== '') query.set(name, String(value))
  }
  return `/analytics/${report}?${query}`
}

export const getTerminationReport = (period: Period) =>
  request<TerminationShare[]>('GET', analyticsPath('terminations', period))
export const getColorReport = (period: Period, bandSize: number) =>
  request<ColorScore[]>('GET', analyticsPath('colors', { ...period, bandSize }))
export const getOpeningReport = (period: Period, minRating: number | null, maxRating: number | null) =>
  request<OpeningStats[]>('GET', analyticsPath('openings', { ...period, minRating, maxRating }))
export const getGameLengthReport = (period: Period) =>
  request<GameLength[]>('GET', analyticsPath('game-length', period))
export const getThinkingTimeReport = (period: Period) =>
  request<ThinkingTime[]>('GET', analyticsPath('thinking-time', period))
export const getPuzzleReport = (period: Period) =>
  request<PuzzleSolveRates>('GET', analyticsPath('puzzles', period))
