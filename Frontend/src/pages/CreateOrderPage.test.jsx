import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, it, expect, vi } from 'vitest'
import CreateOrderPage from './CreateOrderPage'

// The page needs an API client, but validation tests never reach the network
vi.mock('../api/useApi', () => ({ default: () => ({ post: vi.fn(), get: vi.fn() }) }))

const renderPage = () =>
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <CreateOrderPage />
      </MemoryRouter>
    </QueryClientProvider>
  )

describe('CreateOrderPage validation', () => {
  it('shows required errors when submitting an empty form (TC-10)', async () => {
    renderPage()

    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Last name, first name and date of birth are required
    expect(screen.getAllByText('Required')).toHaveLength(3)
  })

  it('clears the errors with Clear Fields', async () => {
    renderPage()
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    await userEvent.click(screen.getByRole('button', { name: /clear fields/i }))

    expect(screen.queryByText('Required')).not.toBeInTheDocument()
  })

  it('keeps typed values when typing', async () => {
    renderPage()
    const lastName = screen.getByLabelText(/last name/i)

    await userEvent.type(lastName, 'Rao')

    expect(lastName).toHaveValue('Rao')
  })

  it('has the five tabs when creating', () => {
    renderPage()
    for (const name of ['Patient Information', 'Provider Information',
      'Payment Information', 'Test Information', 'Documents']) {
      expect(screen.getByRole('tab', { name })).toBeInTheDocument()
    }
  })
})