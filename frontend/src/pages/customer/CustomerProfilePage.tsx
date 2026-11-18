import { zodResolver } from '@hookform/resolvers/zod';
import { Box, Card, CardContent, CardHeader, Grid, MenuItem, Stack, TextField } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { z } from 'zod';
import { customersApi } from '@/api/endpoints';
import { useAuth } from '@/auth/AuthContext';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { CooldownButton } from '@/components/CooldownButton';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { ChangePasswordCard } from '@/pages/shared/ChangePasswordCard';
import { useApplyApiErrors, useFieldMessage } from '@/pages/public/useFormErrors';
import { egyptianPhoneSchema } from '@/pages/public/authSchemas';

const schema = z.object({ fullName: z.string().trim().min(3, 'NAME_TOO_SHORT').max(120, 'NAME_TOO_LONG'), phone: egyptianPhoneSchema, preferredLanguage: z.enum(['ar', 'en']) });
type FormValues = z.infer<typeof schema>;

export function CustomerProfilePage() {
  const { t, i18n } = useTranslation();
  const { refreshUser } = useAuth();
  const queryClient = useQueryClient();
  const { enqueueSnackbar } = useSnackbar();
  const handleError = useApiErrorHandler();
  const profile = useQuery({ queryKey: ['customer', 'profile'], queryFn: customersApi.me });
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: { fullName: '', phone: '', preferredLanguage: 'ar' } });
  const message = useFieldMessage();
  const applyApiErrors = useApplyApiErrors(form.setError);
  const fieldError = (name: keyof FormValues) => message(form.formState.errors[name]?.message as string | undefined);
  const { reset } = form;
  const profileData = profile.data;
  useEffect(() => {
    // Keyed on the (structurally shared) query data + the stable `reset` — never on the `form` object, which changes every render.
    if (profileData) reset({ fullName: profileData.fullName ?? '', phone: profileData.phone ?? '', preferredLanguage: (profileData.preferredLanguage as 'ar' | 'en') ?? 'ar' });
  }, [profileData, reset]);
  const save = useMutation({
    mutationFn: (values: FormValues) => customersApi.update(values),
    onSuccess: async (data) => {
      queryClient.setQueryData(['customer', 'profile'], data);
      await refreshUser();
      if (data.preferredLanguage && data.preferredLanguage !== i18n.language) await i18n.changeLanguage(data.preferredLanguage);
      enqueueSnackbar(t('profile.saved'), { variant: 'success' });
    },
    onError: (e) => {
      if (!applyApiErrors(e)) handleError(e);
    },
  });
  if (profile.isLoading) return <LoadingState />;
  return (
    <Box>
      <PageHeader title={t('nav.profile')} />
      <Grid container spacing={3}>
        <Grid item xs={12} md={6}>
          <Card>
            <CardHeader title={t('profile.personal')} />
            <CardContent>
              <Stack component="form" spacing={2} onSubmit={form.handleSubmit((v) => save.mutate(v))} noValidate>
                <TextField label={t('auth.fullName')} {...form.register('fullName')} error={Boolean(fieldError('fullName'))} helperText={fieldError('fullName')} />
                <TextField label={t('auth.email')} value={profile.data?.email ?? ''} disabled />
                <TextField label={t('auth.phone')} {...form.register('phone')} error={Boolean(fieldError('phone'))} helperText={fieldError('phone')} inputProps={{ dir: 'ltr' }} />
                <TextField select label={t('auth.preferredLanguage')} value={form.watch('preferredLanguage')} onChange={(e) => form.setValue('preferredLanguage', e.target.value as 'ar' | 'en', { shouldDirty: true })}>
                  <MenuItem value="ar">العربية</MenuItem>
                  <MenuItem value="en">English</MenuItem>
                </TextField>
                <CooldownButton type="submit" variant="contained" disabled={!form.formState.isDirty} onAction={async () => form.handleSubmit((v) => save.mutate(v))()} sx={{ alignSelf: 'flex-start' }}>
                  {t('common.save')}
                </CooldownButton>
              </Stack>
            </CardContent>
          </Card>
        </Grid>
        <Grid item xs={12} md={6}>
          <ChangePasswordCard />
        </Grid>
      </Grid>
    </Box>
  );
}

export default CustomerProfilePage;
