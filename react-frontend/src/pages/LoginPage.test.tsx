import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactNode } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../auth/authClient'
import { AuthContext, type AuthContextValue } from '../auth/authContext'
import type { LoginRequest, UserProfile } from '../auth/authTypes'
import { LoginPage } from './LoginPage'

const author: UserProfile = {
  displayName: 'Alex Writer',
  email: 'alex@example.com',
  role: 'Author',
}

function renderLogin(
  login: (request: LoginRequest) => Promise<UserProfile> = vi.fn(),
  options: { notice?: string; onLoggedIn?: () => void } = {},
) {
  const value = {
    state: { status: 'anonymous', reason: 'initial' },
    register: vi.fn(),
    login,
    logout: vi.fn(),
    setAuthenticated: vi.fn(),
    setAnonymous: vi.fn(),
    refresh: vi.fn(),
  } satisfies AuthContextValue

  function Harness({ children }: { children: ReactNode }) {
    return <AuthContext value={value}>{children}</AuthContext>
  }

  render(
    <Harness>
      <LoginPage notice={options.notice} onLoggedIn={options.onLoggedIn ?? vi.fn()} />
    </Harness>,
  )

  return { login }
}

async function completeForm(user: ReturnType<typeof userEvent.setup>) {
  await user.type(screen.getByLabelText('Email address'), author.email)
  await user.type(screen.getByLabelText('Password'), 'StrongPassword1!')
}

describe('LoginPage', () => {
  it('provides associated labels and submits with the keyboard', async () => {
    const user = userEvent.setup()
    const login = vi.fn().mockResolvedValue(author)
    const onLoggedIn = vi.fn()
    renderLogin(login, { onLoggedIn })

    await completeForm(user)
    await user.tab()
    expect(screen.getByRole('button', { name: 'Sign in' })).toHaveFocus()
    await user.keyboard('{Enter}')

    await waitFor(() => expect(login).toHaveBeenCalledWith({
      email: author.email,
      password: 'StrongPassword1!',
    }))
    expect(onLoggedIn).toHaveBeenCalledOnce()
  })

  it('announces loading and prevents repeated submission', async () => {
    const user = userEvent.setup()
    let finishLogin: ((profile: UserProfile) => void) | undefined
    const login = vi.fn(() => new Promise<UserProfile>((resolve) => {
      finishLogin = resolve
    }))
    renderLogin(login)

    await completeForm(user)
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(screen.getByRole('button', { name: 'Signing in...' })).toBeDisabled()
    expect(screen.getByRole('status')).toHaveTextContent('Signing you in')
    await user.click(screen.getByRole('button'))
    expect(login).toHaveBeenCalledOnce()
    finishLogin?.(author)
  })

  it.each([
    ['incorrect credentials', new ApiError(401, { code: 'authentication_failed' })],
    ['temporarily blocked credentials', new ApiError(401, { code: 'authentication_failed' })],
    ['an unexpected failure', new ApiError(503, { title: 'Unavailable' })],
  ])('uses the same public error and clears the password for %s', async (_name, failure) => {
    const user = userEvent.setup()
    renderLogin(vi.fn().mockRejectedValue(failure))

    await completeForm(user)
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'We could not sign you in. Check your details and try again.',
    )
    expect(screen.getByLabelText('Password')).toHaveValue('')
    expect(screen.getByLabelText('Email address')).toHaveValue(author.email)
  })

  it('announces expired and signed-out states without treating them as errors', () => {
    const { rerender } = render(
      <AuthContext value={{
        state: { status: 'anonymous', reason: 'expired' },
        register: vi.fn(),
        login: vi.fn(),
        logout: vi.fn(),
        setAuthenticated: vi.fn(),
        setAnonymous: vi.fn(),
        refresh: vi.fn(),
      }}>
        <LoginPage notice="Your session expired. Sign in again." onLoggedIn={vi.fn()} />
      </AuthContext>,
    )

    expect(screen.getByRole('status')).toHaveTextContent('Your session expired')

    rerender(
      <AuthContext value={{
        state: { status: 'anonymous', reason: 'signed-out' },
        register: vi.fn(),
        login: vi.fn(),
        logout: vi.fn(),
        setAuthenticated: vi.fn(),
        setAnonymous: vi.fn(),
        refresh: vi.fn(),
      }}>
        <LoginPage notice="You have signed out." onLoggedIn={vi.fn()} />
      </AuthContext>,
    )

    expect(screen.getByRole('status')).toHaveTextContent('You have signed out')
  })
})
