import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState, type ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../auth/authClient'
import { AuthContext, type AuthContextValue } from '../auth/authContext'
import type { RegisterRequest, UserProfile } from '../auth/authTypes'
import { DashboardPage } from './DashboardPage'
import { RegisterPage } from './RegisterPage'

const author: UserProfile = {
  displayName: 'Alex Writer',
  email: 'alex@example.com',
  role: 'Author',
}

function renderRegister(
  registerAccount: (request: RegisterRequest) => Promise<UserProfile> = vi.fn(),
  onRegistered: () => void = vi.fn(),
) {
  function AuthHarness({ children }: { children: ReactNode }) {
    const [isAuthenticated, setIsAuthenticated] = useState(false)
    const value: AuthContextValue = {
      state: isAuthenticated
        ? { status: 'authenticated', user: author }
        : { status: 'anonymous', reason: 'initial' },
      register: async (request) => {
        const user = await registerAccount(request)
        setIsAuthenticated(true)
        return user
      },
      login: vi.fn(),
      logout: vi.fn(),
      setAuthenticated: vi.fn(),
      setAnonymous: vi.fn(),
      refresh: vi.fn(),
    }

    return (
      <AuthContext value={value}>
        {isAuthenticated ? <DashboardPage user={author} /> : children}
      </AuthContext>
    )
  }

  render(
    <AuthHarness>
      <RegisterPage onRegistered={onRegistered} />
    </AuthHarness>,
  )

  return { registerAccount, onRegistered }
}

async function completeForm(user: ReturnType<typeof userEvent.setup>) {
  await user.type(screen.getByLabelText('Display name'), author.displayName)
  await user.type(screen.getByLabelText('Email address'), author.email)
  await user.type(screen.getByLabelText('Password', { exact: true }), 'StrongPassword1!')
  await user.type(screen.getByLabelText('Confirm password'), 'StrongPassword1!')
}

describe('RegisterPage', () => {
  beforeEach(() => {
    window.history.replaceState({}, '', '/register')
  })

  it('provides associated labels and submits with the keyboard', async () => {
    const user = userEvent.setup()
    const registerAccount = vi.fn().mockResolvedValue(author)
    renderRegister(registerAccount)

    await completeForm(user)
    await user.tab()
    expect(screen.getByRole('button', { name: 'Create account' })).toHaveFocus()
    await user.keyboard('{Enter}')

    await waitFor(() => expect(registerAccount).toHaveBeenCalledWith({
      displayName: author.displayName,
      email: author.email,
      password: 'StrongPassword1!',
      confirmPassword: 'StrongPassword1!',
    }))
  })

  it('shows loading state and prevents repeated submission', async () => {
    const user = userEvent.setup()
    let finishRegistration: ((user: UserProfile) => void) | undefined
    const registerAccount = vi.fn(() => new Promise<UserProfile>((resolve) => {
      finishRegistration = resolve
    }))
    renderRegister(registerAccount)

    await completeForm(user)
    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(screen.getByRole('button', { name: 'Creating account...' })).toBeDisabled()
    expect(screen.getByRole('status')).toHaveTextContent('Creating your account')
    await user.click(screen.getByRole('button'))
    expect(registerAccount).toHaveBeenCalledTimes(1)
    finishRegistration?.(author)
  })

  it('associates understandable client errors with each invalid field', async () => {
    const user = userEvent.setup()
    const { registerAccount } = renderRegister()

    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(screen.getByLabelText('Display name')).toHaveAccessibleDescription('Enter a display name between 2 and 50 characters.')
    expect(screen.getByLabelText('Email address')).toHaveAccessibleDescription('Enter a valid email address.')
    expect(screen.getByLabelText('Password', { exact: true })).toHaveAccessibleDescription('Use at least 12 characters with uppercase, lowercase, a number, and a symbol.')
    expect(screen.getByLabelText('Confirm password')).toHaveAccessibleDescription('Confirm your password.')
    expect(registerAccount).not.toHaveBeenCalled()
  })

  it('renders server field errors and clears both password fields', async () => {
    const user = userEvent.setup()
    const problem = {
      title: 'Validation failed',
      errors: {
        DisplayName: ['Display name is not available.'],
        Password: ['Password does not meet the policy.'],
      },
    }
    renderRegister(vi.fn().mockRejectedValue(new ApiError(400, problem)))

    await completeForm(user)
    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByText('Display name is not available.')).toBeVisible()
    expect(screen.getByLabelText('Display name')).toHaveAccessibleDescription('Display name is not available.')
    expect(screen.getByLabelText('Password', { exact: true })).toHaveValue('')
    expect(screen.getByLabelText('Confirm password')).toHaveValue('')
  })

  it('shows a non-sensitive duplicate conflict and clears passwords', async () => {
    const user = userEvent.setup()
    renderRegister(vi.fn().mockRejectedValue(new ApiError(409, {
      title: 'Registration conflict',
      code: 'registration_conflict',
    })))

    await completeForm(user)
    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'An account with that email address cannot be created.',
    )
    expect(screen.getByLabelText('Password', { exact: true })).toHaveValue('')
    expect(screen.getByLabelText('Confirm password')).toHaveValue('')
  })

  it('automatically authenticates and navigates to the dashboard', async () => {
    const user = userEvent.setup()
    const registerAccount = vi.fn().mockResolvedValue(author)
    renderRegister(registerAccount, () => {
      window.history.pushState({}, '', '/dashboard')
      window.dispatchEvent(new PopStateEvent('popstate'))
    })

    await completeForm(user)
    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByRole('heading', { name: 'Your dashboard' })).toBeVisible()
    expect(window.location.pathname).toBe('/dashboard')
  })
})
