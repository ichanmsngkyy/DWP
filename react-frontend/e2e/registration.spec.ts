import { expect, test } from '@playwright/test'

test('a visitor registers, is signed in, and reaches the dashboard', async ({ page }) => {
  const uniqueEmail = `author-${Date.now()}-${test.info().workerIndex}@example.com`

  await page.goto(`${process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'}/register`)
  await page.getByLabel('Display name').fill('Browser Author')
  await page.getByLabel('Email address').fill(uniqueEmail)
  await page.getByLabel('Password', { exact: true }).fill('StrongPassword1!')
  await page.getByLabel('Confirm password').fill('StrongPassword1!')
  await page.getByRole('button', { name: 'Create account' }).press('Enter')

  await expect(page).toHaveURL(/\/dashboard$/)
  await expect(page.getByRole('heading', { name: 'Your dashboard' })).toBeVisible()
  await expect(page.getByText('Welcome, Browser Author.')).toBeVisible()
  await expect(page.getByText('Author account')).toBeVisible()
})
