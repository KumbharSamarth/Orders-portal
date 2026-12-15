import { renderHook } from '@testing-library/react'
import { describe, it, expect, vi } from 'vitest'
import { useAuth0 } from '@auth0/auth0-react'
import useRoles from './useRoles'

// Replace the real Auth0 hook with a fake we control
vi.mock('@auth0/auth0-react', () => ({ useAuth0: vi.fn() }))

const loginWith = (roles) =>
  useAuth0.mockReturnValue({ user: { 'https://orders-api/roles': roles } })

describe('useRoles', () => {
  it('Admin can edit and is admin', () => {
    loginWith(['Admin'])
    const { result } = renderHook(() => useRoles())
    expect(result.current.isAdmin).toBe(true)
    expect(result.current.canEdit).toBe(true)
  })

  it('Technician can edit but is not admin', () => {
    loginWith(['Technician'])
    const { result } = renderHook(() => useRoles())
    expect(result.current.isAdmin).toBe(false)
    expect(result.current.canEdit).toBe(true)
  })

  it('Viewer cannot edit', () => {
    loginWith(['Viewer'])
    const { result } = renderHook(() => useRoles())
    expect(result.current.isAdmin).toBe(false)
    expect(result.current.canEdit).toBe(false)
  })

  it('no roles claim means no permissions', () => {
    useAuth0.mockReturnValue({ user: {} })
    const { result } = renderHook(() => useRoles())
    expect(result.current.roles).toEqual([])
    expect(result.current.canEdit).toBe(false)
  })
})