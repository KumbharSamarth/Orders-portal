import { useAuth0 } from '@auth0/auth0-react'
import { AppBar, Toolbar, Typography, Button, Box } from '@mui/material'

export default function Header() {
  const { user, logout } = useAuth0()
  return (
    <AppBar position="static" sx={{ bgcolor: '#d1b3e6', color: '#000' }} elevation={0}>
      <Toolbar>
        <Typography sx={{ flexGrow: 1, fontWeight: 700 }}>ORDERS</Typography>
        <Box sx={{ mr: 2 }}>{user?.name}</Box>
        <Button color="inherit" onClick={() => logout({ logoutParams: { returnTo: window.location.origin } })}>
          Log out
        </Button>
      </Toolbar>
    </AppBar>
  )
}