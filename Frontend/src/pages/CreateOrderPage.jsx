import { useState, useEffect, useRef } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import {
  Box, Tabs, Tab, TextField, Button, Typography, Paper, Grid,
  RadioGroup, FormControlLabel, Radio, FormLabel, MenuItem,
  List, ListItem, ListItemText, IconButton,
  Table, TableHead, TableBody, TableRow, TableCell
} from '@mui/material'
import useApi from '../api/useApi'
import DeleteIcon from '@mui/icons-material/Delete'
import UploadFileIcon from '@mui/icons-material/UploadFile'
import { issueTypes } from '../constants/issueTypes'
import AddIcon from '@mui/icons-material/Add'

const empty = {
  accessionNumber: '', medicalRefNumber: '', patientFamilyNumber: '',
  patient: { lastName: '', firstName: '', birthDate: '', gender: 'Unknown', ethnicity: '' },
  provider: { hospitalCode: '', providerName: '', npiNumber: '' },
  payment: { method: 'Insurance', insuranceCompany: '', policyNumber: '' },
  test: { testCode: '', sampleType: '', priority: 'Routine' },
  collectionDate: '',
}

const tabOf = { patient: 0, provider: 1, payment: 2, test: 3 }

export default function CreateOrderPage() {
  const api = useApi()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [tab, setTab] = useState(0)
  const [form, setForm] = useState(empty)
  const [errors, setErrors] = useState({})
  const { id } = useParams()
  const isEdit = Boolean(id)
  const [files, setFiles] = useState([])            // [{ file, type }]
  const [docType, setDocType] = useState('Requisition')
  const fileRef = useRef(null)
  const [issues, setIssues] = useState([])
  const [draft, setDraft] = useState({ type: '', subType: '', comments: '' })

  const addIssue = () => {
    if (!draft.type || !draft.subType) return
    setIssues((p) => [...p, {
      ...draft,
      sampleType: form.test.sampleType || null,
      source: 'Manual',
    }])
    setDraft({ type: '', subType: '', comments: '' })
  }

  const { data: existing } = useQuery({
    queryKey: ['order', id],
    queryFn: async () => (await api.get(`/api/orders/${id}`)).data,
    enabled: isEdit,                       // only fetch when editing
  })

  // When the order arrives, copy it into the form (null -> '')
  useEffect(() => {
    if (!existing) return
    setForm({
      accessionNumber: existing.accessionNumber ?? '',
      medicalRefNumber: existing.medicalRefNumber ?? '',
      patientFamilyNumber: existing.patientFamilyNumber ?? '',
      patient: { ...empty.patient, ...existing.patient },
      provider: { ...empty.provider, ...existing.provider },
      payment: { ...empty.payment, ...existing.payment },
      test: { ...empty.test, ...existing.test },
      collectionDate: existing.collectionDate ?? '',
    })
  }, [existing])

  // set('patient', 'lastName', 'Doe')  or  set(null, 'accessionNumber', 'X')
  const set = (section, field, value) =>
    setForm((f) =>
      section ? { ...f, [section]: { ...f[section], [field]: value } } : { ...f, [field]: value }
    )

  // Helper so each input is one line
  const field = (section, name, label, extra = {}) => (
    <TextField
      fullWidth size="small" label={label} {...extra}
      value={(section ? form[section][name] : form[name]) ?? ''}
      onChange={(e) => set(section, name, e.target.value)}
      error={Boolean(errors[`${section}.${name}`])}
      helperText={errors[`${section}.${name}`]}
    />
  )

  const validate = () => {
    const e = {}
    if (!form.patient.lastName.trim()) e['patient.lastName'] = 'Required'
    if (!form.patient.firstName.trim()) e['patient.firstName'] = 'Required'
    if (!form.patient.birthDate) e['patient.birthDate'] = 'Required'
    if (!form.provider.hospitalCode.trim()) e['provider.hospitalCode'] = 'Required'
    if (!form.test.testCode.trim()) e['test.testCode'] = 'Required'
    if (!form.test.sampleType) e['test.sampleType'] = 'Required'

    setErrors(e)
    const firstKey = Object.keys(e)[0]
    if (firstKey) setTab(tabOf[firstKey.split('.')[0]])   // "provider.hospitalCode" -> tab 1
    return Object.keys(e).length === 0
  }

  const saveMut = useMutation({
    mutationFn: async (body) => {
      if (isEdit) return api.put(`/api/orders/${id}`, { ...body, version: existing.version })

      const { data: created } = await api.post('/api/orders', body)

      // Order exists now, so upload the held files one by one
      const failed = []
      for (const { file, type } of files) {
        try {
          const fd = new FormData()
          fd.append('file', file)
          fd.append('type', type)
          await api.post(`/api/orders/${created.id}/documents`, fd)
        } catch {
          failed.push(file.name)
        }
      }
      if (failed.length) alert(`Order created, but these files failed to upload: ${failed.join(', ')}`)
      return created
    },
    
    onSuccess: () => {
      if (!isEdit) {
        navigate('/orders/manual');
      }
    },
  })

  const submit = () => {
    if (!validate()) return
    // Empty strings -> null so Mongo doesn't store "" (and the unique index ignores blank accession numbers)
    const body = {
      ...form,
      accessionNumber: form.accessionNumber.trim() || null,
      medicalRefNumber: form.medicalRefNumber.trim() || null,
      patientFamilyNumber: form.patientFamilyNumber.trim() || null,
      collectionDate: form.collectionDate || null,
      orderType: 'Manual',
      issues,
    }
    saveMut.mutate(body)
  }

  const tabHasError = (section) => Object.keys(errors).some((k) => k.startsWith(section + '.'))

  return (
    <>
      <Typography variant="h3" align="center" sx={{ color: '#d6cfc0', mb: 3 }}>
        {isEdit ? 'EDIT ORDER' : 'CREATE NEW ORDER'}
      </Typography>

      <Box sx={{ display: 'flex', justifyContent: 'flex-end', gap: 1, mb: 1 }}>
        <Button variant="contained" sx={{ bgcolor: '#1a1a6e' }}
          disabled={saveMut.isPending} onClick={submit}>
          {isEdit ? 'Save' : 'Create'}
        </Button>
        <Button variant="contained" sx={{ bgcolor: '#ed9c28' }}
          onClick={() => { setForm(empty); setErrors({}); setFiles([]); setIssues([]) }}>
          Clear Fields
        </Button>
      </Box>

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 2 }}>
        <Tab label="Patient Information" sx={tabHasError('patient') ? { color: 'error.main' } : {}}/>
        <Tab label="Provider Information" sx={tabHasError('provider') ? { color: 'error.main' } : {}}/>
        <Tab label="Payment Information" sx={tabHasError('payment') ? { color: 'error.main' } : {}}/>
        <Tab label="Test Information" sx={tabHasError('test') ? { color: 'error.main' } : {}}/>
        {!isEdit && <Tab label="Documents" />}
      </Tabs>

      <Paper sx={{ p: 3 }}>
        {tab === 0 && (
          <>
            <Grid container spacing={2}>
              <Grid size={4}>{field('patient', 'lastName', 'Last Name *')}</Grid>
              <Grid size={4}>{field('patient', 'firstName', 'First Name *')}</Grid>
              <Grid size={4}>
                {field('patient', 'birthDate', 'Date of Birth *', {
                  type: 'date', slotProps: { inputLabel: { shrink: true } },
                })}
              </Grid>
              <Grid size={12}>
                <FormLabel>Patient Gender *</FormLabel>
                <RadioGroup row value={form.patient.gender}
                  onChange={(e) => set('patient', 'gender', e.target.value)}>
                  <FormControlLabel value="Male" control={<Radio />} label="Male" />
                  <FormControlLabel value="Female" control={<Radio />} label="Female" />
                  <FormControlLabel value="Unknown" control={<Radio />} label="Unknown" />
                </RadioGroup>
              </Grid>
              <Grid size={4}>{field('patient', 'ethnicity', 'Ethnicity')}</Grid>
              <Grid size={4}>{field(null, 'accessionNumber', 'Accession Number')}</Grid>
              <Grid size={4}>{field(null, 'medicalRefNumber', 'Medical Reference Number')}</Grid>
              <Grid size={4}>{field(null, 'patientFamilyNumber', 'Patient Family Number')}</Grid>
            </Grid>

            {!isEdit && (
              <Box sx={{ mt: 4 }}>
                <Typography variant="h6" sx={{ mb: 2 }}>Issues</Typography>

                <Box sx={{ display: 'flex', gap: 1, mb: 2 }}>
                  <TextField select size="small" label="Type" sx={{ width: 180, flexShrink: 0 }}
                    value={draft.type}
                    onChange={(e) => setDraft({ type: e.target.value, subType: '', comments: draft.comments })}>
                    {Object.keys(issueTypes).map((t) => <MenuItem key={t} value={t}>{t}</MenuItem>)}
                  </TextField>
                  <TextField select size="small" label="Sub Type" sx={{ width: 220, flexShrink: 0 }}
                    value={draft.subType} disabled={!draft.type}
                    onChange={(e) => setDraft({ ...draft, subType: e.target.value })}>
                    {(issueTypes[draft.type] ?? []).map((s) => <MenuItem key={s} value={s}>{s}</MenuItem>)}
                  </TextField>
                  <TextField size="small" fullWidth label="Comments"
                    value={draft.comments}
                    onChange={(e) => setDraft({ ...draft, comments: e.target.value })} />
                  <IconButton onClick={addIssue} disabled={!draft.type || !draft.subType}>
                    <AddIcon />
                  </IconButton>
                </Box>

                <Table size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>Type</TableCell>
                      <TableCell>Sub Type</TableCell>
                      <TableCell>Sample Type</TableCell>
                      <TableCell>Source</TableCell>
                      <TableCell>Comments</TableCell>
                      <TableCell />
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {issues.length === 0 && (
                      <TableRow>
                        <TableCell colSpan={6} align="center">No issues found</TableCell>
                      </TableRow>
                    )}
                    {issues.map((i, idx) => (
                      <TableRow key={idx}>
                        <TableCell>{i.type}</TableCell>
                        <TableCell>{i.subType}</TableCell>
                        <TableCell>{i.sampleType ?? '-'}</TableCell>
                        <TableCell>{i.source}</TableCell>
                        <TableCell>{i.comments || '-'}</TableCell>
                        <TableCell>
                          <IconButton size="small"
                            onClick={() => setIssues((p) => p.filter((_, x) => x !== idx))}>
                            <DeleteIcon fontSize="small" />
                          </IconButton>
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </Box>
            )}
          </>
        )}

        {tab === 1 && (
          <Grid container spacing={2}>
            <Grid size={4}>{field('provider', 'hospitalCode', 'Hospital Code *')}</Grid>
            <Grid size={4}>{field('provider', 'providerName', 'Provider Name')}</Grid>
            <Grid size={4}>{field('provider', 'npiNumber', 'NPI Number')}</Grid>
          </Grid>
        )}

        {tab === 2 && (
          <Grid container spacing={2}>
            <Grid size={4}>
              {field('payment', 'method', 'Payment Method', { select: true, children: [
                <MenuItem key="i" value="Insurance">Insurance</MenuItem>,
                <MenuItem key="s" value="SelfPay">Self Pay</MenuItem>,
                <MenuItem key="n" value="Institution">Institution</MenuItem>,
              ]})}
            </Grid>
            <Grid size={4}>{field('payment', 'insuranceCompany', 'Insurance Company')}</Grid>
            <Grid size={4}>{field('payment', 'policyNumber', 'Policy Number')}</Grid>
          </Grid>
        )}

        {tab === 3 && (
          <Grid container spacing={2}>
            <Grid size={4}>{field('test', 'testCode', 'Test Code *')}</Grid>
            <Grid size={4}>
              {field('test', 'sampleType', 'Sample Type *', { select: true, children:
                ['Blood', 'Buccal Swab', 'Saliva', 'Bone Marrow', 'Tissue', 'DNA'].map((s) => (
                  <MenuItem key={s} value={s}>{s}</MenuItem>
                ))
              })}
            </Grid>
            <Grid size={4}>
              {field('test', 'priority', 'Priority', { select: true, children:
                ['Routine', 'Urgent', 'Stat'].map((s) => <MenuItem key={s} value={s}>{s}</MenuItem>)
              })}
            </Grid>
            <Grid size={4}>
              {field(null, 'collectionDate', 'Collection Date', {
                type: 'date', slotProps: { inputLabel: { shrink: true } },
              })}
            </Grid>
          </Grid>
        )}

        {tab === 4 && (
        <>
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
                if (f && f.size > 10 * 1024 * 1024) alert('File is too large. Max size is 10 MB.')
                else if (f) setFiles((prev) => [...prev, { file: f, type: docType }])
                e.target.value = ''
              }} />
            <Button variant="contained" startIcon={<UploadFileIcon />} sx={{ bgcolor: '#1a1a6e' }}
              onClick={() => fileRef.current.click()}>
              Add File
            </Button>
          </Box>

          {files.length === 0 && <Typography color="text.secondary">No files added.</Typography>}
          <List dense>
            {files.map((f, i) => (
              <ListItem key={i} disableGutters secondaryAction={
                <IconButton onClick={() => setFiles((p) => p.filter((_, x) => x !== i))}>
                  <DeleteIcon />
                </IconButton>
              }>
                <ListItemText primary={`${f.type}: ${f.file.name}`}
                  secondary={`${(f.file.size / 1024).toFixed(0)} KB`} />
              </ListItem>
            ))}
          </List>
        </>
      )}
      </Paper>
    </>
  )
}