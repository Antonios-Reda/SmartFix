import { zodResolver } from '@hookform/resolvers/zod';
import AccountBalanceOutlinedIcon from '@mui/icons-material/AccountBalanceOutlined';
import PhoneIphoneOutlinedIcon from '@mui/icons-material/PhoneIphoneOutlined';
import { Alert, Box, Button, Card, CardContent, CardHeader, Chip, Divider, FormControl, FormControlLabel, FormLabel, Grid2 as Grid, Radio, RadioGroup, Stack, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { z } from 'zod';
import { techniciansApi } from '@/api/endpoints';
import type { PaymentMethod, TechnicianPayoutDetailsDto } from '@/api/types';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { CooldownButton } from '@/components/CooldownButton';
import { ErrorState } from '@/components/ErrorState';
import { LoadingState } from '@/components/LoadingState';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime } from '@/i18n/format';
import { useApplyApiErrors, useFieldMessage } from '@/pages/public/useFormErrors';

export const PAYOUT_DETAILS_QUERY_KEY = ['technician', 'payout-details'] as const;

type PayoutMethod = Extract<PaymentMethod, 'BANK_TRANSFER' | 'INSTAPAY'>;

const optional = z.string().trim().max(200, 'TOO_LONG');

/**
 * Mirrors the backend rules so the user gets immediate feedback; the backend remains the source of truth and its
 * field codes are applied to the same fields (useApplyApiErrors).
 */
const schema = z
  .object({
    preferredMethod: z.enum(['BANK_TRANSFER', 'INSTAPAY']),
    instaPayIdentifier: optional,
    instaPayMobile: optional,
    instaPayHolderName: optional,
    bankName: optional,
    bankBeneficiaryName: optional,
    bankAccountNumber: optional,
    bankIban: optional,
  })
  .superRefine((v, ctx) => {
    const usesInstaPay = v.preferredMethod === 'INSTAPAY' || Boolean(v.instaPayIdentifier || v.instaPayMobile || v.instaPayHolderName);
    const usesBank = v.preferredMethod === 'BANK_TRANSFER' || Boolean(v.bankName || v.bankBeneficiaryName || v.bankAccountNumber || v.bankIban);
    const issue = (path: keyof typeof v, message: string) => ctx.addIssue({ code: z.ZodIssueCode.custom, path: [path], message });
    if (usesInstaPay) {
      if (!v.instaPayIdentifier) issue('instaPayIdentifier', 'REQUIRED');
      else if (!isValidInstaPayIdentifier(v.instaPayIdentifier)) issue('instaPayIdentifier', 'INVALID_INSTAPAY_IDENTIFIER');
      if (v.instaPayMobile && !isValidMobile(v.instaPayMobile)) issue('instaPayMobile', 'INVALID_PHONE');
      if (!v.instaPayHolderName) issue('instaPayHolderName', 'REQUIRED');
      else if (v.instaPayHolderName.length < 3 || v.instaPayHolderName.length > 120) issue('instaPayHolderName', 'INVALID_LENGTH');
    }
    if (usesBank) {
      if (!v.bankName) issue('bankName', 'REQUIRED');
      else if (v.bankName.length < 2 || v.bankName.length > 100) issue('bankName', 'INVALID_LENGTH');
      if (!v.bankBeneficiaryName) issue('bankBeneficiaryName', 'REQUIRED');
      else if (v.bankBeneficiaryName.length < 3 || v.bankBeneficiaryName.length > 120) issue('bankBeneficiaryName', 'INVALID_LENGTH');
      if (!v.bankAccountNumber) issue('bankAccountNumber', 'REQUIRED');
      else if (!isValidAccountNumber(v.bankAccountNumber)) issue('bankAccountNumber', 'INVALID_ACCOUNT_NUMBER');
      if (v.bankIban && !isValidIban(v.bankIban)) issue('bankIban', 'INVALID_IBAN');
    }
  });
type FormValues = z.infer<typeof schema>;

