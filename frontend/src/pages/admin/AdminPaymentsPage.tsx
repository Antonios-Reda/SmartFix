import { Alert, Box, Button, Card, Dialog, DialogActions, DialogContent, DialogTitle, Divider, InputAdornment, Link, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink } from 'react-router-dom';
import { adminApi } from '@/api/endpoints';
import { PaymentMethodValues, PaymentStatusValues, type PaymentMethod, type PaymentStatus } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { ProtectedImage } from '@/components/ProtectedImage';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatMoney, formatPercent, localized } from '@/i18n/format';
import { ReasonDialog } from './adminShared';

/** Proof viewer + verify/reject actions for one electronic payment (admin is the only role that can VERIFY). */
function PaymentReviewDialog({ paymentId, onClose }: { paymentId: number | null; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [rejectOpen, setRejectOpen] = useState(false);
  const [verifyOpen, setVerifyOpen] = useState(false);
  const query = useQuery({ queryKey: ['admin', 'payment', paymentId], queryFn: () => adminApi.payment(paymentId!), enabled: paymentId != null });
  const done = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin'] });
    void queryClient.invalidateQueries({ queryKey: ['booking'] });
    setRejectOpen(false);
    setVerifyOpen(false);
    onClose();
  };
  const verify = useMutation({ mutationFn: () => adminApi.verifyPayment(paymentId!), onSuccess: done, onError: handleError });
  const reject = useMutation({ mutationFn: (reason: string) => adminApi.rejectPayment(paymentId!, reason), onSuccess: done, onError: handleError });
  const p = query.data;
  // Cash is confirmed by the technician on site; the platform never "verifies" cash it did not receive.
  const canDecide = p && p.method !== 'CASH' && (p.status === 'AWAITING_VERIFICATION' || p.status === 'PENDING_PAYMENT');
  const latestProof = (p?.proofs ?? []).find((x) => !x.isSuperseded) ?? (p?.proofs ?? [])[0];
  return (
    <Dialog open={paymentId != null} onClose={onClose} fullWidth maxWidth="md">
      <DialogTitle>{t('payments.review')} #{paymentId}</DialogTitle>
      <DialogContent>
        {query.isLoading && <LoadingState />}
        {query.isError && <ErrorState error={query.error} />}
        {p && (
          <Stack spacing={2}>
            <Stack direction="row" spacing={2} alignItems="center" useFlexGap flexWrap="wrap">
              <Typography variant="h5">{formatMoney(p.amount, p.currency ?? 'EGP')}</Typography>
              <StatusChip kind="payment" value={p.status} />
              <Typography variant="body2">{t(`paymentMethod.${p.method}`)}</Typography>
              <Link component={RouterLink} to={`/admin/bookings/${p.bookingId}`} onClick={onClose}>
                {t('bookings.booking')} #{p.bookingId}
              </Link>
            </Stack>
            <Typography variant="body2" color="text.secondary">{t('payments.flowDirection')}: {t(`payments.direction.${p.method}`)}</Typography>
            {p.breakdown && (
              <Table size="small" sx={{ maxWidth: 420 }} data-testid="payment-breakdown">
                <TableBody>
                  <TableRow><TableCell>{t('payments.serviceTotal')}</TableCell><TableCell align="right">{formatMoney(p.breakdown.serviceTotal, p.currency ?? 'EGP')}</TableCell></TableRow>
                  <TableRow><TableCell>{t('payments.platformCommission', { rate: formatPercent(p.breakdown.commissionRate) })}</TableCell><TableCell align="right">{formatMoney(p.breakdown.commissionAmount, p.currency ?? 'EGP')}</TableCell></TableRow>
                  <TableRow><TableCell>{t('payments.technicianNet')}</TableCell><TableCell align="right"><strong>{formatMoney(p.breakdown.technicianNet, p.currency ?? 'EGP')}</strong></TableCell></TableRow>
                </TableBody>
              </Table>
            )}
            {p.method === 'CASH' && (
              <Alert severity={p.cashReceivedAt ? 'success' : 'info'}>
                {p.cashReceivedAt ? t('payments.cashReceivedAt', { when: formatDateTime(p.cashReceivedAt) }) : t('payments.cashNotReviewed')}
              </Alert>
            )}
            {p.verifiedAt && <Alert severity="success">{t('payments.verifiedAt', { when: formatDateTime(p.verifiedAt) })}</Alert>}
            {p.rejectionReason && <Alert severity="error">{t('payments.rejectedReason', { reason: p.rejectionReason })}</Alert>}
            <Divider />
            <Typography variant="subtitle2">{t('payments.submittedProof')}</Typography>
            {(p.proofs ?? []).length === 0 && <Typography variant="body2" color="text.secondary">{t('payments.noProof')}</Typography>}
            <Stack spacing={2}>
              {(p.proofs ?? []).map((proof) => (
                <Stack key={proof.id} direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ opacity: proof.isSuperseded ? 0.5 : 1 }}>
                  {(proof.fileName ?? '').toLowerCase().endsWith('.pdf') ? (
                    <Link href={proof.url ?? '#'} target="_blank" rel="noopener">{proof.fileName}</Link>
                  ) : (
                    <ProtectedImage url={proof.url} alt={t('payments.proof')} height={220} width={300} onClick={() => window.open(proof.url ?? '#', '_blank', 'noopener')} />
                  )}
                  <Box>
                    <Typography variant="body2">{formatDateTime(proof.submittedAt)}{proof.isSuperseded ? ` · ${t('payments.superseded')}` : ''}</Typography>
                    {proof.transferReference && <Typography variant="body2">{t('payments.reference')}: <span style={{ direction: 'ltr', unicodeBidi: 'isolate' }}>{proof.transferReference}</span></Typography>}
                    {proof.note && <Typography variant="body2" color="text.secondary">{proof.note}</Typography>}
                  </Box>
                </Stack>
              ))}
            </Stack>
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.close')}</Button>
        {canDecide && (
          <>
            <Button color="error" variant="outlined" onClick={() => setRejectOpen(true)}>{t('payments.reject')}</Button>
            <Button variant="contained" color="success" disabled={!latestProof || verify.isPending} onClick={() => setVerifyOpen(true)}>{t('payments.verify')}</Button>
          </>
        )}
      </DialogActions>
      <ConfirmDialog
        open={verifyOpen}
        title={t('payments.verifyTitle')}
        description={`${t('payments.verifyDescription')}${latestProof?.transferReference ? ` (${t('payments.reference')}: ${latestProof.transferReference})` : ''}`}
        confirmLabel={t('payments.verify')}
        onClose={() => setVerifyOpen(false)}
        onConfirm={() => verify.mutateAsync().catch(() => undefined)}
      />
      <ReasonDialog open={rejectOpen} title={t('payments.rejectTitle')} label={t('bookings.reason')} destructive confirmLabel={t('payments.reject')} onClose={() => setRejectOpen(false)} onConfirm={(r) => reject.mutateAsync(r)} />
    </Dialog>
  );
}

