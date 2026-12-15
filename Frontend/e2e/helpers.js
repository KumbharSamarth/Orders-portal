import { expect } from '@playwright/test'

export const unique = (prefix = 'E2E') =>
  `${prefix}${Date.now().toString().slice(-7)}${Math.floor(Math.random() * 90 + 10)}`

// Fills the Create form through the UI and submits it
export async function createOrder(page, { lastName, accession } = {}) {
  await page.goto('/orders/manual')

  await page.getByRole('button', { name: 'Create New Order' }).click()

  // Fill Patient Information
  await page.getByLabel(/last name/i).fill(lastName)
  await page.getByLabel(/first name/i).fill('Playwright')
  await page.getByLabel(/date of birth/i).fill('1990-05-12')

  if (accession) {
    await page.getByLabel(/accession number/i).fill(accession)
  }

  // Fill Provider Information
  await page.getByRole('tab', { name: 'Provider Information' }).click()
  await page.getByLabel(/hospital code/i).fill('E2E')

  // Fill Test Information
  await page.getByRole('tab', { name: 'Test Information' }).click()
  await page.getByLabel(/test code/i).fill('1850')

  await page.getByLabel(/sample type/i).click()
  await page.getByRole('option', { name: 'Blood' }).click()

  // Submit order
  await page.getByRole('button', { name: 'Create' }).click()

  await expect(page).toHaveURL(/\/orders\/manual/)
}

// Opens a list page and searches for the order, returning its grid row
export async function findRow(page, path, lastName) {
  await page.goto(path)
  await page.getByPlaceholder('What are you looking for?').fill(lastName)
  await page.getByPlaceholder('What are you looking for?').press('Enter')

  const row = page.getByRole('row', { name: new RegExp(lastName) })
  await expect(row).toBeVisible()

  return row
}