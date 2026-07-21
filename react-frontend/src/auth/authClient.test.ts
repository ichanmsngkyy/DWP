import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, login, logout, subscribeToUnauthorized } from './authClient'

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('authClient login and logout', () => {
  it('posts login and logout with credentials and a fresh antiforgery token', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(Response.json({ requestToken: 'login-token' }))
      .mockResolvedValueOnce(Response.json({
        displayName: 'Alex Writer',
        email: 'alex@example.com',
        role: 'Author',
      }))
      .mockResolvedValueOnce(Response.json({ requestToken: 'logout-token' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)

    await login({ email: 'alex@example.com', password: 'StrongPassword1!' })
    await logout()

    expect(fetchMock).toHaveBeenNthCalledWith(2, '/api/auth/login', expect.objectContaining({
      credentials: 'include',
      method: 'POST',
      body: JSON.stringify({ email: 'alex@example.com', password: 'StrongPassword1!' }),
      headers: expect.any(Headers),
    }))
    expect((fetchMock.mock.calls[1][1].headers as Headers).get('X-XSRF-TOKEN')).toBe('login-token')
    expect(fetchMock).toHaveBeenNthCalledWith(4, '/api/auth/logout', expect.objectContaining({
      credentials: 'include',
      method: 'POST',
    }))
    expect((fetchMock.mock.calls[3][1].headers as Headers).get('X-XSRF-TOKEN')).toBe('logout-token')
  })

  it('notifies auth state on protected 401s but not failed login attempts', async () => {
    const onUnauthorized = vi.fn()
    const unsubscribe = subscribeToUnauthorized(onUnauthorized)
    const unauthorized = new Response(JSON.stringify({ code: 'authentication_failed' }), {
      status: 401,
      headers: { 'content-type': 'application/problem+json' },
    })
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(Response.json({ requestToken: 'token' }))
      .mockResolvedValueOnce(unauthorized)
      .mockResolvedValueOnce(new Response(null, { status: 401 }))
    vi.stubGlobal('fetch', fetchMock)

    await expect(login({ email: 'nobody@example.com', password: 'wrong' })).rejects.toBeInstanceOf(ApiError)
    expect(onUnauthorized).not.toHaveBeenCalled()

    const { getCurrentUser } = await import('./authClient')
    await expect(getCurrentUser()).rejects.toBeInstanceOf(ApiError)
    expect(onUnauthorized).toHaveBeenCalledOnce()
    unsubscribe()
  })
})
