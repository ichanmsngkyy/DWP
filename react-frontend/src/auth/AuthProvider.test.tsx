import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthProvider } from './AuthProvider'
import { ApiError, getCurrentUser, login, logout } from './authClient'
import { useAuth } from './authContext'

vi.mock('./authClient', async (importOriginal) => {
  const original = await importOriginal<typeof import('./authClient')>()
  return {
    ...original,
    getCurrentUser: vi.fn(),
    login: vi.fn(),
    logout: vi.fn(),
    subscribeToUnauthorized: vi.fn(() => () => undefined),
  }
})

const author = {
  displayName: 'Alex Writer',
  email: 'alex@example.com',
  role: 'Author' as const,
}

function AuthHarness() {
  const auth = useAuth()
  const state = auth.state.status === 'anonymous'
    ? `${auth.state.status}:${auth.state.reason}`
    : auth.state.status

  return (
    <main>
      <p data-testid="auth-state">{state}</p>
      <button type="button" onClick={() => void auth.login({
        email: author.email,
        password: 'StrongPassword1!',
      })}>Login</button>
      <button type="button" onClick={() => void auth.logout()}>Logout</button>
      <button type="button" onClick={() => void auth.refresh()}>Refresh</button>
    </main>
  )
}

function renderProvider() {
  render(<AuthProvider><AuthHarness /></AuthProvider>)
}

describe('AuthProvider', () => {
  beforeEach(() => {
    vi.mocked(getCurrentUser).mockReset()
    vi.mocked(login).mockReset()
    vi.mocked(logout).mockReset()
  })

  it('authenticates with login and clears state after logout', async () => {
    const user = userEvent.setup()
    vi.mocked(getCurrentUser).mockRejectedValue(new ApiError(401))
    vi.mocked(login).mockResolvedValue(author)
    vi.mocked(logout).mockResolvedValue(undefined)
    renderProvider()

    expect(await screen.findByText('anonymous:initial')).toBeVisible()
    await user.click(screen.getByRole('button', { name: 'Login' }))
    expect(await screen.findByText('authenticated')).toBeVisible()
    await user.click(screen.getByRole('button', { name: 'Logout' }))

    expect(await screen.findByText('anonymous:signed-out')).toBeVisible()
  })

  it('marks a previously authenticated session as expired after a protected 401', async () => {
    const user = userEvent.setup()
    vi.mocked(getCurrentUser)
      .mockResolvedValueOnce(author)
      .mockRejectedValueOnce(new ApiError(401))
    renderProvider()

    expect(await screen.findByText('authenticated')).toBeVisible()
    await user.click(screen.getByRole('button', { name: 'Refresh' }))

    await waitFor(() => expect(screen.getByTestId('auth-state')).toHaveTextContent('anonymous:expired'))
  })
})
