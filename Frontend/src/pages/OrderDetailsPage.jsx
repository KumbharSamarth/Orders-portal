import { useParams, useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import {
  Box, Typography, Paper, Grid, Chip, Button, Divider, List, ListItem, ListItemText,
} from '@mui/material'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import useApi from '../api/useApi'
import useRoles from '../api/useRoles'

const fmtDate = (s) => {
  if (!s) return '-'
  const [y, m, d] = s.split('-')
  return `${m}/${d}/${y}`
}
const fmtDateTime = (s) => (s ? new Date(s).toLocaleString() : '-')

// One label + value pair
const Info = ({ label, value }) => (
  <Grid size={{ xs: 12, sm: 6, md: 4 }}>
    <Typography variant="caption" color="text.secondary">{label}</Typography>
    <Typography>{value || '-'}</Typography>
  </Grid>
)

// A titled card
const Section = ({ title, children }) => (
  <Paper sx={{ p: 3, mb: 2 }}>
    <Typography variant="h6" sx={{ mb: 2, color: '#1a1a6e' }}>{title}</Typography>
    <Grid container spacing={2}>{children}</Grid>
  </Paper>
)

export default function OrderDetailsPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const api = useApi()
  const { canEdit } = useRoles()

  const { data: o, isLoading, error } = useQuery({
    queryKey: ['order', id],
    queryFn: async () => (await api.get(`/api/orders/${id}`)).data,
  })

  if (isLoading) return <p>Loading...</p>
  if (error) return <p>Could not load order.</p>

  return (
    <>
      <Button startIcon={<ArrowBackIcon />} onClick={() => navigate(-1)} sx={{ mb: 1 }}>
        Back
      </Button>

      <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, mb: 3 }}>
        <Typography variant="h4">
          {o.patient.firstName} {o.patient.lastName}
        </Typography>
        <Chip label={o.status} color="primary" />
        {o.isFlagged && <Chip label={`Flagged: ${o.flaggedReason ?? ''}`} color="error" />}
        {canEdit && ['Pending', 'Verified'].includes(o.status) && (
          <Button variant="contained" sx={{ bgcolor: '#1a1a6e', ml: 'auto' }}
            onClick={() => navigate(`/orders/${o.id}/edit`)}>
            Edit
          </Button>
        )}
      </Box>

      <Section title="Order">
        <Info label="Accession Number" value={o.accessionNumber} />
        <Info label="Medical Ref. Number" value={o.medicalRefNumber} />
        <Info label="Patient Family Number" value={o.patientFamilyNumber} />
        <Info label="Order Type" value={o.orderType} />
        <Info label="Ordered Date" value={fmtDateTime(o.orderedDate)} />
        <Info label="Collection Date" value={fmtDate(o.collectionDate)} />
      </Section>

      <Section title="Patient">
        <Info label="Last Name" value={o.patient.lastName} />
        <Info label="First Name" value={o.patient.firstName} />
        <Info label="Birth Date" value={fmtDate(o.patient.birthDate)} />
        <Info label="Gender" value={o.patient.gender} />
        <Info label="Ethnicity" value={o.patient.ethnicity} />
      </Section>

      <Section title="Provider">
        <Info label="Hospital Code" value={o.provider.hospitalCode} />
        <Info label="Provider Name" value={o.provider.providerName} />
        <Info label="NPI Number" value={o.provider.npiNumber} />
      </Section>

      <Section title="Payment">
        <Info label="Method" value={o.payment.method} />
        <Info label="Insurance Company" value={o.payment.insuranceCompany} />
        <Info label="Policy Number" value={o.payment.policyNumber} />
      </Section>

      <Section title="Test">
        <Info label="Test Code" value={o.test.testCode} />
        <Info label="Sample Type" value={o.test.sampleType} />
        <Info label="Priority" value={o.test.priority} />
      </Section>

      <Paper sx={{ p: 3, mb: 2 }}>
        <Typography variant="h6" sx={{ color: '#1a1a6e' }}>Notes</Typography>
        {o.notes.length === 0 && <Typography color="text.secondary">No notes.</Typography>}
        <List dense>
          {o.notes.map((n) => (
            <ListItem key={n.id} disableGutters>
              <ListItemText primary={n.text}
                secondary={`${n.author ?? 'unknown'} · ${fmtDateTime(n.createdAt)}`} />
            </ListItem>
          ))}
        </List>
      </Paper>

      <Paper sx={{ p: 3 }}>
        <Typography variant="h6" sx={{ color: '#1a1a6e' }}>Status History</Typography>
        <Divider sx={{ my: 1 }} />
        <List dense>
          {o.statusHistory.map((h, i) => (
            <ListItem key={i} disableGutters>
              <ListItemText
                primary={`${h.status}${h.reason ? ` - ${h.reason}` : ''}`}
                secondary={`${h.changedBy ?? 'unknown'} · ${fmtDateTime(h.changedAt)}`} />
            </ListItem>
          ))}
        </List>
      </Paper>
    </>
  )
}