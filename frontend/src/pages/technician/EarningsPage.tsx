import { Alert, Box, Button, Card, CardContent, Grid2 as Grid, Link, MenuItem, Stack, Tab, Table, TableBody, TableCell, TableHead, TableRow, Tabs, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink, useSearchParams } from 'react-router-dom';
import { useSnackbar } from 'notistack';
import { paymentsApi } from '@/api/endpoints';
import { newIdempotencyKey } from '@/api/client';
import type { CommissionAccountDto, PaymentMethod } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { FilePicker } from '@/components/FilePicker';
import { CooldownButton } from '@/components/CooldownButton';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { StatCard } from '@/pages/shared/StatCard';
import { InstructionsBlock } from '@/pages/shared/booking/PaymentSection';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatMoney, formatNumber, formatPercent, localized } from '@/i18n/format';
import { DestinationSummary } from '@/pages/admin/PayoutDestinationPanel';

/**
 * Technician money page with two independent ledgers:
 *  - platform payouts for electronic bookings (held → available → paid, all driven by the server);
 *  - commission owed for cash bookings, with the settlement workflow (declare transfer → admin verifies).
 */
export function EarningsPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const tab = params.get('tab') === 'commission' ? 'commission' : 'payouts';
  return (
    <Box>
      <PageHeader title={t('nav.earnings')} subtitle={t('earnings.subtitle')} />
      <Tabs value={tab} onChange={(_, v: string) => setParams({ tab: v })} sx={{ mb: 2 }}>
        <Tab value="payouts" label={t('earnings.tabPayouts')} />
        <Tab value="commission" label={t('earnings.tabCommission')} />
      </Tabs>
      {tab === 'payouts' ? <PayoutsTab /> : <CommissionTab />}
    </Box>
  );
}

