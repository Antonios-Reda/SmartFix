import { Alert, Box, Divider, Link, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { bookingsApi, paymentsApi } from '@/api/endpoints';
import { newIdempotencyKey } from '@/api/client';
import type { BookingDetailDto, PaymentInstructionsDto, PaymentMethod, UserRole } from '@/api/types';
import { StatusChip } from '@/components/StatusChip';
import { FilePicker } from '@/components/FilePicker';
import { CooldownButton } from '@/components/CooldownButton';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { ProtectedImage } from '@/components/ProtectedImage';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatMoney, formatPercent } from '@/i18n/format';

const METHODS: PaymentMethod[] = ['CASH', 'BANK_TRANSFER', 'INSTAPAY'];

/** Platform account details for electronic methods, or an explicit "not configured" state. */
export function InstructionsBlock({ instructions, amount, currency }: { instructions: PaymentInstructionsDto; amount?: number; currency?: string }) {
  const { t } = useTranslation();
  if (!instructions.isConfigured) return <Alert severity="warning">{t('payments.notConfigured', { method: t(`paymentMethod.${instructions.method}`) })}</Alert>;
  const ltr = { margin: 0, direction: 'ltr' as const, textAlign: 'start' as const, unicodeBidi: 'isolate' as const };
  return (
    <Alert severity="info" icon={false}>
      <Typography variant="subtitle2">{t('payments.instructionsTitle')}</Typography>
      {instructions.method === 'BANK_TRANSFER' ? (
        <Box component="dl" sx={{ m: 0, display: 'grid', gridTemplateColumns: 'auto 1fr', columnGap: 2, rowGap: 0.5 }}>
          <dt>{t('payments.bankName')}</dt><dd style={{ margin: 0 }}>{instructions.bankName}</dd>
          {instructions.bankAccountName && <><dt>{t('payments.accountName')}</dt><dd style={{ margin: 0 }}>{instructions.bankAccountName}</dd></>}
          {instructions.bankAccountNumber && <><dt>{t('payments.accountNumber')}</dt><dd style={ltr}>{instructions.bankAccountNumber}</dd></>}
          {instructions.bankIban && <><dt>IBAN</dt><dd style={ltr}>{instructions.bankIban}</dd></>}
        </Box>
      ) : (
        <Box component="dl" sx={{ m: 0, display: 'grid', gridTemplateColumns: 'auto 1fr', columnGap: 2, rowGap: 0.5 }}>
          {instructions.instaPayHandle && <><dt>{t('payments.instaPayHandle')}</dt><dd style={ltr}>{instructions.instaPayHandle}</dd></>}
          {instructions.instaPayMobile && <><dt>{t('payments.instaPayMobile')}</dt><dd style={ltr}>{instructions.instaPayMobile}</dd></>}
          {instructions.instaPayAccountName && <><dt>{t('payments.accountName')}</dt><dd style={{ margin: 0 }}>{instructions.instaPayAccountName}</dd></>}
        </Box>
      )}
      {(instructions.method === 'BANK_TRANSFER' ? instructions.bankInstructions : instructions.instaPayInstructions) && (
        <Typography variant="body2" sx={{ mt: 1, whiteSpace: 'pre-line' }}>
          {instructions.method === 'BANK_TRANSFER' ? instructions.bankInstructions : instructions.instaPayInstructions}
        </Typography>
      )}
      {amount !== undefined && (
        <Typography variant="caption" sx={{ display: 'block', mt: 1 }}>
          {t('payments.transferExact', { amount: formatMoney(amount, currency ?? 'EGP') })}
        </Typography>
      )}
    </Alert>
  );
}

/**
 * Payment panel of a booking.
 *  - Customer: choose the method while the booking is accepted; for bank/InstaPay read the platform account and submit
 *    the transfer reference + receipt (→ awaiting verification by an administrator).
 *  - Technician: for cash, explicitly confirm the cash receipt on site (this is what records the commission debt);
 *    for electronic methods, see whether the platform verified the payment (work cannot start before that).
 * Status changes to PAID happen only on the server (technician cash receipt or admin verification).
 */
