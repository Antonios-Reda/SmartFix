import { Alert, Box, Button, Card, CardContent, CardHeader, Dialog, DialogActions, DialogContent, DialogTitle, Grid2 as Grid, InputAdornment, Link, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink, useNavigate, useParams } from 'react-router-dom';
import { adminApi, complaintsApi } from '@/api/endpoints';
import { ComplaintResolutionActionValues, ComplaintStatusValues, type ComplaintResolutionAction, type ComplaintStatus } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { CooldownButton } from '@/components/CooldownButton';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatMoney, localized } from '@/i18n/format';
import { ComplaintCard } from '@/pages/customer/ComplaintsPage';
import { ComplaintThread } from '@/pages/shared/ComplaintThread';
import { QuoteBreakdown } from '@/pages/shared/QuoteBreakdown';
import { ImageGallery } from '@/components/ImageGallery';

function ResolveDialog({ open, maxRefund, onClose, onConfirm }: { open: boolean; maxRefund: number; onClose: () => void; onConfirm: (action: ComplaintResolutionAction, note: string, refundAmount: number | null) => Promise<unknown> }) {
  const { t } = useTranslation();
  const [action, setAction] = useState<ComplaintResolutionAction>('REFUND');
  const [note, setNote] = useState('');
  const [refund, setRefund] = useState('');
  const refundValue = action === 'REFUND' ? Number(refund) : null;
  const refundInvalid = action === 'REFUND' && (!Number.isFinite(refundValue) || (refundValue ?? 0) <= 0 || (refundValue ?? 0) > maxRefund);
  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>{t('complaints.resolveTitle')}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <TextField select label={t('complaints.action')} value={action} onChange={(e) => setAction(e.target.value as ComplaintResolutionAction)}>
            {ComplaintResolutionActionValues.map((a) => (
              <MenuItem key={a} value={a}>{t(`complaints.actions.${a}`)}</MenuItem>
            ))}
          </TextField>
          {action === 'REFUND' && <TextField type="number" label={t('complaints.refundAmount')} value={refund} onChange={(e) => setRefund(e.target.value)} inputProps={{ min: 0.01, max: maxRefund, step: 0.01 }} helperText={t('complaints.refundMax', { amount: formatMoney(maxRefund) })} error={refund !== '' && refundInvalid} />}
          {action === 'BLOCK_TECHNICIAN' && <Alert severity="warning">{t('complaints.blockWarning')}</Alert>}
          <TextField label={t('complaints.resolutionNote')} value={note} onChange={(e) => setNote(e.target.value)} multiline minRows={3} inputProps={{ maxLength: 2000 }} required />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <CooldownButton variant="contained" disabled={note.trim().length < 5 || refundInvalid} onAction={() => onConfirm(action, note.trim(), refundValue).catch(() => undefined)}>
          {t('complaints.resolve')}
        </CooldownButton>
      </DialogActions>
    </Dialog>
  );
}

export function AdminComplaintDetailPage() {
  const { id } = useParams();
  const complaintId = Number(id);
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [resolveOpen, setResolveOpen] = useState(false);
  const query = useQuery({ queryKey: ['admin', 'complaint', complaintId], queryFn: () => adminApi.complaint(complaintId), enabled: Number.isFinite(complaintId) });
  const done = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin'] });
    void queryClient.invalidateQueries({ queryKey: ['complaints'] });
    setResolveOpen(false);
  };
  const setStatus = useMutation({ mutationFn: (status: ComplaintStatus) => adminApi.setComplaintStatus(complaintId, status), onSuccess: done, onError: handleError });
  const resolve = useMutation({ mutationFn: (body: { action: ComplaintResolutionAction; note: string; refundAmount: number | null }) => adminApi.resolveComplaint(complaintId, body), onSuccess: done, onError: handleError });
  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const { complaint, booking, messages = [] } = query.data;
  const open = complaint.status !== 'RESOLVED';
  return (
    <Box>
      <PageHeader
        title={`${t('complaints.complaint')} #${complaint.id}`}
        actions={
          <Stack direction="row" spacing={1}>
            <Button onClick={() => navigate('/admin/complaints')}>{t('common.back')}</Button>
            {open && complaint.status === 'OPEN' && (
              <Button variant="outlined" onClick={() => setStatus.mutate('UNDER_REVIEW')} disabled={setStatus.isPending}>{t('complaints.markUnderReview')}</Button>
            )}
            {open && (
              <Button variant="contained" onClick={() => setResolveOpen(true)}>{t('complaints.resolve')}</Button>
            )}
          </Stack>
        }
      />
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 7 }}>
          <Stack spacing={3}>
            <ComplaintCard complaint={complaint} linkBase="/admin" />
            <ComplaintThread complaint={complaint} role="Admin" onUpdated={() => void queryClient.invalidateQueries({ queryKey: ['admin', 'complaint', complaintId] })} />
            <Card>
              <CardHeader title={t('chat.title')} subheader={t('admin.chatTranscript')} />
              <CardContent>
                {(messages ?? []).length === 0 && <Typography variant="body2" color="text.secondary">{t('chat.empty')}</Typography>}
                <Stack spacing={1}>
                  {(messages ?? []).map((m) => (
                    <Box key={m.id} sx={{ p: 1, borderRadius: 1, bgcolor: m.senderRole === 'Customer' ? 'action.hover' : 'primary.50', alignSelf: m.senderRole === 'Customer' ? 'flex-start' : 'flex-end', maxWidth: '85%' }}>
                      <Typography variant="caption" color="text.secondary">
                        {m.senderName} ({t(`roles.${m.senderRole}`)}) · {formatDateTime(m.sentAt)}
                      </Typography>
                      <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap' }}>{m.content}</Typography>
                    </Box>
                  ))}
                </Stack>
              </CardContent>
            </Card>
          </Stack>
        </Grid>
        <Grid size={{ xs: 12, md: 5 }}>
          <Stack spacing={3}>
            <Card>
              <CardHeader title={`${t('bookings.booking')} #${booking.id}`} subheader={localized(booking.serviceNameAr, booking.serviceNameEn, i18n.language)} action={<Button component={RouterLink} to={`/admin/bookings/${booking.id}`}>{t('common.open')}</Button>} />
              <CardContent>
                <Stack spacing={1}>
                  <Stack direction="row" spacing={1}><StatusChip kind="booking" value={booking.status} />{booking.payment && <StatusChip kind="payment" value={booking.payment.status} />}</Stack>
                  <Typography variant="body2"><strong>{t('roles.Customer')}:</strong> {booking.customer?.displayName} · <span style={{ direction: 'ltr', display: 'inline-block' }}>{booking.customer?.phone}</span></Typography>
                  <Typography variant="body2"><strong>{t('roles.Technician')}:</strong> <Link component={RouterLink} to={`/admin/technicians/${booking.technician?.id}`}>{booking.technician?.displayName}</Link></Typography>
                  <Typography variant="body2"><strong>{t('bookings.preferredDate')}:</strong> {formatDateTime(booking.preferredDate)}</Typography>
                  <Typography variant="body2"><strong>{t('location.address')}:</strong> {booking.address}</Typography>
                  <QuoteBreakdown quote={booking.quote} showCommission />
                </Stack>
              </CardContent>
            </Card>
            {(booking.workPhotos?.length ?? 0) > 0 && (
              <Card>
                <CardHeader title={t('photos.title')} />
                <CardContent>
                  <ImageGallery urls={(booking.workPhotos ?? []).map((p) => p.url ?? '')} altPrefix={t('photos.title')} />
                </CardContent>
              </Card>
            )}
          </Stack>
        </Grid>
      </Grid>
      <ResolveDialog open={resolveOpen} maxRefund={booking.quote?.totalAmount ?? 0} onClose={() => setResolveOpen(false)} onConfirm={(action, note, refundAmount) => resolve.mutateAsync({ action, note, refundAmount })} />
    </Box>
  );
}

