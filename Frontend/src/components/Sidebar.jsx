import { useState } from 'react'
import { NavLink } from 'react-router-dom'
import { Box, List, ListItemButton, ListItemText, Collapse, Typography } from '@mui/material'
import ExpandLess from '@mui/icons-material/ExpandLess'
import ExpandMore from '@mui/icons-material/ExpandMore'

const menu = [
  { label: 'Manifest Upload', children: [] },
  {
    label: 'Accession',
    children: [
      { label: 'Digital Orders', to: '/orders/digital' },
      { label: 'Manual Orders', to: '/orders/manual' },
      { label: 'Archived Orders', to: '/orders/archived' },
      { label: 'Cancelled Orders', to: '/orders/cancelled' },
      { label: 'Verified Orders', to: '/orders/verified' },
      { label: 'Accessioned Orders', to: '/orders/accessioned' },
    ],
  },
  { label: 'Triage', children: [] },
]

export default function Sidebar() {
  const [open, setOpen] = useState({ Accession: true })

  return (
    <Box sx={{ width: 240, bgcolor: '#1a1a6e', color: '#fff', minHeight: '100vh' }}>
      <Typography sx={{ p: 2, fontWeight: 700 }}>Sample Accessioning</Typography>
      <List>
        {menu.map((group) => (
          <Box key={group.label}>
            <ListItemButton onClick={() => setOpen({ ...open, [group.label]: !open[group.label] })}>
              <ListItemText primary={group.label} />
              {group.children.length > 0 && (open[group.label] ? <ExpandLess /> : <ExpandMore />)}
            </ListItemButton>
            <Collapse in={open[group.label]}>
              {group.children.map((c) => (
                <ListItemButton
                  key={c.to}
                  component={NavLink}
                  to={c.to}
                  sx={{ pl: 4, '&.active': { bgcolor: '#3949ab' } }}
                >
                  <ListItemText primary={c.label} />
                </ListItemButton>
              ))}
            </Collapse>
          </Box>
        ))}
      </List>
    </Box>
  )
}