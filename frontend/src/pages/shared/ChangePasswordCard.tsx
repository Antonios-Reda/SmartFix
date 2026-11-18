import { Alert, Button, Card, CardContent, Stack, TextField, Typography } from '@mui/material';
import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { PasswordRequirements } from '@/components/PasswordRequirements';
import { useTranslation } from 'react-i18next';
import { z } from 'zod';
import { authApi } from '@/api/endpoints';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { changePasswordSchema } from '@/pages/public/authSchemas';
import { useFieldMessage } from '@/pages/public/useFormErrors';

type Form = z.infer<typeof changePasswordSchema>;

export function ChangePasswordCard() {
  const { t } = useTranslation();
  const errorMessage = useErrorMessage();
  const fieldMessage = useFieldMessage();
  const [status, setStatus] = useState<{ type: 'success' | 'error'; text: string } | null>(null);
  const { register, handleSubmit, reset, watch, formState: { errors, isSubmitting } } = useForm<Form>({ resolver: zodResolver(changePasswordSchema), defaultValues: { currentPassword: '', newPassword: '', confirmPassword: '' } });
  const newPasswordValue = watch('newPassword') ?? '';
  const onSubmit = handleSubmit(async (values) => {
    setStatus(null);
    try {
      await authApi.changePassword({ currentPassword: values.currentPassword, newPassword: values.newPassword });
      reset();
      setStatus({ type: 'success', text: t('auth.passwordChanged') });
    } catch (error) {
      setStatus({ type: 'error', text: errorMessage(error) });
    }
  });
  return (
    <Card>
      <CardContent>
        <Typography variant="h4" sx={{ mb: 2 }}>
          {t('auth.changePassword')}
        </Typography>
        <form onSubmit={onSubmit} noValidate>
          <Stack spacing={2}>
            <TextField label={t('auth.currentPassword')} type="password" autoComplete="current-password" {...register('currentPassword')} error={Boolean(errors.currentPassword)} helperText={fieldMessage(errors.currentPassword?.message)} />
            <TextField label={t('auth.newPassword')} type="password" autoComplete="new-password" {...register('newPassword')} error={Boolean(errors.newPassword)} helperText={fieldMessage(errors.newPassword?.message)} />
          <PasswordRequirements password={newPasswordValue} />
            <TextField label={t('auth.confirmPassword')} type="password" autoComplete="new-password" {...register('confirmPassword')} error={Boolean(errors.confirmPassword)} helperText={fieldMessage(errors.confirmPassword?.message)} />
            {status && <Alert severity={status.type}>{status.text}</Alert>}
            <Button type="submit" variant="outlined" disabled={isSubmitting} sx={{ alignSelf: 'flex-start' }}>
              {t('auth.changePassword')}
            </Button>
          </Stack>
        </form>
      </CardContent>
    </Card>
  );
}
