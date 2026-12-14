import { useState } from 'react'
import { useParams, useNavigate } from 'react-router-dom'
import { useQuery, keepPreviousData, useMutation, useQueryClient } from '@tanstack/react-query'
import { DataGrid } from '@mui/x-data-grid'
import {
  Box, Typography, TextField, Button, Chip, IconButton,
  Menu, MenuItem, Checkbox, ListItemText, InputAdornment,
  Dialog, DialogTitle, DialogContent, DialogActions, List, ListItem
} from '@mui/material'
import SearchIcon from '@mui/icons-material/Search'
import AddIcon from '@mui/icons-material/Add'
import ViewColumnIcon from '@mui/icons-material/ViewColumn'
import FlagIcon from '@mui/icons-material/Flag'
import NotesIcon from '@mui/icons-material/StickyNote2Outlined'
import useApi from '../api/useApi'
import useRoles from '../api/useRoles'

const typeMap = { manual: 'Manual', digital: 'Digital' }
const statusMap = { archived: 'Archived', cancelled: 'Cancelled', verified: 'Verified', accessioned: 'Accessioned' }

// "1990-05-12" -> "05/12/1990"
const fmtDateOnly = (s) => {
  if (!s) return ''
  const [y, m, d] = s.split('-')
  return `${m}/${d}/${y}`
}