export function PaymentSection({ booking, role, onChanged }: { booking: BookingDetailDto; role: UserRole; onChanged: () => void }) {
  const { t } = useTranslation();
  const { enqueueSnackbar } = useSnackbar();
  const handleError = useApiErrorHandler();
  const payment = booking.payment;
  const [proof, setProof] = useState<File[]>([]);
  const [reference, setReference] = useState('');
  const [note, setNote] = useState('');
  const [proofKey, setProofKey] = useState(() => newIdempotencyKey());
  const [cashKey, setCashKey] = useState(() => newIdempotencyKey());
  const [cashDialog, setCashDialog] = useState(false);

  const selectMethod = useMutation({ mutationFn: (method: PaymentMethod) => bookingsApi.selectPaymentMethod(booking.id, method), onSuccess: onChanged, onError: handleError });
  const submitProof = useMutation({
    mutationFn: () => paymentsApi.submitProof(payment!.id, proof[0], note || null, reference.trim(), proofKey),
    onSuccess: () => {
      setProof([]);
      setReference('');
      setNote('');
      setProofKey(newIdempotencyKey());
      enqueueSnackbar(t('payments.proofSubmitted'), { variant: 'success' });
      onChanged();
    },
    onError: handleError,
  });
  const confirmCash = useMutation({
    mutationFn: () => bookingsApi.confirmCashReceived(booking.id, cashKey),
    onSuccess: () => {
      setCashKey(newIdempotencyKey());
      setCashDialog(false);
      enqueueSnackbar(t('payments.cashReceivedRecorded'), { variant: 'success' });
      onChanged();
    },
    onError: handleError,
  });

  if (!payment) return <Typography variant="body2" color="text.secondary">{t('payments.notCreated')}</Typography>;
  const isCustomer = role === 'Customer';
  const isTechnician = role === 'Technician';
  const currency = payment.currency ?? 'EGP';
  const electronic = payment.method !== 'CASH';
  const canChangeMethod = isCustomer && booking.status === 'ACCEPTED' && (payment.status === 'PENDING_PAYMENT' || payment.status === 'REJECTED');
  const proofAllowedStatuses = ['ACCEPTED', 'ON_THE_WAY', 'ARRIVED', 'IN_PROGRESS', 'COMPLETED', 'CLOSED'];
  const canUploadProof = isCustomer && electronic && proofAllowedStatuses.includes(booking.status) && payment.status !== 'PAID';
  const instructions = payment.instructions;
  const activeProofs = (payment.proofs ?? []).filter((p) => !p.isSuperseded);
  const breakdown = payment.breakdown;

  return (
    <Stack spacing={2}>
      <Stack direction="row" justifyContent="space-between" alignItems="center">
        <Typography variant="body1" fontWeight={700}>
          {formatMoney(payment.amount, currency)}
        </Typography>
        <StatusChip kind="payment" value={payment.status} />
      </Stack>

      {breakdown && (
        <Box component="dl" data-testid="payment-breakdown" sx={{ m: 0, display: 'grid', gridTemplateColumns: 'auto 1fr', columnGap: 2, rowGap: 0.25, fontSize: 14 }}>
          <dt>{t('payments.serviceTotal')}</dt><dd style={{ margin: 0 }}>{formatMoney(breakdown.serviceTotal, currency)}</dd>
          <dt>{t('payments.platformCommission', { rate: formatPercent(breakdown.commissionRate) })}</dt><dd style={{ margin: 0 }}>{formatMoney(breakdown.commissionAmount, currency)}</dd>
          <dt>{t('payments.technicianNet')}</dt><dd style={{ margin: 0 }}>{formatMoney(breakdown.technicianNet, currency)}</dd>
        </Box>
      )}

      {payment.status === 'REJECTED' && payment.rejectionReason && <Alert severity="error">{t('payments.rejectedReason', { reason: payment.rejectionReason })}</Alert>}
      {payment.status === 'PAID' && payment.method === 'CASH' && <Alert severity="success">{t('payments.cashReceivedAt', { when: formatDateTime(payment.cashReceivedAt) })}</Alert>}
      {payment.status === 'PAID' && electronic && <Alert severity="success">{t('payments.verifiedAt', { when: formatDateTime(payment.verifiedAt) })}</Alert>}

      {canChangeMethod ? (
        <TextField select label={t('payments.method')} value={payment.method} onChange={(e) => selectMethod.mutate(e.target.value as PaymentMethod)} disabled={selectMethod.isPending}>
          {METHODS.map((m) => (
            <MenuItem key={m} value={m}>
              {t(`paymentMethod.${m}`)}
            </MenuItem>
          ))}
        </TextField>
      ) : (
        <Typography variant="body2">
          {t('payments.method')}: <strong>{t(`paymentMethod.${payment.method}`)}</strong>
        </Typography>
      )}

      <Typography variant="caption" color="text.secondary">
        {t(`payments.flow.${payment.method}`)}
      </Typography>

      {instructions && electronic && payment.status !== 'PAID' && isCustomer && <InstructionsBlock instructions={instructions} amount={payment.amount} currency={currency} />}

      {payment.method === 'CASH' && payment.status === 'PENDING_PAYMENT' && isCustomer && <Alert severity="info">{t('payments.cashHint')}</Alert>}
      {electronic && payment.status === 'PENDING_PAYMENT' && isTechnician && <Alert severity="info">{t('payments.waitingForCustomerTransfer')}</Alert>}
      {electronic && payment.status === 'AWAITING_VERIFICATION' && <Alert severity="info">{isCustomer ? t('payments.proofUnderReview') : t('payments.awaitingPlatformVerification')}</Alert>}

      {activeProofs.length > 0 && (
        <Box>
          <Typography variant="subtitle2" sx={{ mb: 1 }}>
            {t('payments.submittedProof')}
          </Typography>
          <Stack spacing={1}>
            {activeProofs.map((p) => (
              <Stack key={p.id} direction="row" spacing={2} alignItems="center">
                {role === 'Technician' ? null : p.fileName?.toLowerCase().endsWith('.pdf') ? (
                  <Link href={p.url ?? '#'} target="_blank" rel="noopener">
                    {p.fileName}
                  </Link>
                ) : (
                  <ProtectedImage url={p.url} alt={t('payments.proof')} height={80} width={120} />
                )}
                <Box>
                  <Typography variant="caption" color="text.secondary" display="block">
                    {formatDateTime(p.submittedAt)}
                  </Typography>
                  {p.transferReference && <Typography variant="caption" display="block">{t('payments.reference')}: <span style={{ direction: 'ltr', unicodeBidi: 'isolate' }}>{p.transferReference}</span></Typography>}
                  {p.note && <Typography variant="caption" display="block">{p.note}</Typography>}
                </Box>
              </Stack>
            ))}
          </Stack>
        </Box>
      )}

      {canUploadProof && (
        <>
          <Divider />
          <Typography variant="subtitle2">{payment.status === 'AWAITING_VERIFICATION' ? t('payments.replaceProof') : t('payments.uploadProof')}</Typography>
          <FilePicker label={t('payments.chooseProof')} files={proof} onChange={setProof} accept="image/jpeg,image/png,image/webp,application/pdf" maxFiles={1} maxSizeMb={10} />
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
            <TextField label={t('payments.reference')} value={reference} onChange={(e) => setReference(e.target.value)} inputProps={{ maxLength: 100 }} required helperText={t('payments.referenceHelp')} />
            <TextField label={t('common.note')} value={note} onChange={(e) => setNote(e.target.value)} inputProps={{ maxLength: 500 }} />
          </Stack>
          <CooldownButton variant="contained" disabled={proof.length === 0 || reference.trim().length === 0} onAction={() => submitProof.mutateAsync().catch(() => undefined)} sx={{ alignSelf: 'flex-start' }}>
            {t('payments.submitProof')}
          </CooldownButton>
        </>
      )}

      {isTechnician && payment.method === 'CASH' && payment.status === 'PENDING_PAYMENT' && (
        <>
          <Divider />
          {booking.canConfirmCashReceived ? (
            <>
              <Alert severity="info">{t('payments.cashReceiptHint', { amount: formatMoney(payment.amount, currency), commission: formatMoney(breakdown?.commissionAmount ?? 0, currency) })}</Alert>
              <CooldownButton variant="contained" onAction={() => setCashDialog(true)} cooldownMs={0} sx={{ alignSelf: 'flex-start' }}>
                {t('payments.confirmCashReceived')}
              </CooldownButton>
              <ConfirmDialog
                open={cashDialog}
                title={t('payments.confirmCashReceived')}
                description={t('payments.confirmCashReceivedDescription', { amount: formatMoney(payment.amount, currency), commission: formatMoney(breakdown?.commissionAmount ?? 0, currency) })}
                confirmLabel={t('payments.confirmCashReceivedAction')}
                onClose={() => setCashDialog(false)}
                onConfirm={() => confirmCash.mutateAsync().catch(() => undefined)}
              />
            </>
          ) : (
            <Alert severity="info">{t('payments.cashReceiptLater')}</Alert>
          )}
        </>
      )}

      {isTechnician && booking.nextStepBlockedCode && payment.status !== 'PAID' && <Alert severity="warning">{t(`payments.blocked.${booking.nextStepBlockedCode}`)}</Alert>}
    </Stack>
  );
}
