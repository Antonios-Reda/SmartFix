import { Alert, Box, Button, Card, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, Divider, FormControlLabel, Link, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Tooltip, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink } from 'react-router-dom';
import { adminApi } from '@/api/endpoints';
import { toApiError } from '@/api/errors';
import { PaymentMethodValues, PayoutStatusValues, type PaymentMethod, type PayoutDestinationInput, type PayoutDto, type PayoutStatus } from '@/api/types';
import { useSnackbar } from 'notistack';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatMoney, localized } from '@/i18n/format';
import { useFieldMessage } from '@/pages/public/useFormErrors';
import { ConfiguredAccount, DestinationSummary, SnapshotView } from './PayoutDestinationPanel';

type PayoutMethod = Extract<PaymentMethod, 'BANK_TRANSFER' | 'INSTAPAY'>;
const emptyDestination: PayoutDestinationInput = { holderName: '', bankName: '', accountNumber: '', iban: '', instaPayIdentifier: '', mobile: '' };

/**
 * Records a manual transfer. The administrator first sees WHERE the money must go (the technician's configured account
 * for the chosen method, in full); when none exists, the transfer can only be recorded with an explicitly entered
 * destination, which is stored as ADMIN_ENTERED. The backend enforces the same rules (422 PAYOUT_DESTINATION_MISSING).
 */