export function AdminPaymentsPage() {
  const { t, i18n } = useTranslation();
  const [status, setStatus] = useState<PaymentStatus | ''>('AWAITING_VERIFICATION');
  const [method, setMethod] = useState<PaymentMethod | ''>('');
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<number | null>(null);
  const query = useQuery({
    queryKey: ['admin', 'payments', status, method, search, page],
    queryFn: () => adminApi.payments({ status: status || undefined, method: method || undefined, search: search || undefined, page, pageSize: 25 }),
  });
  return (
    <Box>
      <PageHeader title={t('nav.payments')} subtitle={t('admin.paymentsSubtitle')} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ mb: 2 }} component="form" onSubmit={(e) => { e.preventDefault(); setPage(1); setSearch(searchInput.trim()); }}>
        <TextField size="small" placeholder={t('admin.searchBookings')} value={searchInput} onChange={(e) => setSearchInput(e.target.value)} InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }} sx={{ flex: 1 }} />
        <TextField select size="small" label={t('common.status')} value={status} onChange={(e) => { setPage(1); setStatus(e.target.value as PaymentStatus | ''); }} sx={{ minWidth: 220 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {PaymentStatusValues.map((s) => (
            <MenuItem key={s} value={s}>{t(`status.payment.${s}`)}</MenuItem>
          ))}
        </TextField>
        <TextField select size="small" label={t('payments.method')} value={method} onChange={(e) => { setPage(1); setMethod(e.target.value as PaymentMethod | ''); }} sx={{ minWidth: 160 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {PaymentMethodValues.map((m) => (
            <MenuItem key={m} value={m}>{t(`paymentMethod.${m}`)}</MenuItem>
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
                  <TableCell>{t('bookings.booking')}</TableCell>
                  <TableCell>{t('bookings.service')}</TableCell>
                  <TableCell>{t('roles.Customer')}</TableCell>
                  <TableCell>{t('roles.Technician')}</TableCell>
                  <TableCell>{t('payments.method')}</TableCell>
                  <TableCell align="right">{t('bookings.total')}</TableCell>
                  <TableCell>{t('common.status')}</TableCell>
                  <TableCell align="right">{t('payments.proof')}</TableCell>
                  <TableCell>{t('common.updatedAt')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {(query.data.items ?? []).map((p) => (
                  <TableRow key={p.id} hover sx={{ cursor: 'pointer' }} onClick={() => setSelected(p.id)}>
                    <TableCell>{p.id}</TableCell>
                    <TableCell>#{p.bookingId}</TableCell>
                    <TableCell>{localized(p.serviceNameAr, p.serviceNameEn, i18n.language)}</TableCell>
                    <TableCell>{p.customerName}</TableCell>
                    <TableCell>{p.technicianName}</TableCell>
                    <TableCell>{t(`paymentMethod.${p.method}`)}</TableCell>
                    <TableCell align="right">{formatMoney(p.amount, p.currency ?? 'EGP')}</TableCell>
                    <TableCell><StatusChip kind="payment" value={p.status} /></TableCell>
                    <TableCell align="right">{p.proofCount}</TableCell>
                    <TableCell>{formatDateTime(p.updatedAt)}</TableCell>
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
      <PaymentReviewDialog paymentId={selected} onClose={() => setSelected(null)} />
    </Box>
  );
}

export default AdminPaymentsPage;
