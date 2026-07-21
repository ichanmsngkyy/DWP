import { createContext, useContext } from 'react'
import type { LoginRequest, RegisterRequest, UserProfile } from './authTypes'

export type AnonymousReason = 'initial' | 'expired' | 'signed-out'

export type AuthState =
  | { status: 'loading' }
  | { status: 'authenticated'; user: UserProfile }
  | { status: 'anonymous'; reason: AnonymousReason }

export type AuthContextValue = {
  state: AuthState
  register: (request: RegisterRequest) => Promise<UserProfile>
  login: (request: LoginRequest) => Promise<UserProfile>
  logout: () => Promise<void>
  setAuthenticated: (user: UserProfile) => void
  setAnonymous: (reason?: AnonymousReason) => void
  refresh: () => Promise<void>
}

export const AuthContext = createContext<AuthContextValue | undefined>(undefined)

export function useAuth() {
  const context = useContext(AuthContext)

  if (!context) {
    throw new Error('useAuth must be used inside AuthProvider.')
  }

  return context
}
