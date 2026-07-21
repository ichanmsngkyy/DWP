import {
  useEffect,
  useState,
  type ReactNode,
} from 'react'
import {
  ApiError,
  getCurrentUser,
  login as loginRequest,
  logout as logoutRequest,
  register as registerRequest,
  subscribeToUnauthorized,
} from './authClient'
import {
  AuthContext,
  type AuthContextValue,
  type AuthState,
} from './authContext'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<AuthState>({ status: 'loading' })

  async function register(request: Parameters<typeof registerRequest>[0]) {
    const user = await registerRequest(request)
    setState({ status: 'authenticated', user })
    return user
  }

  async function login(request: Parameters<typeof loginRequest>[0]) {
    const user = await loginRequest(request)
    setState({ status: 'authenticated', user })
    return user
  }

  async function logout() {
    try {
      await logoutRequest()
    } catch (error) {
      if (!(error instanceof ApiError && error.status === 401)) {
        throw error
      }
    }

    setState({ status: 'anonymous', reason: 'signed-out' })
  }

  async function refresh() {
    const wasAuthenticated = state.status === 'authenticated'
    setState({ status: 'loading' })

    try {
      const user = await getCurrentUser()
      setState({ status: 'authenticated', user })
    } catch (error) {
      if (error instanceof ApiError && error.status !== 401) {
        console.error('Unable to restore the authentication session.', error)
      }

      const reason = wasAuthenticated && error instanceof ApiError && error.status === 401
        ? 'expired'
        : 'initial'
      setState({ status: 'anonymous', reason })
    }
  }

  useEffect(() => {
    const controller = new AbortController()
    const unsubscribe = subscribeToUnauthorized(() => {
      setState((current) => current.status === 'authenticated'
        ? { status: 'anonymous', reason: 'expired' }
        : current)
    })

    async function restoreSession() {
      try {
        const user = await getCurrentUser(controller.signal)
        setState({ status: 'authenticated', user })
      } catch (error) {
        if (controller.signal.aborted) {
          return
        }

        if (error instanceof ApiError && error.status !== 401) {
          console.error('Unable to restore the authentication session.', error)
        }

        setState({ status: 'anonymous', reason: 'initial' })
      }
    }

    void restoreSession()
    return () => {
      controller.abort()
      unsubscribe()
    }
  }, [])

  const value: AuthContextValue = {
    state,
    register,
    login,
    logout,
    setAuthenticated: (user) => setState({ status: 'authenticated', user }),
    setAnonymous: (reason = 'initial') => setState({ status: 'anonymous', reason }),
    refresh,
  }

  return <AuthContext value={value}>{children}</AuthContext>
}
