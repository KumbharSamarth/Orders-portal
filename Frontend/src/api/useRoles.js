import { useAuth0 } from '@auth0/auth0-react'

export default function useRoles() {
  const { user } = useAuth0()
  const roles = user?.['https://orders-api/roles'] ?? []
  const isAdmin = roles.includes('Admin')
  const canEdit = isAdmin || roles.includes('Technician')
  return { roles, isAdmin, canEdit }
}