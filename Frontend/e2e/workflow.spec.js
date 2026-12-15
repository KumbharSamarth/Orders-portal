import { test, expect } from './fixtures'
import { createOrder, findRow, unique } from './helpers'

test.use({ storageState: 'playwright/.auth/admin.json' })

test('create, verify and accession an order', async ({ page }) => {
    const name = unique('Flow')
    await createOrder(page, { lastName: name })

    // TC-09: new order is Pending on Manual Orders
    const pending = await findRow(page, '/orders/manual', name)

    // TC-16: Verify moves it out of Manual Orders
    await pending.getByRole('button', { name: 'Verify' }).click()
    await expect(pending).toHaveCount(0)

    // It now appears under Verified Orders
    const verified = await findRow(page, '/orders/verified', name)

    // TC-18: no accession number yet, so a dialog asks for one
    await verified.getByRole('button', { name: 'Accession' }).click()
    const dialog = page.getByRole('dialog')
    await dialog.getByLabel('Accession Number').fill(`ACN-${name}`)
    await dialog.getByRole('button', { name: 'Accession' }).click()

    await findRow(page, '/orders/accessioned', name)
})

test('cancel an order with a reason, then archive it', async ({ page }) => {
    const name = unique('Cancel')
    await createOrder(page, { lastName: name })

    // TC-20: Cancel needs a reason
    const row = await findRow(page, '/orders/manual', name)
    await row.getByRole('button', { name: 'Cancel' }).click()
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByRole('button', { name: 'Cancel Order' })).toBeDisabled()   // TC-21
    await dialog.getByLabel(/reason/i).fill('Duplicate order')
    await dialog.getByRole('button', { name: 'Cancel Order' }).click()

    // TC-22: Archive from the Cancelled page
    const cancelled = await findRow(page, '/orders/cancelled', name)
    await cancelled.getByRole('button', { name: 'Archive' }).click()
    await findRow(page, '/orders/archived', name)
})

test('duplicate accession number is rejected (TC-19)', async ({ page }) => {
    const taken = unique('ACN')
    const first = unique('DupA')
    const second = unique('DupB')

    // Order A already has the accession number, so it goes straight through
    await createOrder(page, { lastName: first, accession: taken })
    let row = await findRow(page, '/orders/manual', first)
    await row.getByRole('button', { name: 'Verify' }).click()
    row = await findRow(page, '/orders/verified', first)
    await row.getByRole('button', { name: 'Accession' }).click()
    await findRow(page, '/orders/accessioned', first)

    // Order B tries to use the same number
    await createOrder(page, { lastName: second })
    row = await findRow(page, '/orders/manual', second)
    await row.getByRole('button', { name: 'Verify' }).click()
    row = await findRow(page, '/orders/verified', second)
    await row.getByRole('button', { name: 'Accession' }).click()

    const dialog = page.getByRole('dialog')
    await dialog.getByLabel('Accession Number').fill(taken)

    const alertHandled = page.waitForEvent('dialog', { timeout: 15000 })
        .then(async (alert) => {
            const message = alert.message()
            await alert.accept()
            return message
        })

    const [, alertMessage] = await Promise.all([
        dialog.getByRole('button', { name: 'Accession' }).click(),
        alertHandled
    ])

    expect(alertMessage).toContain('already exists')
})