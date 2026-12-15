import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, it, expect } from 'vitest'
import Sidebar from './Sidebar'

const renderSidebar = () =>
  render(<MemoryRouter><Sidebar /></MemoryRouter>)

describe('Sidebar', () => {
  it('lists every order page under Accession', () => {
    renderSidebar()
    for (const label of [
      'Digital Orders', 'Manual Orders', 'Verified Orders',
      'Accessioned Orders', 'Archived Orders', 'Cancelled Orders',
    ]) {
      expect(screen.getByText(label)).toBeInTheDocument()
    }
  })

  it('links Manual Orders to the right URL', () => {
    renderSidebar()
    expect(screen.getByText('Manual Orders').closest('a'))
      .toHaveAttribute('href', '/orders/manual')
  })
})