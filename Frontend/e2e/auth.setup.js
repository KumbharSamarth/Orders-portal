import { test as setup, expect } from '@playwright/test'

const users = [
  { role: 'admin',  email: process.env.E2E_ADMIN_EMAIL,  password: process.env.E2E_ADMIN_PASSWORD },
  { role: 'tech',   email: process.env.E2E_TECH_EMAIL,   password: process.env.E2E_TECH_PASSWORD },
  { role: 'viewer', email: process.env.E2E_VIEWER_EMAIL, password: process.env.E2E_VIEWER_PASSWORD },
  { role: 'integration', email: process.env.E2E_INTEGRATION_EMAIL, password: process.env.E2E_INTEGRATION_PASSWORD },
]

for (const u of users) {
  setup(`log in as ${u.role}`, async ({ page }) => {
    await page.goto('/')                                   // app redirects to Auth0
    await page.locator('input[name="username"]').fill(u.email)
    await page.locator('input[name="password"]').fill(u.password)
    await page.getByRole('button', { name: 'Continue', exact: true }).click()

    // after the Continue click
    const accept = page.getByRole('button', { name: 'Accept' })
    if (await accept.isVisible({ timeout: 3000 }).catch(() => false)) await accept.click()

    await expect(page.getByText('Manual Orders').first()).toBeVisible({ timeout: 20_000 })
    await page.context().storageState({ path: `playwright/.auth/${u.role}.json` })
  })
}