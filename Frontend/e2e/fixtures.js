import { test as base, expect } from '@playwright/test'

// Same `test`, but every page automatically clicks "Accept" if Auth0 shows its consent screen
export const test = base.extend({
  page: async ({ page }, use) => {
    await page.addLocatorHandler(
      page.getByRole('button', { name: 'Accept' }),
      async (accept) => { await accept.click() },
    )
    await use(page)
  },
})

export { expect }