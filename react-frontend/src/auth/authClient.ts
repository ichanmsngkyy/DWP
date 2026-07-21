import type {
  CsrfTokenResponse,
  LoginRequest,
  ProblemDetails,
  RegisterRequest,
  UserProfile,
} from './authTypes'

const unsafeMethods = new Set(['POST', 'PUT', 'PATCH', 'DELETE'])
const unauthorizedListeners = new Set<() => void>()

export class ApiError extends Error {
  readonly status: number
  readonly problem?: ProblemDetails

  constructor(status: number, problem?: ProblemDetails) {
    super(problem?.detail ?? problem?.title ?? `Request failed with status ${status}.`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

export function subscribeToUnauthorized(listener: () => void) {
  unauthorizedListeners.add(listener)
  return () => unauthorizedListeners.delete(listener)
}

async function getAntiforgeryToken(signal?: AbortSignal) {
  const response = await fetch('/api/auth/csrf', {
    credentials: 'include',
    headers: { Accept: 'application/json' },
    signal,
  })

  if (!response.ok) {
    throw await createApiError(response)
  }

  const result: CsrfTokenResponse = await response.json()
  return result.requestToken
}

async function createApiError(response: Response) {
  const isProblemJson = response.headers
    .get('content-type')
    ?.includes('application/problem+json')
  let problem: ProblemDetails | undefined

  if (isProblemJson) {
    try {
      problem = await response.json()
    } catch {
      // A malformed error body must not hide the HTTP status.
    }
  }

  return new ApiError(response.status, problem)
}

export async function apiFetch<T>(
  path: string,
  init: RequestInit = {},
  notifyOnUnauthorized = true,
): Promise<T> {
  const method = (init.method ?? 'GET').toUpperCase()
  const headers = new Headers(init.headers)

  headers.set('Accept', 'application/json')

  if (init.body && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  if (unsafeMethods.has(method)) {
    const requestToken = await getAntiforgeryToken(init.signal ?? undefined)
    headers.set('X-XSRF-TOKEN', requestToken)
  }

  const response = await fetch(path, {
    ...init,
    credentials: 'include',
    headers,
    method,
  })

  if (!response.ok) {
    if (response.status === 401 && notifyOnUnauthorized) {
      unauthorizedListeners.forEach((listener) => listener())
    }
    throw await createApiError(response)
  }

  if (response.status === 204) {
    return undefined as T
  }

  return response.json() as Promise<T>
}

export function getCurrentUser(signal?: AbortSignal) {
  return apiFetch<UserProfile>('/api/profile/me', { signal })
}

export function register(request: RegisterRequest) {
  return apiFetch<UserProfile>('/api/auth/register', {
    method: 'POST',
    body: JSON.stringify(request),
  }, false)
}

export function login(request: LoginRequest) {
  return apiFetch<UserProfile>('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify(request),
  }, false)
}

export function logout() {
  return apiFetch<void>('/api/auth/logout', { method: 'POST' }, false)
}