const strip = (v: string) => v.replace(/[\s-]/g, '');
export function isValidMobile(v: string): boolean {
  const s = strip(v);
  return /^(?:\+20|0020|20)?0?1[0125][0-9]{8}$/.test(s) || /^\+?[0-9]{8,15}$/.test(s);
}
export function isValidInstaPayIdentifier(v: string): boolean {
  const s = v.trim();
  if (s.length > 100) return false;
  if (s.includes('@')) return /^[A-Za-z0-9][A-Za-z0-9._-]{1,63}@[A-Za-z][A-Za-z0-9]{1,30}$/.test(s);
  const digits = strip(s);
  return isValidMobile(digits) || /^[0-9]{8,34}$/.test(digits);
}
export function isValidAccountNumber(v: string): boolean {
  return /^[0-9]{6,34}$/.test(strip(v));
}
/** ISO 13616 mod-97 check; Egyptian IBANs are EG + 27 digits. */
export function isValidIban(v: string): boolean {
  const iban = strip(v).toUpperCase();
  if (!/^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$/.test(iban)) return false;
  if (iban.startsWith('EG') && iban.length !== 29) return false;
  const rearranged = iban.slice(4) + iban.slice(0, 4);
  let remainder = 0;
  for (const ch of rearranged) {
    const piece = ch >= 'A' ? ch.charCodeAt(0) - 55 : Number(ch);
    remainder = piece >= 10 ? (remainder * 100 + piece) % 97 : (remainder * 10 + piece) % 97;
  }
  return remainder === 1;
}

function toFormValues(d: TechnicianPayoutDetailsDto | undefined): FormValues {
  return {
    preferredMethod: (d?.preferredMethod as PayoutMethod | undefined) ?? 'INSTAPAY',
    instaPayIdentifier: d?.instaPay?.identifier ?? '',
    instaPayMobile: d?.instaPay?.mobile ?? '',
    instaPayHolderName: d?.instaPay?.holderName ?? '',
    bankName: d?.bank?.bankName ?? '',
    bankBeneficiaryName: d?.bank?.beneficiaryName ?? '',
    bankAccountNumber: d?.bank?.accountNumber ?? '',
    bankIban: d?.bank?.iban ?? '',
  };
}

function MethodChip({ configured, preferred }: { configured: boolean; preferred: boolean }) {
  const { t } = useTranslation();
  return (
    <Stack direction="row" spacing={1}>
      <Chip size="small" variant="outlined" color={configured ? 'success' : 'default'} label={configured ? t('payoutDetails.configured') : t('payoutDetails.notSet')} />
      {preferred && <Chip size="small" color="primary" label={t('payoutDetails.preferred')} />}
    </Stack>
  );
}

/** Read-only summary of the saved accounts (full values: this is the owner's own data). */
function Summary({ details, onEdit }: { details: TechnicianPayoutDetailsDto; onEdit: () => void }) {
  const { t } = useTranslation();
  const row = (label: string, value?: string | null) =>
    value ? (
      <Stack direction="row" justifyContent="space-between" spacing={2}>
        <Typography variant="body2" color="text.secondary">{label}</Typography>
        <Typography variant="body2" fontWeight={600} sx={{ direction: 'ltr', unicodeBidi: 'isolate', textAlign: 'end' }}>{value}</Typography>
      </Stack>
    ) : null;
  return (
    <Stack spacing={2}>
      {details.decryptionFailed && <Alert severity="warning">{t('payoutDetails.decryptionFailed')}</Alert>}
      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 6 }}>
          <Box sx={{ p: 2, borderRadius: 1, border: 1, borderColor: 'divider', height: '100%' }}>
            <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
              <Stack direction="row" spacing={1} alignItems="center">
                <PhoneIphoneOutlinedIcon fontSize="small" color="action" />
                <Typography variant="subtitle2">{t('payoutDetails.instaPay')}</Typography>
              </Stack>
              <MethodChip configured={Boolean(details.instaPay)} preferred={details.preferredMethod === 'INSTAPAY'} />
            </Stack>
            {details.instaPay ? (
              <Stack spacing={0.5}>
                {row(t('payoutDetails.instaPayIdentifier'), details.instaPay.identifier ?? details.instaPay.identifierMasked)}
                {row(t('payoutDetails.instaPayMobile'), details.instaPay.mobile ?? details.instaPay.mobileMasked)}
                {row(t('payoutDetails.holderName'), details.instaPay.holderName)}
              </Stack>
            ) : (
              <Typography variant="body2" color="text.secondary">{t('payoutDetails.notSet')}</Typography>
            )}
          </Box>
        </Grid>
        <Grid size={{ xs: 12, sm: 6 }}>
          <Box sx={{ p: 2, borderRadius: 1, border: 1, borderColor: 'divider', height: '100%' }}>
            <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
              <Stack direction="row" spacing={1} alignItems="center">
                <AccountBalanceOutlinedIcon fontSize="small" color="action" />
                <Typography variant="subtitle2">{t('payoutDetails.bank')}</Typography>
              </Stack>
              <MethodChip configured={Boolean(details.bank)} preferred={details.preferredMethod === 'BANK_TRANSFER'} />
            </Stack>
            {details.bank ? (
              <Stack spacing={0.5}>
                {row(t('payoutDetails.bankName'), details.bank.bankName)}
                {row(t('payoutDetails.beneficiaryName'), details.bank.beneficiaryName)}
                {row(t('payoutDetails.accountNumber'), details.bank.accountNumber ?? details.bank.accountNumberMasked)}
                {row(t('payoutDetails.iban'), details.bank.iban ?? details.bank.ibanMasked)}
              </Stack>
            ) : (
              <Typography variant="body2" color="text.secondary">{t('payoutDetails.notSet')}</Typography>
            )}
          </Box>
        </Grid>
      </Grid>
      <Stack direction="row" spacing={2} alignItems="center" justifyContent="space-between" useFlexGap flexWrap="wrap">
        <Typography variant="caption" color="text.secondary">
          {details.updatedAt ? t('payoutDetails.updatedAt', { date: formatDateTime(details.updatedAt) }) : ''}
        </Typography>
        <Button variant="outlined" onClick={onEdit}>{t('payoutDetails.edit')}</Button>
      </Stack>
    </Stack>
  );
}

