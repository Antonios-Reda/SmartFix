import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Box, Button, Card, CardContent, CardHeader, Chip, CircularProgress, Grid2 as Grid, InputAdornment, Stack, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useLayoutEffect } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { z } from 'zod';
import { adminApi } from '@/api/endpoints';
import type { PlatformSettingsDto } from '@/api/types';
import { toApiError } from '@/api/errors';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { useApplyApiErrors, useFieldMessage } from '@/pages/public/useFormErrors';
import { formatDateTime } from '@/i18n/format';
import { AssistantStatusCard } from './AssistantStatusCard';

// Percent inputs are edited as 0–100 and stored as rates (0–1). Bounds mirror UpdatePlatformSettingsValidator on the server.
const schema = z.object({
  commissionPercent: z.coerce.number().min(0, 'INVALID_NUMBER').max(50, 'INVALID_NUMBER'),
  urgentPercent: z.coerce.number().min(0, 'INVALID_NUMBER').max(100, 'INVALID_NUMBER'),
  maxActiveBookingsPerTechnician: z.coerce.number().int('INVALID_NUMBER').min(1, 'INVALID_NUMBER').max(20, 'INVALID_NUMBER'),
  etaAverageSpeedKmh: z.coerce.number().min(5, 'INVALID_NUMBER').max(120, 'INVALID_NUMBER'),
  maxQuantity: z.coerce.number().int('INVALID_NUMBER').min(1, 'INVALID_NUMBER').max(100000, 'INVALID_NUMBER'),
  bankName: z.string().trim().max(120, 'INVALID_LENGTH'),
  bankAccountName: z.string().trim().max(120, 'INVALID_LENGTH'),
  bankAccountNumber: z.string().trim().max(60, 'INVALID_LENGTH'),
  bankIban: z.string().trim().max(40, 'INVALID_LENGTH'),
  bankInstructions: z.string().trim().max(500, 'INVALID_LENGTH'),
  instaPayHandle: z.string().trim().max(100, 'INVALID_LENGTH'),
  instaPayMobile: z.string().trim().max(20, 'INVALID_LENGTH'),
  instaPayAccountName: z.string().trim().max(120, 'INVALID_LENGTH'),
  instaPayInstructions: z.string().trim().max(500, 'INVALID_LENGTH'),
});
type FormValues = z.infer<typeof schema>;

function toForm(s: PlatformSettingsDto): FormValues {
  return {
    commissionPercent: Math.round(s.commissionRate * 10000) / 100,
    urgentPercent: Math.round(s.urgentSurchargeRate * 10000) / 100,
    maxActiveBookingsPerTechnician: s.maxActiveBookingsPerTechnician,
    etaAverageSpeedKmh: s.etaAverageSpeedKmh,
    maxQuantity: s.maxQuantity,
    bankName: s.bankName ?? '',
    bankAccountName: s.bankAccountName ?? '',
    bankAccountNumber: s.bankAccountNumber ?? '',
    bankIban: s.bankIban ?? '',
    bankInstructions: s.bankInstructions ?? '',
    instaPayHandle: s.instaPayHandle ?? '',
    instaPayMobile: s.instaPayMobile ?? '',
    instaPayAccountName: s.instaPayAccountName ?? '',
    instaPayInstructions: s.instaPayInstructions ?? '',
  };
}

const nullable = (v: string) => (v.trim() ? v.trim() : null);

/**
 * Platform settings (commission, limits, bank account, InstaPay). Values live in the PLATFORM_SETTINGS table and are
 * snapshotted into each booking at creation time — editing them never changes existing bookings.
 *
 * Root cause of the previous "cannot edit anything" bug: `useEffect(() => form.reset(...), [query.data, form])` — the
 * object returned by `useForm` is a new reference on every render, so the effect re-ran after each keystroke, wiped the
 * typed values and kept `isDirty` false (Save stayed disabled). The reset is now keyed on the query data only, and the
 * submit button is a plain submit (the previous CooldownButton fired `onAction` AND the form submit → double requests).
 */
