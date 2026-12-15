import { test, expect } from './fixtures'
import { createOrder, findRow, unique } from './helpers'

test.describe('Admin', () => {
  test.use({ storageState: 'playwright/.auth/admin.json' })

  test('sees Verify and Cancel (TC-38)', async ({ page }) => {
    const name = unique('AdminRole')
    await createOrder(page, { lastName: name })
    const row = await findRow(page, '/orders/manual', name)

    await expect(row.getByRole('button', { name: 'Verify' })).toBeVisible()
    await expect(row.getByRole('button', { name: 'Cancel' })).toBeVisible()
  })
})

test.describe('Technician', () => {
  test.use({ storageState: 'playwright/.auth/tech.json' })

  test('can verify but not cancel (TC-34)', async ({ page }) => {
    const name = unique('TechRole')
    await createOrder(page, { lastName: name })
    const row = await findRow(page, '/orders/manual', name)

    await expect(row.getByRole('button', { name: 'Verify' })).toBeVisible()
    await expect(row.getByRole('button', { name: 'Cancel' })).toHaveCount(0)
  })
})

test.describe('Viewer', () => {
  test.use({ storageState: 'playwright/.auth/viewer.json' })

  test('is read-only (TC-03, TC-32)', async ({ page }) => {
    await page.goto('/orders/manual')
    await expect(page.getByPlaceholder('What are you looking for?')).toBeVisible()

    await expect(page.getByRole('button', { name: 'Create New Order' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Verify' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Cancel' })).toHaveCount(0)
  })

  test('cannot open the create page directly', async ({ page }) => {
    await page.goto('/orders/create')
    // The page may still render (the UI hides buttons, the API is the real guard),
    // so submit and confirm the API refuses it
    const responsePromise = page.waitForResponse(r => r.url().includes('/api/orders') && r.request().method() === 'POST')
    await page.getByLabel(/last name/i).fill('ViewerTry')
    await page.getByLabel(/first name/i).fill('X')
    await page.getByLabel(/date of birth/i).fill('1990-01-01')
    await page.getByRole('tab', { name: 'Provider Information' }).click()
    await page.getByLabel(/hospital code/i).fill('E2E')
    await page.getByRole('tab', { name: 'Test Information' }).click()
    await page.getByLabel(/test code/i).fill('1850')
    await page.getByLabel(/sample type/i).click()
    await page.getByRole('option', { name: 'Blood' }).click()
    page.on('dialog', d => d.accept())                     // dismiss the error alert
    await page.getByRole('button', { name: 'Create' }).click()

    expect((await responsePromise).status()).toBe(403)     // API enforces the role
  })
})

test.describe('Integration', () => {
    test.use({ storageState: 'playwright/.auth/integration.json' })

    test('has no staff action buttons', async ({ 
        page }) => {
        await page.goto('/orders/manual')
        await expect(page.getByPlaceholder('What are you looking for?')).toBeVisible()

        await expect(page.getByRole('button', { name: 'Create New Order' })).toHaveCount(0)
        await expect(page.getByRole('button', { name: 'Verify' })).toHaveCount(0)
        await expect(page.getByRole('button', { name: 'Cancel' })).toHaveCount(0)
    })
})