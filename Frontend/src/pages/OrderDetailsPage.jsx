import { useRef, useState } from 'react'
import { useParams, useNavigate } from 'react-router-dom'
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import {
  Box, Typography, Paper, Grid, Chip, Button, Divider, List, ListItem, ListItemText, IconButton, MenuItem, TextField 
} from '@mui/material'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import useApi from '../api/useApi'
import useRoles from '../api/useRoles'
import DeleteIcon from '@mui/icons-material/Delete'
import DownloadIcon from '@mui/icons-material/Download'
import UploadFileIcon from '@mui/icons-material/UploadFile'
import { issueTypes } from '../constants/issueTypes'
import CheckIcon from '@mui/icons-material/Check'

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
  const queryClient = useQueryClient()
  const fileRef = useRef(null)
  const [docType, setDocType] = useState('Requisition')
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['order', id] })
  const [draft, setDraft] = useState({ type: '', subType: '', comments: '' })

  const showError = (e) => {
    const d = e.response?.data
    const msg =
      typeof d === 'string' ? d
      : d?.message ?? d?.title
        ?? (d?.errors ? Object.values(d.errors).flat().join(', ') : null)
        ?? `${e.response?.status ?? ''} ${e.message}`
    alert(msg)
  }

  const { data: o, isLoading, error } = useQuery({
    queryKey: ['order', id],
    queryFn: async () => (await api.get(`/api/orders/${id}`)).data,
  })

  const addIssueMut = useMutation({
    mutationFn: (issue) => api.post(`/api/orders/${id}/issues`, issue),
    onSuccess: () => { refresh(); setDraft({ type: '', subType: '', comments: '' }) },
    onError: showError,
  })
  const resolveMut = useMutation({
    mutationFn: (issueId) => api.post(`/api/orders/${id}/issues/${issueId}/resolve`),
    onSuccess: refresh,
    onError: showError,
  })

  const uploadMut = useMutation({
    mutationFn: (file) => {
      const fd = new FormData()
      fd.append('file', file)
      fd.append('type', docType)
      return api.post(`/api/orders/${id}/documents`, fd)
    },
    onSuccess: refresh,
    onError: showError,
  })

  const deleteMut = useMutation({
    mutationFn: (docId) => api.delete(`/api/orders/${id}/documents/${docId}`),
    onSuccess: refresh,
    onError: showError,
  })

  const download = async (d) => {
    const res = await api.get(`/api/orders/${id}/documents/${d.id}`, { responseType: 'blob' })
    const url = URL.createObjectURL(res.data)
    const a = document.createElement('a')
    a.href = url
    a.download = d.fileName
    a.click()
    URL.revokeObjectURL(url)
  }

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
        <Typography variant="h6" sx={{ color: '#1a1a6e', mb: 1 }}>Issues</Typography>

        {canEdit && (
          <Box sx={{ display: 'flex', gap: 1, mb: 2 }}>
            <TextField select size="small" label="Type" sx={{ width: 160 }} value={draft.type}
              onChange={(e) => setDraft({ type: e.target.value, subType: '', comments: draft.comments })}>
              {Object.keys(issueTypes).map((t) => <MenuItem key={t} value={t}>{t}</MenuItem>)}
            </TextField>
            <TextField select size="small" label="Sub Type" sx={{ width: 200 }}
              value={draft.subType} disabled={!draft.type}
              onChange={(e) => setDraft({ ...draft, subType: e.target.value })}>
              {(issueTypes[draft.type] ?? []).map((s) => <MenuItem key={s} value={s}>{s}</MenuItem>)}
            </TextField>
            <TextField size="small" fullWidth label="Comments" value={draft.comments}
              onChange={(e) => setDraft({ ...draft, comments: e.target.value })} />
            <Button variant="contained" sx={{ bgcolor: '#1a1a6e', flexShrink: 0 }}
              disabled={!draft.type || !draft.subType || addIssueMut.isPending}
              onClick={() => addIssueMut.mutate({
                ...draft, sampleType: o.test.sampleType, source: 'Manual',
              })}>
              Add Issue
            </Button>
          </Box>
        )}

        {o.issues.length === 0 && <Typography color="text.secondary">No issues.</Typography>}
        <List dense>
          {o.issues.map((i) => (
            <ListItem key={i.id} disableGutters secondaryAction={
              canEdit && !i.isResolved && (
                <Button size="small" startIcon={<CheckIcon />} onClick={() => resolveMut.mutate(i.id)}>
                  Resolve
                </Button>
              )
            }>
              <ListItemText
                primary={<>{i.type}: {i.subType} <Chip size="small" sx={{ ml: 1 }}
                  label={i.isResolved ? 'Resolved' : 'Open'}
                  color={i.isResolved ? 'success' : 'warning'} /></>}
                secondary={`${i.comments || 'No comments'} · ${i.createdBy ?? 'unknown'} · ${fmtDateTime(i.createdAt)}`} />
            </ListItem>
          ))}
        </List>
      </Paper>

      <Paper sx={{ p: 3, mb: 2 }}>
        <Typography variant="h6" sx={{ color: '#1a1a6e', mb: 1 }}>Documents</Typography>

        {canEdit && (
          <Box sx={{ display: 'flex', gap: 1, mb: 2 }}>
            <TextField select size="small" label="Type" value={docType}
              onChange={(e) => setDocType(e.target.value)} sx={{ width: 180 }}>
              {['Requisition', 'Consent', 'InsuranceCard', 'Other'].map((t) => (
                <MenuItem key={t} value={t}>{t}</MenuItem>
              ))}
            </TextField>
            <input ref={fileRef} type="file" hidden accept=".pdf,.png,.jpg,.jpeg"
              onChange={(e) => {
                const f = e.target.files[0]
                if (f && f.size > 10 * 1024 * 1024) {
                  alert('File is too large. Max size is 10 MB.')
                } else if (f) {
                  uploadMut.mutate(f)
                }
                e.target.value = ''
              }} />
            <Button variant="contained" startIcon={<UploadFileIcon />} sx={{ bgcolor: '#1a1a6e' }}
              disabled={uploadMut.isPending} onClick={() => fileRef.current.click()}>
              Upload
            </Button>
          </Box>
        )}

        {o.documents.length === 0 && <Typography color="text.secondary">No documents.</Typography>}
        <List dense>
          {o.documents.map((d) => (
            <ListItem key={d.id} disableGutters secondaryAction={
              <>
                <IconButton onClick={() => download(d)}><DownloadIcon /></IconButton>
                {canEdit && <IconButton onClick={() => deleteMut.mutate(d.id)}><DeleteIcon /></IconButton>}
              </>
            }>
              <ListItemText primary={`${d.type}: ${d.fileName}`}
                secondary={`${(d.sizeBytes / 1024).toFixed(0)} KB · ${d.uploadedBy ?? 'unknown'} · ${fmtDateTime(d.uploadedAt)}`} />
            </ListItem>
          ))}
        </List>
      </Paper>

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