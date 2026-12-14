import { useState, useEffect } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import {
  Box, Tabs, Tab, TextField, Button, Typography, Paper, Grid,
  RadioGroup, FormControlLabel, Radio, FormLabel, MenuItem,
} from '@mui/material'
import useApi from '../api/useApi'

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
    mutationFn: (body) =>
      isEdit ? api.put(`/api/orders/${id}`, { ...body, version: existing.version })
            : api.post('/api/orders', body),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['orders'] })
      queryClient.invalidateQueries({ queryKey: ['order', id] })
      navigate(isEdit ? `/orders/${id}/details` : '/orders/manual')
    },
    onError: (e) => {
      const d = e.response?.data
      alert(typeof d === 'string' ? d : d?.message ?? d?.title ?? JSON.stringify(d))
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
    }
    saveMut.mutate(body)
  }

  const tabHasError = (section) => Object.keys(errors).some((k) => k.startsWith(section + '.'))

  return (
    <>
      <Typography variant="h3" align="center" sx={{ color: '#d6cfc0', mb: 3 }}>
        CREATE NEW ORDER
      </Typography>

      <Box sx={{ display: 'flex', justifyContent: 'flex-end', gap: 1, mb: 1 }}>
        <Button variant="contained" sx={{ bgcolor: '#1a1a6e' }}
          disabled={saveMut.isPending} onClick={submit}>
          {isEdit ? 'Save' : 'Create'}
        </Button>
        <Button variant="contained" sx={{ bgcolor: '#ed9c28' }}
          onClick={() => { setForm(empty); setErrors({}) }}>
          Clear Fields
        </Button>
      </Box>

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 2 }}>
        <Tab label="Patient Information" sx={tabHasError('patient') ? { color: 'error.main' } : {}}/>
        <Tab label="Provider Information" sx={tabHasError('provider') ? { color: 'error.main' } : {}}/>
        <Tab label="Payment Information" sx={tabHasError('payment') ? { color: 'error.main' } : {}}/>
        <Tab label="Test Information" sx={tabHasError('test') ? { color: 'error.main' } : {}}/>
      </Tabs>

      <Paper sx={{ p: 3 }}>
        {tab === 0 && (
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
      </Paper>
    </>
  )
}