export function AdminSettingsPage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const { enqueueSnackbar } = useSnackbar();
  const handleError = useApiErrorHandler();
  const message = useFieldMessage();
  const query = useQuery({ queryKey: ['admin', 'settings'], queryFn: adminApi.settings, refetchOnWindowFocus: false });
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: toForm({ commissionRate: 0.1, urgentSurchargeRate: 0.1, maxActiveBookingsPerTechnician: 3, etaAverageSpeedKmh: 30, maxQuantity: 1000, bankConfigured: false, instaPayConfigured: false }) });
  const { reset, register, handleSubmit, setError, watch, formState } = form;
  const applyApiErrors = useApplyApiErrors(setError);
  const fieldError = (name: keyof FormValues) => message(formState.errors[name]?.message as string | undefined);
  const data = query.data;
  useLayoutEffect(() => {
    // `data` is referentially stable between renders (react-query structural sharing); `reset` is stable too.
    // Layout effect (not passive) so the loaded values are applied in the same commit as the first render with data:
    // nothing typed between "form visible" and "values loaded" can be wiped by the reset.
    if (data) reset(toForm(data));
  }, [data, reset]);

  const save = useMutation({
    mutationFn: (v: FormValues) =>
      adminApi.updateSettings({
        commissionRate: v.commissionPercent / 100,
        urgentSurchargeRate: v.urgentPercent / 100,
        maxActiveBookingsPerTechnician: v.maxActiveBookingsPerTechnician,
        etaAverageSpeedKmh: v.etaAverageSpeedKmh,
        maxQuantity: v.maxQuantity,
        bankName: nullable(v.bankName),
        bankAccountName: nullable(v.bankAccountName),
        bankAccountNumber: nullable(v.bankAccountNumber),
        bankIban: nullable(v.bankIban),
        bankInstructions: nullable(v.bankInstructions),
        instaPayHandle: nullable(v.instaPayHandle),
        instaPayMobile: nullable(v.instaPayMobile),
        instaPayAccountName: nullable(v.instaPayAccountName),
        instaPayInstructions: nullable(v.instaPayInstructions),
      }),
    onSuccess: (saved) => {
      queryClient.setQueryData(['admin', 'settings'], saved);
      reset(toForm(saved));
      void queryClient.invalidateQueries({ queryKey: ['catalog', 'pricing'] });
      void queryClient.invalidateQueries({ queryKey: ['payments', 'instructions'] });
      enqueueSnackbar(t('settings.saved'), { variant: 'success' });
    },
    onError: (e) => {
      const api = toApiError(e);
      if (api.code === 'BANK_DETAILS_INCOMPLETE') {
        setError('bankAccountNumber', { type: 'server', message: 'BANK_DETAILS_INCOMPLETE' });
        enqueueSnackbar(t('errors.BANK_DETAILS_INCOMPLETE'), { variant: 'error' });
        return;
      }
      if (!applyApiErrors(e)) handleError(e);
    },
  });

  if (query.isLoading) return <LoadingState />;
  if (query.isError || !data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;

  const submit = handleSubmit((v) => save.mutate(v));
  // Live "configured" preview using the same rule as the server (bank name + account number or IBAN; InstaPay handle or mobile).
  const w = watch();
  const bankConfiguredDraft = Boolean(w.bankName?.trim()) && Boolean(w.bankAccountNumber?.trim() || w.bankIban?.trim());
  const instaPayConfiguredDraft = Boolean(w.instaPayHandle?.trim() || w.instaPayMobile?.trim());
  const configuredChip = (configured: boolean) => <Chip size="small" color={configured ? 'success' : 'default'} variant={configured ? 'filled' : 'outlined'} label={configured ? t('settings.configured') : t('settings.notConfigured')} />;
  const text = (name: keyof FormValues, label: string, extra: { ltr?: boolean; multiline?: boolean; maxLength: number }) => (
    <TextField
      label={label}
      {...register(name)}
      error={Boolean(fieldError(name))}
      helperText={fieldError(name)}
      inputProps={{ dir: extra.ltr ? 'ltr' : undefined, maxLength: extra.maxLength }}
      multiline={extra.multiline}
      minRows={extra.multiline ? 2 : undefined}
      fullWidth
    />
  );
  const num = (name: keyof FormValues, label: string, adornment?: string, step = 'any') => (
    <TextField type="number" label={label} {...register(name)} error={Boolean(fieldError(name))} helperText={fieldError(name)} inputProps={{ step }} InputProps={adornment ? { endAdornment: <InputAdornment position="end">{adornment}</InputAdornment> } : undefined} fullWidth />
  );

  return (
    <Box component="form" onSubmit={submit} noValidate>
      <PageHeader
        title={t('nav.settings')}
        subtitle={t('settings.subtitle')}
        actions={
          <Stack direction="row" spacing={1} alignItems="center">
            {formState.isDirty && !save.isPending && <Typography variant="caption" color="warning.main">{t('settings.unsaved')}</Typography>}
            <Button type="submit" variant="contained" disabled={!formState.isDirty || save.isPending} startIcon={save.isPending ? <CircularProgress size={16} color="inherit" /> : undefined}>
              {save.isPending ? t('common.saving') : t('settings.save')}
            </Button>
          </Stack>
        }
      />
      <Alert severity="info" sx={{ mb: 3 }}>{t('settings.snapshotNote')}</Alert>
      {save.isError && <Alert severity="error" sx={{ mb: 3 }}>{t('settings.saveFailed')}</Alert>}
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card>
            <CardHeader title={t('settings.pricingTitle')} subheader={data.updatedAt ? t('settings.updatedAt', { when: formatDateTime(data.updatedAt) }) : undefined} />
            <CardContent>
              <Stack spacing={2}>
                {num('commissionPercent', t('settings.commission'), '%', '0.5')}
                {num('urgentPercent', t('settings.urgentSurcharge'), '%', '0.5')}
                {num('maxQuantity', t('settings.maxQuantity'), undefined, '1')}
                {num('maxActiveBookingsPerTechnician', t('settings.maxActiveBookings'), undefined, '1')}
                {num('etaAverageSpeedKmh', t('settings.etaSpeed'), t('units.kmh'), '1')}
              </Stack>
            </CardContent>
          </Card>
        </Grid>
        <Grid size={{ xs: 12, md: 6 }}>
          <Stack spacing={3}>
            <Card>
              <CardHeader title={t('settings.bankTitle')} subheader={t('settings.bankHelp')} action={<Box sx={{ pt: 1, pr: 1 }}>{configuredChip(bankConfiguredDraft)}</Box>} />
              <CardContent>
                <Stack spacing={2}>
                  {text('bankName', t('settings.bankName'), { maxLength: 120 })}
                  {text('bankAccountName', t('settings.bankAccountName'), { maxLength: 120 })}
                  {text('bankAccountNumber', t('settings.bankAccountNumber'), { ltr: true, maxLength: 60 })}
                  {text('bankIban', t('settings.bankIban'), { ltr: true, maxLength: 40 })}
                  {text('bankInstructions', t('settings.bankInstructions'), { multiline: true, maxLength: 500 })}
                </Stack>
              </CardContent>
            </Card>
            <Card>
              <CardHeader title={t('settings.instaPayTitle')} subheader={t('settings.instaPayHelp')} action={<Box sx={{ pt: 1, pr: 1 }}>{configuredChip(instaPayConfiguredDraft)}</Box>} />
              <CardContent>
                <Stack spacing={2}>
                  {text('instaPayHandle', t('settings.instaPayHandle'), { ltr: true, maxLength: 100 })}
                  {text('instaPayMobile', t('settings.instaPayMobile'), { ltr: true, maxLength: 20 })}
                  {text('instaPayAccountName', t('settings.instaPayAccountName'), { maxLength: 120 })}
                  {text('instaPayInstructions', t('settings.instaPayInstructions'), { multiline: true, maxLength: 500 })}
                </Stack>
              </CardContent>
            </Card>
          </Stack>
        </Grid>
        <Grid size={{ xs: 12 }}>
          <AssistantStatusCard />
        </Grid>
      </Grid>
      <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 2 }}>{t('settings.paymentDetailsHint')}</Typography>
    </Box>
  );
}

export default AdminSettingsPage;