export default function OrdersPage() {
  const { kind } = useParams()
  const api = useApi()
  const navigate = useNavigate()
  const { isAdmin, canEdit } = useRoles()
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['orders'] })

  const showError = (e) => {
    const d = e.response?.data
    alert(typeof d === 'string' ? d : d?.message ?? d?.title ?? JSON.stringify(d))
}

  const verifyMut = useMutation({
    mutationFn: (id) => api.post(`/api/orders/${id}/verify`),
    onSuccess: refresh,
  })

  const flagMut = useMutation({
    mutationFn: ({ id, flagged }) =>
      api.post(`/api/orders/${id}/flag`, { flagged, reason: flagged ? 'Flagged for review' : null }),
    onSuccess: refresh,
  })

  const noteMut = useMutation({
    mutationFn: ({ id, text }) => api.post(`/api/orders/${id}/notes`, { text }),
    onSuccess: () => { refresh(); setNoteText('') },
  })

  const accessionMut = useMutation({
    mutationFn: ({ id, accessionNumber }) =>
      api.post(`/api/orders/${id}/accession`, { accessionNumber }),
    onSuccess: () => { refresh(); setAccessionTarget(null); setAccessionNo('') },
    onError: (e) => {
      const d = e.response?.data
      alert(typeof d === 'string' ? d : d?.message ?? d?.title ?? JSON.stringify(d))
    },
  })

  const cancelMut = useMutation({
    mutationFn: ({ id, reason }) => api.post(`/api/orders/${id}/cancel`, { reason }),
    onSuccess: () => { refresh(); setCancelTarget(null); setCancelReason('') },
    onError: showError,
  })

  const archiveMut = useMutation({
    mutationFn: (id) => api.post(`/api/orders/${id}/archive`),
    onSuccess: refresh,
    onError: showError,
  })

  const [notesOrderId, setNotesOrderId] = useState(null)
  const [noteText, setNoteText] = useState('')
  const [searchText, setSearchText] = useState('')      // what user is typing
  const [search, setSearch] = useState('')              // what we actually send
  const [paginationModel, setPaginationModel] = useState({ page: 0, pageSize: 100 })
  const [columnVisibility, setColumnVisibility] = useState({})
  const [anchorEl, setAnchorEl] = useState(null)        // for Customize View menu
  const [accessionTarget, setAccessionTarget] = useState(null)  // the order being accessioned
  const [accessionNo, setAccessionNo] = useState('')
  const [cancelTarget, setCancelTarget] = useState(null)
  const [cancelReason, setCancelReason] = useState('')

  const { data, isFetching } = useQuery({
    queryKey: ['orders', kind, search, paginationModel],
    queryFn: async () => {
      const params = {
        page: paginationModel.page + 1,                 // grid is 0-based, API is 1-based
        pageSize: paginationModel.pageSize,
        search: search || undefined,
      }
      if (typeMap[kind]) params.type = typeMap[kind]
      if (statusMap[kind]) params.status = statusMap[kind]
      if (typeMap[kind]) params.status = 'Pending'
      return (await api.get('/api/orders', { params })).data
    },
    placeholderData: keepPreviousData,                  // no flicker between pages
  })

  const notesOrder = data?.items.find((o) => o.id === notesOrderId)

  const columns = [
    {
      field: 'notes', headerName: 'Notes', width: 70, sortable: false,
      renderCell: (p) => (
        <IconButton size="small" color={p.row.notes?.length ? 'primary' : 'default'}
          onClick={() => setNotesOrderId(p.row.id)}>
          <NotesIcon />
        </IconButton>
      ),
    },
    {
      field: 'actions', headerName: 'Actions', width: 225, sortable: false, hideable: false,
      renderCell: (p) => {
        const s = p.row.status
        const btn = { size: 'small', variant: 'contained', sx: { bgcolor: '#1a1a6e', mr: 1 } }
        return (
          <>
            {canEdit && s === 'Pending' && (
              <Button {...btn} disabled={verifyMut.isPending}
                onClick={() => verifyMut.mutate(p.row.id)}>
                Verify
              </Button>
            )}
            {canEdit && s === 'Verified' && (
              <Button {...btn} disabled={accessionMut.isPending}
                onClick={() =>
                  p.row.accessionNumber
                    ? accessionMut.mutate({ id: p.row.id })
                    : setAccessionTarget(p.row)
                }>
                Accession
              </Button>
            )}
            {isAdmin && ['Pending', 'Verified'].includes(s) && (
              <Button {...btn} sx={{ ...btn.sx, bgcolor: '#d32f2f', '&:hover': { bgcolor: '#b71c1c' }}} onClick={() => setCancelTarget(p.row)}>
                Cancel
              </Button>
            )}
            {isAdmin && ['Accessioned', 'Cancelled'].includes(s) && (
              <Button {...btn} disabled={archiveMut.isPending}
                onClick={() => archiveMut.mutate(p.row.id)}>
                Archive
              </Button>
            )}
          </>
        )
      },
    },
    {
      field: 'isFlagged', headerName: 'Flag', width: 70, sortable: false,
      renderCell: (p) => (
        <IconButton size="small" disabled={!canEdit}
          onClick={() => flagMut.mutate({ id: p.row.id, flagged: !p.row.isFlagged })}>
          <FlagIcon color={p.row.isFlagged ? 'error' : 'disabled'} />
        </IconButton>
      ),
    },
    {
      field: 'fullName', headerName: 'Full Name', width: 180,
      valueGetter: (value, row) => `${row.patient?.firstName ?? ''} ${row.patient?.lastName ?? ''}`.trim(),
    },
    {
      field: 'birthDate', headerName: 'Birth Date', width: 120,
      valueGetter: (value, row) => fmtDateOnly(row.patient?.birthDate),
    },
    { field: 'testCode', headerName: 'Test Code', width: 100, valueGetter: (v, row) => row.test?.testCode },
    { field: 'hospitalCode', headerName: 'Hospital Code', width: 130, valueGetter: (v, row) => row.provider?.hospitalCode },
    {
      field: 'collectionDate', headerName: 'Collection Date', width: 150,
      renderCell: (p) =>
        p.row.collectionDate
          ? fmtDateOnly(p.row.collectionDate)
          : <Chip label="Not Provided" size="small" sx={{ bgcolor: '#ffc107', fontWeight: 600 }} />,
    },
    { field: 'accessionNumber', headerName: 'Accession Number', width: 170 },
    {
      field: 'orderedDate', headerName: 'Ordered Date', width: 130,
      valueGetter: (value) => (value ? new Date(value).toLocaleDateString('en-US') : ''),
    },
    { field: 'medicalRefNumber', headerName: 'Medical Ref. Number', width: 170 },
    { field: 'sampleType', headerName: 'Sample Type', width: 140, valueGetter: (v, row) => row.test?.sampleType },
  ]

  const runSearch = () => {
    setPaginationModel((m) => ({ ...m, page: 0 }))      // back to first page
    setSearch(searchText)
  }

  const toggleColumn = (field) =>
    setColumnVisibility((v) => ({ ...v, [field]: v[field] === false }))

  return (
    <>
      <Typography variant="h3" align="center" sx={{ color: '#d6cfc0', mb: 3 }}>
        {kind.toUpperCase()} ORDERS
      </Typography>

      {/* Toolbar */}
      <Box sx={{ display: 'flex', gap: 1, mb: 2, alignItems: 'center' }}>
        <TextField
          size="small" fullWidth placeholder="What are you looking for?"
          value={searchText}
          onChange={(e) => setSearchText(e.target.value)}
          onKeyDown={(e) => e.key === 'Enter' && runSearch()}
          slotProps={{
            input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> },
          }}
        />
        <Button variant="outlined" onClick={runSearch}>Search</Button>
        {canEdit && (<Button variant="contained" startIcon={<AddIcon />} sx={{ whiteSpace: 'nowrap', flexShrink: 0, bgcolor: '#1a1a6e' }} onClick={() => navigate('/orders/create')}>
          Create New Order
        </Button>)} 
        <Button
          variant="contained" startIcon={<ViewColumnIcon />} sx={{ whiteSpace: 'nowrap', flexShrink: 0, bgcolor: '#1a1a6e' }} onClick={(e) => setAnchorEl(e.currentTarget)}
        >
          Customize View
        </Button>
        <Menu anchorEl={anchorEl} open={Boolean(anchorEl)} onClose={() => setAnchorEl(null)}>
          {columns.filter((c) => c.hideable !== false).map((c) => (
            <MenuItem key={c.field} onClick={() => toggleColumn(c.field)} dense>
              <Checkbox checked={columnVisibility[c.field] !== false} size="small" />
              <ListItemText primary={c.headerName || c.field} />
            </MenuItem>
          ))}
        </Menu>
      </Box>

      {/* Grid */}
      <DataGrid
        rows={data?.items ?? []}
        columns={columns}
        getRowId={(row) => row.id}
        loading={isFetching}
        rowCount={data?.total ?? 0}
        paginationMode="server"
        paginationModel={paginationModel}
        onPaginationModelChange={setPaginationModel}
        pageSizeOptions={[25, 50, 100]}
        columnVisibilityModel={columnVisibility}
        onColumnVisibilityModelChange={setColumnVisibility}
        disableRowSelectionOnClick
        autoHeight
        onRowClick={(params, event) => {
          // ignore clicks on buttons/icons inside the row
          if (event.target.closest('button')) return
          navigate(`/orders/${params.row.id}/details`)
        }}
        sx={{
          '& .MuiDataGrid-columnHeaders': { bgcolor: '#1a1a6e', color: '#fff' },
          '& .MuiDataGrid-columnHeader': { bgcolor: '#1a1a6e', color: '#fff' },
          '& .MuiDataGrid-columnHeaderTitle': { fontWeight: 700 },
          '& .MuiDataGrid-iconButtonContainer .MuiSvgIcon-root, & .MuiDataGrid-menuIcon .MuiSvgIcon-root': { color: '#fff' },
          '& .MuiDataGrid-row': { cursor: 'pointer' }
        }}
      />

      <Dialog open={Boolean(notesOrder)} onClose={() => setNotesOrderId(null)} fullWidth maxWidth="sm">
        <DialogTitle>
          Notes: {notesOrder?.patient?.firstName} {notesOrder?.patient?.lastName}
        </DialogTitle>
        <DialogContent>
          <List dense>
            {notesOrder?.notes?.length === 0 && <Typography color="text.secondary">No notes yet.</Typography>}
            {notesOrder?.notes?.map((n) => (
              <ListItem key={n.id} disableGutters>
                <ListItemText
                  primary={n.text}
                  secondary={`${n.author ?? 'unknown'} · ${new Date(n.createdAt).toLocaleString()}`}
                />
              </ListItem>
            ))}
          </List>
          <TextField fullWidth multiline minRows={2} placeholder="Add a note..." sx={{ mt: 1 }}
            value={noteText} onChange={(e) => setNoteText(e.target.value)} />
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setNotesOrderId(null)}>Close</Button>
          <Button variant="contained" disabled={!noteText.trim() || noteMut.isPending}
            onClick={() => noteMut.mutate({ id: notesOrderId, text: noteText })}>
            Add Note
          </Button>
        </DialogActions>
      </Dialog>

      <Dialog open={Boolean(accessionTarget)} onClose={() => setAccessionTarget(null)} fullWidth maxWidth="xs">
        <DialogTitle>Enter Accession Number</DialogTitle>
        <DialogContent>
          <Typography variant="body2" sx={{ mb: 2 }}>
            {accessionTarget?.patient?.firstName} {accessionTarget?.patient?.lastName}
          </Typography>
          <TextField autoFocus fullWidth label="Accession Number"
            value={accessionNo} onChange={(e) => setAccessionNo(e.target.value)} />
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setAccessionTarget(null)}>Cancel</Button>
          <Button variant="contained" disabled={!accessionNo.trim() || accessionMut.isPending}
            onClick={() => accessionMut.mutate({ id: accessionTarget.id, accessionNumber: accessionNo })}>
            Accession
          </Button>
        </DialogActions>
      </Dialog>

      <Dialog open={Boolean(cancelTarget)} onClose={() => setCancelTarget(null)} fullWidth maxWidth="xs">
        <DialogTitle>Cancel Order</DialogTitle>
        <DialogContent>
          <Typography variant="body2" sx={{ mb: 2 }}>
            {cancelTarget?.patient?.firstName} {cancelTarget?.patient?.lastName}
          </Typography>
          <TextField autoFocus fullWidth multiline minRows={2} label="Reason (required)"
            value={cancelReason} onChange={(e) => setCancelReason(e.target.value)} />
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCancelTarget(null)}>Back</Button>
          <Button color="error" variant="contained"
            disabled={!cancelReason.trim() || cancelMut.isPending}
            onClick={() => cancelMut.mutate({ id: cancelTarget.id, reason: cancelReason })}>
            Cancel Order
          </Button>
        </DialogActions>
      </Dialog>
    </>
  )
}