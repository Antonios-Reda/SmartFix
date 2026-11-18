import { Alert, Box, Button, Card, CardContent, Dialog, DialogActions, DialogContent, DialogTitle, Link, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink } from 'react-router-dom';
import { useSnackbar } from 'notistack';
import { adminApi } from '@/api/endpoints';
import { SettlementStatusValues, type CommissionSettlementDto, type SettlementStatus } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { ProtectedImage } from '@/components/ProtectedImage';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatMoney } from '@/i18n/format';
import { ReasonDialog } from './adminShared';

/** Verify dialog: admin enters the amount that actually arrived; only that amount reduces the technician's debt. */
function VerifyDialog({ settlement, onClose }: { settlement: CommissionSettlementDto | null; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const { enqueueSnackbar } = useSnackbar();
  const [amount, setAmount] = useState<string>('');
  const [note, setNote] = useState('');
  const declared = settlement?.declaredAmount ?? 0;
  const effective = amount === '' ? declared : Number(amount);
  const valid = Number.isFinite(effective) && effective > 0 && effective <= declared;
  const verify = useMutation({
    mutationFn: () => adminApi.verifySettlement(settlement!.id, { verifiedAmount: amount === '' ? null : effective, note: note.trim() || null }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin'] });
      enqueueSnackbar(t('admin.settlementVerified'), { variant: 'success' });
      setAmount(''); setNote('');
      onClose();
    },
    onError: handleError,
  });
  return (
    <Dialog open={settlement != null} onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>{t('admin.verifyTitle')}</DialogTitle>
      <DialogContent>
        {settlement && (
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Typography variant="body2">{t('admin.verifyDescription')}</Typography>
            <Typography variant="body2">
              {settlement.technicianName} · {t(`paymentMethod.${settlement.method}`)} · {t('payments.reference')}: <span style={{ direction: 'ltr', unicodeBidi: 'isolate' }}>{settlement.transferReference}</span>
            </Typography>
            <TextField
              label={t('admin.verifiedAmount')}
              type="number"
              value={amount}
              placeholder={String(declared)}
              onChange={(e) => setAmount(e.target.value)}
              inputProps={{ min: 0.01, max: declared, step: 0.01, inputMode: 'decimal' }}
              error={!valid}
              helperText={t('earnings.maxAmount', { amount: formatMoney(declared, settlement.currency ?? 'EGP') })}
              autoFocus
            />
            <TextField label={t('common.note')} value={note} onChange={(e) => setNote(e.target.value)} multiline minRows={2} inputProps={{ maxLength: 500 }} />
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <Button variant="contained" color="success" disabled={!valid || verify.isPending} onClick={() => verify.mutateAsync().catch(() => undefined)}>
          {t('admin.verifySettlement')}
        </Button>
      </DialogActions>
    </Dialog>
  );
}

export function AdminSettlementsPage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const { enqueueSnackbar } = useSnackbar();
  const [status, setStatus] = useState<SettlementStatus | ''>('PENDING_VERIFICATION');
  const [page, setPage] = useState(1);
  const [verifying, setVerifying] = useState<CommissionSettlementDto | null>(null);
  const [rejecting, setRejecting] = useState<CommissionSettlementDto | null>(null);
  const query = useQuery({ queryKey: ['admin', 'settlements', status, page], queryFn: () => adminApi.settlements({ status: status || undefined, page, pageSize: 25 }) });
  const debtors = useQuery({ queryKey: ['admin', 'commission', 'debtors'], queryFn: adminApi.commissionDebtors });
  const reject = useMutation({
    mutationFn: ({ id, reason }: { id: number; reason: string }) => adminApi.rejectSettlement(id, reason),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin'] });
      enqueueSnackbar(t('admin.settlementRejected'), { variant: 'info' });
      setRejecting(null);
    },
    onError: handleError,
  });
  return (
    <Box>
      <PageHeader
        title={t('admin.settlements')}
        subtitle={t('admin.settlementsSubtitle')}
        actions={
          <TextField select size="small" label={t('common.status')} value={status} onChange={(e) => { setPage(1); setStatus(e.target.value as SettlementStatus | ''); }} sx={{ minWidth: 200 }}>
            <MenuItem value="">{t('common.all')}</MenuItem>
            {SettlementStatusValues.map((s) => (
              <MenuItem key={s} value={s}>{t(`status.settlement.${s}`)}</MenuItem>
            ))}
          </TextField>
        }
      />

      <Card sx={{ mb: 3 }}>
        <CardContent>
          <Typography variant="h6" sx={{ mb: 1 }}>{t('admin.debtors')}</Typography>
          {debtors.isLoading && <LoadingState />}
          {debtors.isError && <ErrorState error={debtors.error} onRetry={() => debtors.refetch()} />}
          {debtors.data && (debtors.data.length === 0 ? (
            <Alert severity="success">{t('admin.noDebtors')}</Alert>
          ) : (
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>{t('admin.technician')}</TableCell>
                  <TableCell align="right">{t('earnings.outstanding')}</TableCell>
                  <TableCell align="right">{t('earnings.pendingVerification')}</TableCell>
                  <TableCell align="right">{t('earnings.debtsTitle')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {debtors.data.map((d) => (
                  <TableRow key={d.technicianId} hover>
                    <TableCell><Link component={RouterLink} to={`/admin/technicians/${d.technicianId}`}>{d.technicianName ?? `#${d.technicianId}`}</Link></TableCell>
                    <TableCell align="right"><strong>{formatMoney(d.outstandingAmount, d.currency ?? 'EGP')}</strong></TableCell>
                    <TableCell align="right">{formatMoney(d.pendingVerificationAmount, d.currency ?? 'EGP')}</TableCell>
                    <TableCell align="right">{d.openDebts}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          ))}
        </CardContent>
      </Card>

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
                  <TableCell>{t('common.date')}</TableCell>
                  <TableCell>{t('admin.technician')}</TableCell>
                  <TableCell>{t('payments.method')}</TableCell>
                  <TableCell>{t('payments.reference')}</TableCell>
                  <TableCell align="right">{t('earnings.declared')}</TableCell>
                  <TableCell align="right">{t('earnings.verified')}</TableCell>
                  <TableCell>{t('admin.receipt')}</TableCell>
                  <TableCell>{t('common.status')}</TableCell>
                  <TableCell align="right">{t('common.actions')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {(query.data.items ?? []).map((s) => (
                  <TableRow key={s.id} hover>
                    <TableCell>{s.id}</TableCell>
                    <TableCell>{formatDateTime(s.submittedAt)}</TableCell>
                    <TableCell><Link component={RouterLink} to={`/admin/technicians/${s.technicianId}`}>{s.technicianName ?? `#${s.technicianId}`}</Link></TableCell>
                    <TableCell>{t(`paymentMethod.${s.method}`)}</TableCell>
                    <TableCell>
                      <span style={{ direction: 'ltr', unicodeBidi: 'isolate' }}>{s.transferReference}</span>
                      {s.note && <Typography variant="caption" display="block" color="text.secondary">{s.note}</Typography>}
                    </TableCell>
                    <TableCell align="right">{formatMoney(s.declaredAmount, s.currency ?? 'EGP')}</TableCell>
                    <TableCell align="right">{s.verifiedAmount != null ? formatMoney(s.verifiedAmount, s.currency ?? 'EGP') : '—'}</TableCell>
                    <TableCell>
                      {s.receiptUrl ? (
                        (s.receiptFileName ?? '').toLowerCase().endsWith('.pdf') ? (
                          <Link href={s.receiptUrl} target="_blank" rel="noopener">{s.receiptFileName}</Link>
                        ) : (
                          <ProtectedImage url={s.receiptUrl} alt={t('admin.receipt')} height={56} width={80} onClick={() => window.open(s.receiptUrl ?? '#', '_blank', 'noopener')} />
                        )
                      ) : (
                        <Typography variant="caption" color="text.secondary">{t('admin.noReceipt')}</Typography>
                      )}
                    </TableCell>
                    <TableCell>
                      <StatusChip kind="settlement" value={s.status} />
                      {s.reviewedAt && <Typography variant="caption" display="block" color="text.secondary">{formatDateTime(s.reviewedAt)}{s.reviewedByAdminId != null ? ` · #${s.reviewedByAdminId}` : ''}</Typography>}
                      {s.rejectionReason && <Typography variant="caption" display="block" color="error">{s.rejectionReason}</Typography>}
                      {(s.allocations ?? []).length > 0 && (
                        <Typography variant="caption" display="block" color="text.secondary">
                          {t('earnings.allocations')}: {(s.allocations ?? []).map((a) => `#${a.bookingId} ${formatMoney(a.amount, s.currency ?? 'EGP')}`).join(' · ')}
                        </Typography>
                      )}
                    </TableCell>
                    <TableCell align="right">
                      {s.status === 'PENDING_VERIFICATION' && (
                        <Stack direction="row" spacing={1} justifyContent="flex-end">
                          <Button size="small" color="error" variant="outlined" onClick={() => setRejecting(s)}>{t('admin.rejectSettlement')}</Button>
                          <Button size="small" color="success" variant="contained" onClick={() => setVerifying(s)}>{t('admin.verifySettlement')}</Button>
                        </Stack>
                      )}
                    </TableCell>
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
      <VerifyDialog settlement={verifying} onClose={() => setVerifying(null)} />
      <ReasonDialog
        open={rejecting != null}
        title={t('admin.rejectTitle')}
        label={t('bookings.reason')}
        destructive
        confirmLabel={t('admin.rejectSettlement')}
        onClose={() => setRejecting(null)}
        onConfirm={(reason) => reject.mutateAsync({ id: rejecting!.id, reason })}
      />
    </Box>
  );
}

export default AdminSettlementsPage;
