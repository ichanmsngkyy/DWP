import { expect, test } from '@playwright/test'

const baseUrl = process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'

test('a registered author can sign out, sign in, and return to the dashboard', async ({ page }) => {
  const email = `login-${Date.now()}-${test.info().workerIndex}@example.com`

  await page.goto(`${baseUrl}/register`)
  await page.getByLabel('Display name').fill('Login Author')
  await page.getByLabel('Email address').fill(email)
  await page.getByLabel('Password', { exact: true }).fill('StrongPassword1!')
  await page.getByLabel('Confirm password').fill('StrongPassword1!')
  await page.getByRole('button', { name: 'Create account' }).press('Enter')
  await expect(page).toHaveURL(/\/dashboard$/)

  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page).toHaveURL(/\/login$/)
  await expect(page.getByRole('status')).toContainText('signed out')

  await page.getByLabel('Email address').fill(email)
  await page.getByLabel('Password').fill('StrongPassword1!')
  await page.getByRole('button', { name: 'Sign in' }).press('Enter')
  await expect(page).toHaveURL(/\/dashboard$/)
  await expect(page.getByText('Welcome, Login Author.')).toBeVisible()
})

test('invalid and blocked login attempts have the same public state', async ({ page }) => {
  await page.route('**/api/profile/me', (route) => route.fulfill({ status: 401 }))
  await page.route('**/api/auth/csrf', (route) => route.fulfill({ json: { requestToken: 'test-token' } }))
  await page.route('**/api/auth/login', (route) => route.fulfill({
    status: 401,
    contentType: 'application/problem+json',
    body: JSON.stringify({ code: 'authentication_failed' }),
  }))

  await page.goto(`${baseUrl}/login`)
  const email = page.getByLabel('Email address')
  const password = page.getByLabel('Password')
  const submit = page.getByRole('button', { name: 'Sign in' })

  await email.fill('unknown@example.com')
  await password.fill('WrongPassword1!')
  await submit.click()
  const invalidMessage = await page.getByRole('alert').textContent()
  await expect(password).toHaveValue('')

  await password.fill('WrongPassword2!')
  await submit.click()
  await expect(page.getByRole('alert')).toHaveText(invalidMessage ?? '')
  await expect(password).toHaveValue('')
})

test('an authenticated session moving to a protected 401 is shown as expired', async ({ page }) => {
  let profileRequests = 0
  await page.route('**/api/profile/me', (route) => {
    profileRequests += 1
    // React Strict Mode restores twice in development before the explicit refresh.
    if (profileRequests <= 2) {
      return route.fulfill({ json: {
        displayName: 'Expired Author',
        email: 'expired@example.com',
        role: 'Author',
      } })
    }
    return route.fulfill({ status: 401 })
  })

  await page.goto(`${baseUrl}/dashboard`)
  await expect(page.getByText('Welcome, Expired Author.')).toBeVisible()
  await page.getByRole('button', { name: 'Check session' }).click()

  await expect(page).toHaveURL(/\/login$/)
  await expect(page.getByRole('status')).toContainText('session expired')
})