function EditForm({ details, onDone }: { details: TechnicianPayoutDetailsDto | undefined; onDone: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const { enqueueSnackbar } = useSnackbar();
  const handleError = useApiErrorHandler();
  const message = useFieldMessage();
  const [confirmOpen, setConfirmOpen] = useState(false);
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: toFormValues(details) });
  const applyApiErrors = useApplyApiErrors(form.setError);
  const fieldError = (name: keyof FormValues) => message(form.formState.errors[name]?.message as string | undefined);
  const preferred = form.watch('preferredMethod');

  const save = useMutation({
    mutationFn: (values: FormValues) =>
      techniciansApi.updatePayoutDetails({
        preferredMethod: values.preferredMethod,
        instaPayIdentifier: values.instaPayIdentifier || null,
        instaPayMobile: values.instaPayMobile || null,
        instaPayHolderName: values.instaPayHolderName || null,
        bankName: values.bankName || null,
        bankBeneficiaryName: values.bankBeneficiaryName || null,
        bankAccountNumber: values.bankAccountNumber || null,
        bankIban: values.bankIban || null,
      }),
    onSuccess: (data) => {
      queryClient.setQueryData(PAYOUT_DETAILS_QUERY_KEY, data);
      enqueueSnackbar(t('payoutDetails.saved'), { variant: 'success' });
      onDone();
    },
    onError: (e) => {
      if (!applyApiErrors(e)) handleError(e);
    },
  });

  // Changing an already configured account is sensitive: confirm before replacing it. First-time setup saves directly.
  const submit = form.handleSubmit(() => {
    if (details?.configured) setConfirmOpen(true);
    else save.mutate(form.getValues());
  });

  const text = (name: keyof FormValues, label: string, extra?: { hint?: string; ltr?: boolean }) => (
    <TextField
      label={label}
      {...form.register(name)}
      error={Boolean(fieldError(name))}
      helperText={fieldError(name) ?? extra?.hint}
      inputProps={extra?.ltr ? { dir: 'ltr', autoComplete: 'off' } : { autoComplete: 'off' }}
      fullWidth
    />
  );

  return (
    <Stack component="form" spacing={2.5} onSubmit={submit} noValidate>
      <FormControl>
        <FormLabel id="preferred-method-label">{t('payoutDetails.preferredMethod')}</FormLabel>
        <RadioGroup row aria-labelledby="preferred-method-label" value={preferred} onChange={(e) => form.setValue('preferredMethod', e.target.value as PayoutMethod, { shouldDirty: true, shouldValidate: form.formState.isSubmitted })}>
          <FormControlLabel value="INSTAPAY" control={<Radio />} label={t('payoutDetails.instaPay')} />
          <FormControlLabel value="BANK_TRANSFER" control={<Radio />} label={t('payoutDetails.bank')} />
        </RadioGroup>
        <Typography variant="caption" color="text.secondary">{t('payoutDetails.preferredHint')}</Typography>
      </FormControl>

      <Box sx={{ p: 2, borderRadius: 1, border: 1, borderColor: preferred === 'INSTAPAY' ? 'primary.main' : 'divider' }}>
        <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 1.5 }}>
          <PhoneIphoneOutlinedIcon fontSize="small" color="action" />
          <Typography variant="subtitle2">{t('payoutDetails.instaPay')}</Typography>
          {preferred === 'INSTAPAY' && <Chip size="small" color="primary" label={t('payoutDetails.preferred')} />}
        </Stack>
        <Stack spacing={2}>
          {text('instaPayIdentifier', t('payoutDetails.instaPayIdentifier'), { hint: t('payoutDetails.instaPayIdentifierHint'), ltr: true })}
          {text('instaPayMobile', t('payoutDetails.instaPayMobile'), { ltr: true })}
          {text('instaPayHolderName', t('payoutDetails.holderName'))}
          {preferred !== 'INSTAPAY' && <Typography variant="caption" color="text.secondary">{t('payoutDetails.groupOptional')}</Typography>}
        </Stack>
      </Box>

      <Box sx={{ p: 2, borderRadius: 1, border: 1, borderColor: preferred === 'BANK_TRANSFER' ? 'primary.main' : 'divider' }}>
        <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 1.5 }}>
          <AccountBalanceOutlinedIcon fontSize="small" color="action" />
          <Typography variant="subtitle2">{t('payoutDetails.bank')}</Typography>
          {preferred === 'BANK_TRANSFER' && <Chip size="small" color="primary" label={t('payoutDetails.preferred')} />}
        </Stack>
        <Stack spacing={2}>
          {text('bankName', t('payoutDetails.bankName'))}
          {text('bankBeneficiaryName', t('payoutDetails.beneficiaryName'))}
          {text('bankAccountNumber', t('payoutDetails.accountNumber'), { ltr: true })}
          {text('bankIban', t('payoutDetails.iban'), { hint: t('payoutDetails.ibanHint'), ltr: true })}
          {preferred !== 'BANK_TRANSFER' && <Typography variant="caption" color="text.secondary">{t('payoutDetails.groupOptional')}</Typography>}
        </Stack>
      </Box>

      <Typography variant="caption" color="text.secondary">{t('payoutDetails.privacy')}</Typography>
      <Stack direction="row" spacing={1}>
        <CooldownButton type="submit" variant="contained" disabled={save.isPending} onAction={async () => submit()}>
          {t('payoutDetails.save')}
        </CooldownButton>
        {details?.configured && <Button onClick={onDone} disabled={save.isPending}>{t('payoutDetails.cancel')}</Button>}
      </Stack>
      <ConfirmDialog
        open={confirmOpen}
        title={t('payoutDetails.confirmTitle')}
        description={t('payoutDetails.confirmDescription')}
        confirmLabel={t('payoutDetails.save')}
        reasonRequired={false}
        onClose={() => setConfirmOpen(false)}
        onConfirm={async () => {
          setConfirmOpen(false);
          await save.mutateAsync(form.getValues()).catch(() => undefined);
        }}
      />
    </Stack>
  );
}

