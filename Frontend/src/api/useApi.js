import axios from 'axios'
import { useAuth0 } from '@auth0/auth0-react'
import { useMemo } from 'react'

export default function useApi() {
  const { getAccessTokenSilently } = useAuth0()

  return useMemo(() => {
    const api = axios.create({ baseURL: import.meta.env.VITE_API_URL })
    // Before every request, attach the Auth0 token
    api.interceptors.request.use(async (config) => {
      const token = await getAccessTokenSilently()
      config.headers.Authorization = `Bearer ${token}`
      return config
    })
    return api
  }, [getAccessTokenSilently])
}