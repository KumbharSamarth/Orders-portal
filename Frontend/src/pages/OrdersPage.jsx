import { useParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Typography } from '@mui/material'
import useApi from '../api/useApi'

const typeMap = { manual: 'Manual', digital: 'Digital' }
const statusMap = { archived: 'Archived', cancelled: 'Cancelled', accessioned: 'Accessioned' }

export default function OrdersPage() {
  const { kind } = useParams()
  const api = useApi()

  const { data, isLoading, error } = useQuery({
    queryKey: ['orders', kind],
    queryFn: async () => {
      const params = { pageSize: 100 }
      if (typeMap[kind]) params.type = typeMap[kind]
      if (statusMap[kind]) params.status = statusMap[kind]
      return (await api.get('/api/orders', { params })).data
    },
  })

  if (isLoading) return <p>Loading...</p>
  if (error) return <p>Error: {error.message}</p>

  return (
    <>
      <Typography variant="h4" sx={{ mb: 2 }}>{kind.toUpperCase()} ORDERS</Typography>
      <pre>{JSON.stringify(data, null, 2)}</pre>
    </>
  )
}