/** "Payout Account Details" card on the technician profile page (EN) / "بيانات استلام المستحقات" (AR). */
export function PayoutDetailsCard() {
  const { t } = useTranslation();
  const details = useQuery({ queryKey: PAYOUT_DETAILS_QUERY_KEY, queryFn: techniciansApi.payoutDetails });
  const [editing, setEditing] = useState(false);
  useEffect(() => {
    if (details.data && !details.data.configured) setEditing(false);
  }, [details.data]);
  return (
    <Card>
      <CardHeader title={t('payoutDetails.title')} subheader={t('payoutDetails.subtitle')} />
      <CardContent>
        {details.isLoading && <LoadingState minHeight={120} />}
        {details.isError && <ErrorState error={details.error} onRetry={() => details.refetch()} />}
        {details.data && !details.data.configured && !editing && (
          <Stack spacing={2} alignItems="flex-start">
            <Alert severity="warning" sx={{ width: '100%' }}>
              <Typography variant="subtitle2">{t('payoutDetails.notConfigured')}</Typography>
              <Typography variant="body2">{t('payoutDetails.notConfiguredHint')}</Typography>
            </Alert>
            <Button variant="contained" onClick={() => setEditing(true)}>{t('payoutDetails.add')}</Button>
          </Stack>
        )}
        {details.data && details.data.configured && !editing && <Summary details={details.data} onEdit={() => setEditing(true)} />}
        {details.data && editing && (
          <>
            {details.data.configured && <Divider sx={{ mb: 2 }} />}
            <EditForm details={details.data} onDone={() => setEditing(false)} />
          </>
        )}
      </CardContent>
    </Card>
  );
}
