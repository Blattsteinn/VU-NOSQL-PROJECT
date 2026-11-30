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