function MarkPaidDialog({ payout, onClose }: { payout: PayoutDto | null; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const message = useFieldMessage();
  const { enqueueSnackbar } = useSnackbar();
  const [method, setMethod] = useState<PayoutMethod>('BANK_TRANSFER');
  const [reference, setReference] = useState('');
  const [note, setNote] = useState('');
  const [manual, setManual] = useState(false);
  const [destination, setDestination] = useState<PayoutDestinationInput>(emptyDestination);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [confirm, setConfirm] = useState(false);

  const detail = useQuery({ queryKey: ['admin', 'payout', payout?.id], queryFn: () => adminApi.payout(payout!.id), enabled: payout != null });
  const details = detail.data?.technicianPayoutDetails;
  const configuredForMethod = Boolean(method === 'INSTAPAY' ? details?.instaPay : details?.bank);
  const useManual = manual || (details != null && !configuredForMethod);

  // Default to the technician's preferred method once their details are known.
  useEffect(() => {
    if (details?.preferredMethod === 'INSTAPAY' || details?.preferredMethod === 'BANK_TRANSFER') setMethod(details.preferredMethod);
  }, [details?.preferredMethod]);

  const reset = () => { setReference(''); setNote(''); setMethod('BANK_TRANSFER'); setManual(false); setDestination(emptyDestination); setFieldErrors({}); setConfirm(false); };
  const close = () => { reset(); onClose(); };
  const mark = useMutation({
    mutationFn: () =>
      adminApi.markPayoutPaid(payout!.id, {
        method,
        bankTransferReference: reference.trim(),
        note: note.trim() || null,
        destination: useManual
          ? {
              holderName: destination.holderName.trim(),
              bankName: method === 'BANK_TRANSFER' ? destination.bankName?.trim() || null : null,
              accountNumber: method === 'BANK_TRANSFER' ? destination.accountNumber?.trim() || null : null,
              iban: method === 'BANK_TRANSFER' ? destination.iban?.trim() || null : null,
              instaPayIdentifier: method === 'INSTAPAY' ? destination.instaPayIdentifier?.trim() || null : null,
              mobile: method === 'INSTAPAY' ? destination.mobile?.trim() || null : null,
            }
          : null,
      }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin'] });
      enqueueSnackbar(t('payouts.markedPaid'), { variant: 'success' });
      close();
    },
    onError: (e) => {
      const apiError = toApiError(e);
      const errors = apiError.fieldErrors();
      if (Object.keys(errors).length > 0) setFieldErrors(errors);
      else handleError(e);
    },
  });

  const referenceValid = reference.trim().length >= 3 && reference.trim().length <= 100;
  const manualValid = !useManual || (
    destination.holderName.trim().length >= 3 &&
    (method === 'INSTAPAY' ? Boolean(destination.instaPayIdentifier?.trim()) : Boolean(destination.bankName?.trim() && destination.accountNumber?.trim()))
  );
  const canSubmit = referenceValid && manualValid && detail.isSuccess && !mark.isPending;
  const destinationField = (key: keyof PayoutDestinationInput, label: string, ltr = false) => {
    const err = fieldErrors[`destination.${key}`];
    return (
      <TextField
        label={label}
        value={destination[key] ?? ''}
        onChange={(e) => { setDestination({ ...destination, [key]: e.target.value }); if (err) setFieldErrors(({ [`destination.${key}`]: _omit, ...rest }) => rest); }}
        error={Boolean(err)}
        helperText={message(err)}
        inputProps={ltr ? { dir: 'ltr', autoComplete: 'off' } : { autoComplete: 'off' }}
        size="small"
      />
    );
  };
  const methodLabel = t(`paymentMethod.${method}`);
  const summaryForConfirm = useMemo(() => {
    if (!payout) return '';
    const dest = useManual
      ? `${destination.holderName.trim()} · ${method === 'INSTAPAY' ? destination.instaPayIdentifier?.trim() : `${destination.bankName?.trim()} ${destination.accountNumber?.trim()}`}`
      : method === 'INSTAPAY' ? `${details?.instaPay?.holderName ?? ''} · ${details?.instaPay?.identifier ?? details?.instaPay?.identifierMasked ?? ''}` : `${details?.bank?.beneficiaryName ?? ''} · ${details?.bank?.bankName ?? ''} ${details?.bank?.accountNumber ?? details?.bank?.accountNumberMasked ?? ''}`;
    return `${formatMoney(payout.payoutAmount, payout.currency ?? 'EGP')} → ${payout.technicianName ?? ''} · ${methodLabel} · ${dest} · ${t('payouts.bankReference')}: ${reference.trim()}`;
  }, [payout, useManual, destination, method, details, methodLabel, reference, t]);

  return (
    <Dialog open={payout != null} onClose={close} fullWidth maxWidth="sm">
      <DialogTitle>{t('payouts.markPaidTitle')}</DialogTitle>
      <DialogContent>
        {payout && (
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Typography variant="body2">
              {t('payouts.markPaidDescription', { amount: formatMoney(payout.payoutAmount, payout.currency ?? 'EGP'), name: payout.technicianName ?? `#${payout.technicianId}` })}
            </Typography>
            <Typography variant="body2" color="text.secondary">
              {t('bookings.booking')} #{payout.bookingId} · {t('bookings.total')} {formatMoney(payout.totalAmount, payout.currency ?? 'EGP')} − {t('earnings.commission')} {formatMoney(payout.commissionAmount, payout.currency ?? 'EGP')}
            </Typography>
            <Typography variant="body2" color="text.secondary">{t('payouts.recordTransferHint')}</Typography>

            <TextField select label={t('payouts.method')} value={method} onChange={(e) => { setMethod(e.target.value as PayoutMethod); setFieldErrors({}); }} size="small">
              {PaymentMethodValues.filter((m): m is PayoutMethod => m !== 'CASH').map((m) => (
                <MenuItem key={m} value={m}>{t(`paymentMethod.${m}`)}</MenuItem>
              ))}
            </TextField>

            {detail.isLoading && <LoadingState minHeight={80} />}
            {detail.isError && <ErrorState error={detail.error} onRetry={() => detail.refetch()} />}
            {details && (
              <Box sx={{ p: 2, borderRadius: 1, border: 1, borderColor: configuredForMethod ? 'divider' : 'warning.main', bgcolor: 'background.default' }}>
                <Typography variant="subtitle2" sx={{ mb: 1 }}>{t('payoutDetails.destinationFor', { method: methodLabel })}</Typography>
                {details.decryptionFailed && <Alert severity="warning" sx={{ mb: 1 }}>{t('payoutDetails.decryptionFailed')}</Alert>}
                {configuredForMethod ? (
                  <>
                    <ConfiguredAccount details={details} method={method} />
                    <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 1 }}>
                      {t('payoutDetails.transferInstruction', { amount: formatMoney(payout.payoutAmount, payout.currency ?? 'EGP') })}
                    </Typography>
                    {details.preferredMethod && details.preferredMethod !== method && (
                      <Typography variant="caption" color="warning.main" display="block">
                        {t('payoutDetails.preferred')}: {t(`paymentMethod.${details.preferredMethod}`)}
                      </Typography>
                    )}
                  </>
                ) : (
                  <Alert severity="warning" role="alert">
                    <Typography variant="subtitle2">{details.configured ? t('payoutDetails.noDestinationForMethod', { method: methodLabel }) : t('payoutDetails.missing')}</Typography>
                    <Typography variant="body2">{t('payoutDetails.missingHint')}</Typography>
                    <Link component={RouterLink} to={`/admin/technicians/${payout.technicianId}`} variant="body2">{t('payoutDetails.viewTechnician')}</Link>
                  </Alert>
                )}
              </Box>
            )}

            {details && configuredForMethod && (
              <FormControlLabel control={<Checkbox checked={manual} onChange={(e) => setManual(e.target.checked)} />} label={t('payoutDetails.enterManually')} />
            )}
            {useManual && details && (
              <Stack spacing={1.5}>
                {!configuredForMethod && <Typography variant="subtitle2">{t('payoutDetails.enterManually')}</Typography>}
                <Typography variant="caption" color="text.secondary">{t('payoutDetails.enterManuallyHint')}</Typography>
                {destinationField('holderName', t('payoutDetails.holderName'))}
                {method === 'INSTAPAY' ? (
                  <>
                    {destinationField('instaPayIdentifier', t('payoutDetails.instaPayIdentifier'), true)}
                    {destinationField('mobile', t('payoutDetails.instaPayMobile'), true)}
                  </>
                ) : (
                  <>
                    {destinationField('bankName', t('payoutDetails.bankName'))}
                    {destinationField('accountNumber', t('payoutDetails.accountNumber'), true)}
                    {destinationField('iban', t('payoutDetails.iban'), true)}
                  </>
                )}
              </Stack>
            )}

            <Divider />
            <TextField label={t('payouts.bankReference')} value={reference} onChange={(e) => setReference(e.target.value)} inputProps={{ maxLength: 100, dir: 'ltr' }} required error={reference !== '' && !referenceValid} size="small" />
            <TextField label={t('common.note')} value={note} onChange={(e) => setNote(e.target.value)} multiline minRows={2} inputProps={{ maxLength: 500 }} size="small" />
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={close}>{t('common.cancel')}</Button>
        <Button variant="contained" disabled={!canSubmit} onClick={() => setConfirm(true)}>
          {t('payouts.markPaid')}
        </Button>
      </DialogActions>
      <ConfirmDialog
        open={confirm}
        title={t('payouts.markPaidTitle')}
        description={summaryForConfirm}
        confirmLabel={t('common.confirm')}
        onClose={() => setConfirm(false)}
        onConfirm={() => mark.mutateAsync().catch(() => undefined)}
      />
    </Dialog>
  );
}

/** Read-only detail for a PAID payout: the immutable destination snapshot. */
function PayoutDetailDialog({ payout, onClose }: { payout: PayoutDto | null; onClose: () => void }) {
  const { t } = useTranslation();
  const detail = useQuery({ queryKey: ['admin', 'payout', payout?.id], queryFn: () => adminApi.payout(payout!.id), enabled: payout != null });
  return (
    <Dialog open={payout != null} onClose={onClose} fullWidth maxWidth="sm">
      <DialogTitle>{t('payoutDetails.destination')} · #{payout?.id}</DialogTitle>
      <DialogContent>
        {detail.isLoading && <LoadingState minHeight={120} />}
        {detail.isError && <ErrorState error={detail.error} onRetry={() => detail.refetch()} />}
        {detail.data && (
          <Stack spacing={2} sx={{ mt: 1 }}>
            {detail.data.snapshot ? (
              <SnapshotView snapshot={detail.data.snapshot} />
            ) : (
              <Alert severity="info">
                <Typography variant="subtitle2">{t('payoutDetails.unavailable')}</Typography>
                <Typography variant="body2">{t('payoutDetails.unavailableHint')}</Typography>
              </Alert>
            )}
            {detail.data.payout.note && <Typography variant="body2" color="text.secondary">{t('common.note')}: {detail.data.payout.note}</Typography>}
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.close')}</Button>
      </DialogActions>
    </Dialog>
  );
}

export function AdminPayoutsPage() {
  const { t, i18n } = useTranslation();
  const [status, setStatus] = useState<PayoutStatus | ''>('AVAILABLE');
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<PayoutDto | null>(null);
  const [viewing, setViewing] = useState<PayoutDto | null>(null);
  const query = useQuery({ queryKey: ['admin', 'payouts', status, page], queryFn: () => adminApi.payouts({ status: status || undefined, page, pageSize: 25 }) });
  return (
    <Box>
      <PageHeader
        title={t('nav.payouts')}
        subtitle={t('admin.payoutsSubtitle')}
        actions={
          <TextField select size="small" label={t('common.status')} value={status} onChange={(e) => { setPage(1); setStatus(e.target.value as PayoutStatus | ''); }} sx={{ minWidth: 160 }}>
            <MenuItem value="">{t('common.all')}</MenuItem>
            {PayoutStatusValues.map((s) => (
              <MenuItem key={s} value={s}>{t(`status.payout.${s}`)}</MenuItem>
            ))}
          </TextField>
        }
      />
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
                  <TableCell>{t('roles.Technician')}</TableCell>
                  <TableCell>{t('bookings.service')}</TableCell>
                  <TableCell align="right">{t('bookings.total')}</TableCell>
                  <TableCell align="right">{t('earnings.commission')}</TableCell>
                  <TableCell align="right">{t('earnings.payout')}</TableCell>
                  <TableCell>{t('payoutDetails.destination')}</TableCell>
                  <TableCell>{t('payments.status')}</TableCell>
                  <TableCell>{t('common.status')}</TableCell>
                  <TableCell align="right">{t('common.actions')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {(query.data.items ?? []).map((p) => (
                  <TableRow key={p.id} hover>
                    <TableCell>{p.id}</TableCell>
                    <TableCell><Link component={RouterLink} to={`/admin/bookings/${p.bookingId}`}>#{p.bookingId}</Link></TableCell>
                    <TableCell><Link component={RouterLink} to={`/admin/technicians/${p.technicianId}`}>{p.technicianName}</Link></TableCell>
                    <TableCell>{localized(p.serviceNameAr, p.serviceNameEn, i18n.language)}</TableCell>
                    <TableCell align="right">{formatMoney(p.totalAmount, p.currency ?? 'EGP')}</TableCell>
                    <TableCell align="right">{formatMoney(p.commissionAmount, p.currency ?? 'EGP')}</TableCell>
                    <TableCell align="right"><strong>{formatMoney(p.payoutAmount, p.currency ?? 'EGP')}</strong></TableCell>
                    <TableCell><DestinationSummary destination={p.destination} /></TableCell>
                    <TableCell><StatusChip kind="payment" value={p.paymentStatus} /></TableCell>
                    <TableCell>
                      <StatusChip kind="payout" value={p.status} />
                      {p.status === 'PENDING' && <Typography variant="caption" display="block" color="text.secondary">{t(`status.booking.${p.bookingStatus}`, { defaultValue: p.bookingStatus })}</Typography>}
                      {p.status === 'AVAILABLE' && p.availableAt && <Typography variant="caption" display="block" color="text.secondary">{t('payouts.availableAt')}: {formatDateTime(p.availableAt)}</Typography>}
                      {p.paidAt && (
                        <Typography variant="caption" display="block" color="text.secondary">
                          {formatDateTime(p.paidAt)} · {p.method ? `${t(`paymentMethod.${p.method}`)} · ` : ''}<span style={{ direction: 'ltr', unicodeBidi: 'isolate' }}>{p.bankTransferReference}</span>
                          {p.paidByAdminId != null && ` · ${t('payouts.paidBy', { id: p.paidByAdminId })}`}
                        </Typography>
                      )}
                    </TableCell>
                    <TableCell align="right">
                      {p.status !== 'PAID' ? (
                        <Tooltip title={p.status === 'AVAILABLE' ? '' : t('payouts.notAvailable')}>
                          <span>
                            <Button size="small" variant="outlined" disabled={p.status !== 'AVAILABLE' || p.paymentStatus !== 'PAID'} onClick={() => setSelected(p)}>
                              {t('payouts.markPaid')}
                            </Button>
                          </span>
                        </Tooltip>
                      ) : (
                        <Button size="small" onClick={() => setViewing(p)}>{t('common.details')}</Button>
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
      <MarkPaidDialog payout={selected} onClose={() => setSelected(null)} />
      <PayoutDetailDialog payout={viewing} onClose={() => setViewing(null)} />
    </Box>
  );
}

export default AdminPayoutsPage;
