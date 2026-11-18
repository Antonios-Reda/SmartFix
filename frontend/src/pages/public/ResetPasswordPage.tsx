import { Alert, Button, Stack, TextField } from '@mui/material';
import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { PasswordRequirements } from '@/components/PasswordRequirements';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { z } from 'zod';
import { authApi } from '@/api/endpoints';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { AuthCard } from './AuthCard';
import { resetPasswordSchema } from './authSchemas';
import { useFieldMessage } from './useFormErrors';

type Form = z.infer<typeof resetPasswordSchema>;

export function ResetPasswordPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const errorMessage = useErrorMessage();
  const fieldMessage = useFieldMessage();
  const [serverError, setServerError] = useState<string | null>(null);
  const { register, handleSubmit, watch, formState: { errors, isSubmitting } } = useForm<Form>({
    resolver: zodResolver(resetPasswordSchema),
    defaultValues: { token: params.get('token') ?? '', newPassword: '', confirmPassword: '' },
  });
  const newPasswordValue = watch('newPassword') ?? '';

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await authApi.resetPassword(values.token, values.newPassword);
      navigate('/login?reset=1', { replace: true });
    } catch (error) {
      setServerError(errorMessage(error));
    }
  });

  return (
    <AuthCard title={t('auth.resetPasswordTitle')} subtitle={t('auth.resetPasswordSubtitle')}>
      <form onSubmit={onSubmit} noValidate>
        <Stack spacing={2}>
          {!params.get('token') && <TextField label={t('auth.resetToken')} {...register('token')} error={Boolean(errors.token)} helperText={fieldMessage(errors.token?.message)} />}
          <TextField label={t('auth.newPassword')} type="password" autoComplete="new-password" {...register('newPassword')} error={Boolean(errors.newPassword)} helperText={fieldMessage(errors.newPassword?.message)} />
          <PasswordRequirements password={newPasswordValue} />
          <TextField label={t('auth.confirmPassword')} type="password" autoComplete="new-password" {...register('confirmPassword')} error={Boolean(errors.confirmPassword)} helperText={fieldMessage(errors.confirmPassword?.message)} />
          {serverError && <Alert severity="error">{serverError}</Alert>}
          <Button type="submit" variant="contained" disabled={isSubmitting}>
            {t('auth.resetPassword')}
          </Button>
        </Stack>
      </form>
    </AuthCard>
  );
}

export default ResetPasswordPage;
