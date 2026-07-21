export type UserRole = 'Author' | 'Admin'

export type RegisterRequest = {
  displayName: string
  email: string
  password: string
  confirmPassword: string
}

export type LoginRequest = {
  email: string
  password: string
}

export type ChangePasswordRequest = {
  currentPassword: string
  newPassword: string
  confirmNewPassword: string
}

export type UserProfile = {
  displayName: string
  email: string
  role: UserRole
}

export type CsrfTokenResponse = {
  requestToken: string
}

export type ProblemDetails = {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  code?: string
}

export type ValidationProblemDetails = ProblemDetails & {
  errors?: Record<string, string[]>
}