function PayoutsTab() {
  const { t, i18n } = useTranslation();
  const query = useQuery({ queryKey: ['technician', 'payouts'], queryFn: paymentsApi.myPayouts });
  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const { summary, items = [] } = query.data;
  const currency = summary.currency ?? 'EGP';
  return (
    <>
      <Grid container spacing={2} sx={{ mb: 3 }}>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.totalPayout')} value={formatMoney(summary.totalPayout, currency)} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.heldPayout')} value={formatMoney(summary.heldPayout, currency)} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.availablePayout')} value={formatMoney(summary.availablePayout, currency)} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.paidPayout')} value={formatMoney(summary.paidPayout, currency)} /></Grid>
      </Grid>
      <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
        {t('earnings.note', { count: summary.count })}
      </Typography>
      {(items ?? []).some((p) => p.status !== 'PAID' && p.destination?.state === 'MISSING') && (
        <Alert severity="warning" sx={{ mb: 2 }} action={<Button component={RouterLink} to="/technician/profile" size="small" color="inherit">{t('payoutDetails.add')}</Button>}>
          {t('payoutDetails.notConfiguredHint')}
        </Alert>
      )}
      <Card>
        {(items ?? []).length === 0 ? (
          <EmptyState title={t('earnings.empty')} />
        ) : (
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('bookings.booking')}</TableCell>
                <TableCell>{t('bookings.service')}</TableCell>
                <TableCell align="right">{t('bookings.total')}</TableCell>
                <TableCell align="right">{t('earnings.commission')}</TableCell>
                <TableCell align="right">{t('earnings.payout')}</TableCell>
                <TableCell>{t('payments.status')}</TableCell>
                <TableCell>{t('earnings.payoutStatus')}</TableCell>
                <TableCell>{t('payoutDetails.destination')}</TableCell>
                <TableCell>{t('earnings.paidAt')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {(items ?? []).map((p) => (
                <TableRow key={p.id} hover>
                  <TableCell>
                    <Link component={RouterLink} to={`/technician/bookings/${p.bookingId}`}>#{formatNumber(p.bookingId)}</Link>
                  </TableCell>
                  <TableCell>{localized(p.serviceNameAr, p.serviceNameEn, i18n.language)}</TableCell>
                  <TableCell align="right">{formatMoney(p.totalAmount, p.currency ?? currency)}</TableCell>
                  <TableCell align="right">{formatMoney(p.commissionAmount, p.currency ?? currency)}</TableCell>
                  <TableCell align="right"><strong>{formatMoney(p.payoutAmount, p.currency ?? currency)}</strong></TableCell>
                  <TableCell><StatusChip kind="payment" value={p.paymentStatus} /></TableCell>
                  <TableCell>
                    <StatusChip kind="payout" value={p.status} />
                    {p.status === 'AVAILABLE' && p.availableAt && (
                      <Typography variant="caption" display="block" color="text.secondary">{t('payouts.availableAt')}: {formatDateTime(p.availableAt)}</Typography>
                    )}
                  </TableCell>
                  <TableCell><DestinationSummary destination={p.destination} /></TableCell>
                  <TableCell>
                    {p.paidAt ? formatDateTime(p.paidAt) : '—'}
                    {p.bankTransferReference && (
                      <Typography variant="caption" display="block" color="text.secondary">
                        {p.method ? `${t(`paymentMethod.${p.method}`)} · ` : ''}{t('earnings.reference')}: <span style={{ direction: 'ltr', unicodeBidi: 'isolate' }}>{p.bankTransferReference}</span>
                      </Typography>
                    )}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Card>
    </>
  );
}

function CommissionTab() {
  const query = useQuery({ queryKey: ['technician', 'commission'], queryFn: paymentsApi.myCommission });
  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  return <CommissionAccount account={query.data} />;
}

export function CommissionAccount({ account, readOnly = false }: { account: CommissionAccountDto; readOnly?: boolean }) {
  const { t, i18n } = useTranslation();
  const currency = account.currency ?? 'EGP';
  const debts = account.debts ?? [];
  const settlements = account.settlements ?? [];
  const accounts = (account.platformAccounts ?? []).filter((a) => a.method !== 'CASH');
  const bookingLink = readOnly ? (id: number) => `/admin/bookings/${id}` : (id: number) => `/technician/bookings/${id}`;
  return (
    <Stack spacing={3}>
      {account.isBlockedFromNewJobs ? (
        <Alert severity="warning">{t('earnings.blockedBanner', { amount: formatMoney(account.outstandingAmount, currency) })}</Alert>
      ) : (
        <Alert severity="success">{t('earnings.clearBanner')}</Alert>
      )}
      <Grid container spacing={2}>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.totalCommission')} value={formatMoney(account.totalCommission, currency)} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.settledAmount')} value={formatMoney(account.settledAmount, currency)} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.outstanding')} value={formatMoney(account.outstandingAmount, currency)} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('earnings.pendingVerification')} value={formatMoney(account.pendingVerificationAmount, currency)} /></Grid>
      </Grid>

      {!readOnly && account.outstandingAmount > 0 && <SettlementForm account={account} accounts={accounts} />}

      <Card>
        <CardContent>
          <Typography variant="h6" sx={{ mb: 1 }}>{t('earnings.debtsTitle')}</Typography>
        </CardContent>
        {debts.length === 0 ? (
          <EmptyState title={t('earnings.noDebts')} />
        ) : (
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('bookings.booking')}</TableCell>
                <TableCell>{t('bookings.service')}</TableCell>
                <TableCell align="right">{t('earnings.bookingTotal')}</TableCell>
                <TableCell align="right">{t('earnings.commission')}</TableCell>
                <TableCell align="right">{t('earnings.settledAmount')}</TableCell>
                <TableCell align="right">{t('earnings.remaining')}</TableCell>
                <TableCell>{t('common.status')}</TableCell>
                <TableCell>{t('common.createdAt')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {debts.map((d) => (
                <TableRow key={d.id} hover>
                  <TableCell><Link component={RouterLink} to={bookingLink(d.bookingId)}>#{formatNumber(d.bookingId)}</Link></TableCell>
                  <TableCell>{localized(d.serviceNameAr, d.serviceNameEn, i18n.language)}</TableCell>
                  <TableCell align="right">{formatMoney(d.bookingTotal, d.currency ?? currency)}</TableCell>
                  <TableCell align="right">{formatMoney(d.amount, d.currency ?? currency)} <Typography component="span" variant="caption" color="text.secondary">({formatPercent(d.commissionRate)})</Typography></TableCell>
                  <TableCell align="right">{formatMoney(d.settledAmount, d.currency ?? currency)}</TableCell>
                  <TableCell align="right"><strong>{formatMoney(d.remainingAmount, d.currency ?? currency)}</strong></TableCell>
                  <TableCell><StatusChip kind="debt" value={d.status} /></TableCell>
                  <TableCell>{formatDateTime(d.createdAt)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Card>

      <Card>
        <CardContent>
          <Typography variant="h6" sx={{ mb: 1 }}>{t('earnings.settlementsTitle')}</Typography>
        </CardContent>
        {settlements.length === 0 ? (
          <EmptyState title={t('earnings.noSettlements')} />
        ) : (
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('common.date')}</TableCell>
                <TableCell>{t('payments.method')}</TableCell>
                <TableCell>{t('payments.reference')}</TableCell>
                <TableCell align="right">{t('earnings.declared')}</TableCell>
                <TableCell align="right">{t('earnings.verified')}</TableCell>
                <TableCell>{t('common.status')}</TableCell>
                <TableCell>{t('common.note')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {settlements.map((s) => (
                <TableRow key={s.id} hover>
                  <TableCell>{formatDateTime(s.submittedAt)}</TableCell>
                  <TableCell>{t(`paymentMethod.${s.method}`)}</TableCell>
                  <TableCell>
                    <span style={{ direction: 'ltr', unicodeBidi: 'isolate' }}>{s.transferReference}</span>
                    {s.receiptUrl && (
                      <Typography variant="caption" display="block">
                        <Link href={s.receiptUrl} target="_blank" rel="noopener">{t('admin.receipt')}</Link>
                      </Typography>
                    )}
                  </TableCell>
                  <TableCell align="right">{formatMoney(s.declaredAmount, s.currency ?? currency)}</TableCell>
                  <TableCell align="right">{s.verifiedAmount != null ? formatMoney(s.verifiedAmount, s.currency ?? currency) : '—'}</TableCell>
                  <TableCell>
                    <StatusChip kind="settlement" value={s.status} />
                    {s.status === 'REJECTED' && s.rejectionReason && <Typography variant="caption" display="block" color="error">{s.rejectionReason}</Typography>}
                    {(s.allocations ?? []).length > 0 && (
                      <Typography variant="caption" display="block" color="text.secondary">
                        {t('earnings.allocations')}: {(s.allocations ?? []).map((a) => `#${a.bookingId} ${formatMoney(a.amount, currency)}`).join(' · ')}
                      </Typography>
                    )}
                  </TableCell>
                  <TableCell>{s.note ?? '—'}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Card>
    </Stack>
  );
}

function SettlementForm({ account, accounts }: { account: CommissionAccountDto; accounts: NonNullable<CommissionAccountDto['platformAccounts']> }) {
  const { t } = useTranslation();
  const { enqueueSnackbar } = useSnackbar();
  const handleError = useApiErrorHandler();
  const queryClient = useQueryClient();
  const currency = account.currency ?? 'EGP';
  const max = Math.max(0, Math.round((account.outstandingAmount - account.pendingVerificationAmount) * 100) / 100);
  const configured = accounts.filter((a) => a.isConfigured);
  const [method, setMethod] = useState<PaymentMethod>(configured[0]?.method ?? 'BANK_TRANSFER');
  const [amount, setAmount] = useState(max > 0 ? String(max) : '');
  const [reference, setReference] = useState('');
  const [note, setNote] = useState('');
  const [receipt, setReceipt] = useState<File[]>([]);
  const [confirm, setConfirm] = useState(false);
  const [key, setKey] = useState(() => newIdempotencyKey());
  const parsed = Number(amount);
  const amountValid = Number.isFinite(parsed) && parsed > 0 && parsed <= max;
  const referenceValid = reference.trim().length >= 4 && reference.trim().length <= 100;
  const submit = useMutation({
    mutationFn: () => paymentsApi.submitSettlement({ amount: parsed, method, transferReference: reference.trim(), note: note || null }, receipt[0] ?? null, key),
    onSuccess: () => {
      setKey(newIdempotencyKey());
      setReference('');
      setNote('');
      setReceipt([]);
      setConfirm(false);
      enqueueSnackbar(t('earnings.submitted'), { variant: 'success' });
      void queryClient.invalidateQueries({ queryKey: ['technician', 'commission'] });
    },
    onError: handleError,
  });
  const selected = accounts.find((a) => a.method === method);
  return (
    <Card>
      <CardContent>
        <Typography variant="h6">{t('earnings.howToSettle')}</Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>{t('earnings.settleHint')}</Typography>
        {configured.length === 0 ? (
          <Alert severity="warning">{t('payments.notConfigured', { method: t('paymentMethod.BANK_TRANSFER') })}</Alert>
        ) : (
          <Stack spacing={2}>
            <TextField select label={t('payments.method')} value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)} sx={{ maxWidth: 320 }}>
              {accounts.map((a) => (
                <MenuItem key={a.method} value={a.method} disabled={!a.isConfigured}>
                  {t(`paymentMethod.${a.method}`)}{a.isConfigured ? '' : ` — ${t('settings.notConfigured')}`}
                </MenuItem>
              ))}
            </TextField>
            {selected && <InstructionsBlock instructions={selected} />}
            <Typography variant="subtitle2">{t('earnings.submitSettlement')}</Typography>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
              <TextField
                label={t('earnings.amount')}
                type="number"
                value={amount}
                onChange={(e) => setAmount(e.target.value)}
                inputProps={{ min: 0.01, max, step: 0.01, inputMode: 'decimal' }}
                error={amount !== '' && !amountValid}
                helperText={t('earnings.maxAmount', { amount: formatMoney(max, currency) })}
                required
              />
              <TextField label={t('payments.reference')} value={reference} onChange={(e) => setReference(e.target.value)} inputProps={{ maxLength: 100 }} required error={reference !== '' && !referenceValid} helperText={t('payments.referenceHelp')} />
            </Stack>
            <TextField label={t('common.note')} value={note} onChange={(e) => setNote(e.target.value)} inputProps={{ maxLength: 500 }} />
            <FilePicker label={t('earnings.receipt')} files={receipt} onChange={setReceipt} accept="image/jpeg,image/png,image/webp,application/pdf" maxFiles={1} maxSizeMb={10} />
            <CooldownButton variant="contained" cooldownMs={0} disabled={!amountValid || !referenceValid || !selected?.isConfigured} onAction={() => setConfirm(true)} sx={{ alignSelf: 'flex-start' }}>
              {t('earnings.submit')}
            </CooldownButton>
            <ConfirmDialog
              open={confirm}
              title={t('earnings.confirmSubmitTitle')}
              description={t('earnings.confirmSubmitDescription', { amount: formatMoney(parsed, currency), method: t(`paymentMethod.${method}`), reference: reference.trim() })}
              confirmLabel={t('earnings.submit')}
              onClose={() => setConfirm(false)}
              onConfirm={() => submit.mutateAsync().catch(() => undefined)}
            />
          </Stack>
        )}
      </CardContent>
    </Card>
  );
}

export default EarningsPage;
