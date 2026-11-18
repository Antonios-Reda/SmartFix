import { Alert, Button, Link, Stack, TextField, ToggleButton, ToggleButtonGroup } from '@mui/material';
import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { Link as RouterLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { z } from 'zod';
import { authApi } from '@/api/endpoints';
import type { UserRole } from '@/api/types';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { AuthCard } from './AuthCard';
import { forgotPasswordSchema } from './authSchemas';
import { useFieldMessage } from './useFormErrors';

type Form = z.infer<typeof forgotPasswordSchema>;

export function ForgotPasswordPage() {
  const { t } = useTranslation();
  const errorMessage = useErrorMessage();
  const fieldMessage = useFieldMessage();
  const [done, setDone] = useState(false);
  const [devToken, setDevToken] = useState<string | null>(null);
  const [serverError, setServerError] = useState<string | null>(null);
  const { control, register, handleSubmit, formState: { errors, isSubmitting } } = useForm<Form>({ resolver: zodResolver(forgotPasswordSchema), defaultValues: { email: '', role: 'Customer' } });

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      const result = await authApi.forgotPassword(values.email, values.role);
      setDevToken(result?.developmentToken ?? null);
      setDone(true);
    } catch (error) {
      setServerError(errorMessage(error));
    }
  });

  return (
    <AuthCard title={t('auth.forgotPasswordTitle')} subtitle={t('auth.forgotPasswordSubtitle')}>
      {done ? (
        <Stack spacing={2}>
          <Alert severity="success">{t('auth.resetEmailSent')}</Alert>
          {devToken && (
            <Alert severity="info">
              {t('auth.devTokenNotice')}{' '}
              <Link component={RouterLink} to={`/reset-password?token=${encodeURIComponent(devToken)}`}>
                {t('auth.openResetLink')}
              </Link>
            </Alert>
          )}
          <Button component={RouterLink} to="/login">
            {t('auth.backToLogin')}
          </Button>
        </Stack>
      ) : (
        <form onSubmit={onSubmit} noValidate>
          <Stack spacing={2}>
            <Controller
              name="role"
              control={control}
              render={({ field }) => (
                <ToggleButtonGroup exclusive fullWidth size="small" value={field.value} onChange={(_, v: UserRole | null) => v && field.onChange(v)}>
                  {(['Customer', 'Technician', 'Admin'] as UserRole[]).map((r) => (
                    <ToggleButton key={r} value={r}>
                      {t(`roles.${r}`)}
                    </ToggleButton>
                  ))}
                </ToggleButtonGroup>
              )}
            />
            <TextField label={t('auth.email')} type="email" autoComplete="email" {...register('email')} error={Boolean(errors.email)} helperText={fieldMessage(errors.email?.message)} />
            {serverError && <Alert severity="error">{serverError}</Alert>}
            <Button type="submit" variant="contained" disabled={isSubmitting}>
              {t('auth.sendResetLink')}
            </Button>
            <Link component={RouterLink} to="/login" variant="body2" textAlign="center">
              {t('auth.backToLogin')}
            </Link>
          </Stack>
        </form>
      )}
    </AuthCard>
  );
}

export default ForgotPasswordPage;