export function AdminComplaintsPage() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const [status, setStatus] = useState<ComplaintStatus | ''>('');
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const query = useQuery({ queryKey: ['complaints', 'admin', status, search, page], queryFn: () => complaintsApi.list({ status: status ? [status] : undefined, search: search || undefined, page, pageSize: 25 }) });
  return (
    <Box>
      <PageHeader title={t('nav.complaints')} subtitle={t('admin.complaintsSubtitle')} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ mb: 2 }} component="form" onSubmit={(e) => { e.preventDefault(); setPage(1); setSearch(searchInput.trim()); }}>
        <TextField size="small" placeholder={t('common.search')} value={searchInput} onChange={(e) => setSearchInput(e.target.value)} InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }} sx={{ flex: 1 }} />
        <TextField select size="small" label={t('common.status')} value={status} onChange={(e) => { setPage(1); setStatus(e.target.value as ComplaintStatus | ''); }} sx={{ minWidth: 180 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {ComplaintStatusValues.map((s) => (
            <MenuItem key={s} value={s}>{t(`status.complaint.${s}`)}</MenuItem>
          ))}
        </TextField>
        <Button type="submit" variant="outlined">{t('common.search')}</Button>
      </Stack>
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && (
        <Card>
          {(query.data.items ?? []).length === 0 ? (
            <EmptyState title={t('common.noResults')} />
          ) : (
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>#</TableCell>
                  <TableCell>{t('complaints.subject')}</TableCell>
                  <TableCell>{t('bookings.booking')}</TableCell>
                  <TableCell>{t('roles.Customer')}</TableCell>
                  <TableCell>{t('roles.Technician')}</TableCell>
                  <TableCell>{t('common.status')}</TableCell>
                  <TableCell>{t('complaints.responses')}</TableCell>
                  <TableCell>{t('common.createdAt')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {(query.data.items ?? []).map((c) => (
                  <TableRow key={c.id} hover sx={{ cursor: 'pointer' }} onClick={() => navigate(`/admin/complaints/${c.id}`)}>
                    <TableCell>{c.id}</TableCell>
                    <TableCell>{c.subject}</TableCell>
                    <TableCell>#{c.bookingId} · {localized(c.serviceNameAr, c.serviceNameEn, i18n.language)}</TableCell>
                    <TableCell>{c.customerName}</TableCell>
                    <TableCell>{c.technicianName}</TableCell>
                    <TableCell><StatusChip kind="complaint" value={c.status} /></TableCell>
                    <TableCell>
                      {c.responseCount}
                      {c.status !== 'RESOLVED' && c.technicianResponseRequired && (
                        <Typography variant="caption" display="block" color="warning.main">{t('complaints.responseRequired')}</Typography>
                      )}
                    </TableCell>
                    <TableCell>{formatDateTime(c.createdAt)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
          <Box sx={{ px: 2, pb: 1 }}>
            <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
          </Box>
        </Card>
      )}
    </Box>
  );
}

export default AdminComplaintsPage;
