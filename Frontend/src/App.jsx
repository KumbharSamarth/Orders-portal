import { useAuth0 } from '@auth0/auth0-react'
import { Routes, Route, Navigate } from 'react-router-dom'
import { Box } from '@mui/material'
import Sidebar from './components/Sidebar'
import Header from './components/Header'
import OrdersPage from './pages/OrdersPage'
import CreateOrderPage from './pages/CreateOrderPage'
import OrderDetailsPage from './pages/OrderDetailsPage'

export default function App() {
  const { isAuthenticated, isLoading, loginWithRedirect } = useAuth0()

  if (isLoading) return <p>Loading...</p>
  if (!isAuthenticated) {
    loginWithRedirect()   // not logged in -> go to Auth0
    return null
  }

  return (
    <Box sx={{ display: 'flex' }}>
      <Sidebar />
      <Box sx={{ flexGrow: 1 }}>
        <Header />
        <Box sx={{ p: 3 }}>
          <Routes>
            <Route path="/orders/create" element={<CreateOrderPage />} />
            <Route path="/orders/:id/details" element={<OrderDetailsPage />} />
            <Route path="/orders/:kind" element={<OrdersPage />} />
            <Route path="/orders/:id/edit" element={<CreateOrderPage />} />
            <Route path="*" element={<Navigate to="/orders/manual" replace />} />
          </Routes>
        </Box>
      </Box>
    </Box>
  )
}