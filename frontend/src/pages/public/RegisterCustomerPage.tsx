import { Alert, Button, Checkbox, FormControlLabel, FormHelperText, Link, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { PasswordRequirements } from '@/components/PasswordRequirements';
import { Link as RouterLink, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useAuth } from '@/auth/AuthContext';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { AuthCard } from './AuthCard';
import { registerCustomerSchema, type RegisterCustomerForm } from './authSchemas';
import { useApplyApiErrors, useFieldMessage } from './useFormErrors';

export function RegisterCustomerPage() {
  const { t, i18n } = useTranslation();
  const { registerCustomer } = useAuth();
  const navigate = useNavigate();
  const errorMessage = useErrorMessage();
  const fieldMessage = useFieldMessage();
  const [serverError, setServerError] = useState<string | null>(null);
  const { control, register, handleSubmit, setError, watch, formState: { errors, isSubmitting } } = useForm<RegisterCustomerForm>({
    resolver: zodResolver(registerCustomerSchema),
    defaultValues: { fullName: '', email: '', phone: '', password: '', confirmPassword: '', preferredLanguage: (i18n.resolvedLanguage ?? 'ar').startsWith('ar') ? 'ar' : 'en', acceptTerms: undefined as unknown as true },
  });
  const applyApiErrors = useApplyApiErrors(setError);
  const passwordValue = watch('password') ?? '';

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await registerCustomer({ fullName: values.fullName, email: values.email, phone: values.phone, password: values.password, preferredLanguage: values.preferredLanguage });
      navigate('/customer', { replace: true });
    } catch (error) {
      if (!applyApiErrors(error)) setServerError(errorMessage(error));
    }
  });

  return (
    <AuthCard title={t('auth.registerCustomerTitle')} subtitle={t('auth.registerCustomerSubtitle')}>
      <form onSubmit={onSubmit} noValidate>
        <Stack spacing={2}>
          <TextField label={t('auth.fullName')} autoComplete="name" {...register('fullName')} error={Boolean(errors.fullName)} helperText={fieldMessage(errors.fullName?.message)} />
          <TextField label={t('auth.email')} type="email" autoComplete="email" {...register('email')} error={Boolean(errors.email)} helperText={fieldMessage(errors.email?.message)} />
          <TextField label={t('auth.phone')} type="tel" autoComplete="tel" placeholder="01xxxxxxxxx" inputProps={{ dir: 'ltr' }} {...register('phone')} error={Boolean(errors.phone)} helperText={fieldMessage(errors.phone?.message)} />
          <TextField label={t('auth.password')} type="password" autoComplete="new-password" {...register('password')} error={Boolean(errors.password)} helperText={fieldMessage(errors.password?.message)} />
          <PasswordRequirements password={passwordValue} />
          <TextField label={t('auth.confirmPassword')} type="password" autoComplete="new-password" {...register('confirmPassword')} error={Boolean(errors.confirmPassword)} helperText={fieldMessage(errors.confirmPassword?.message)} />
          <Controller
            name="preferredLanguage"
            control={control}
            render={({ field }) => (
              <TextField select label={t('auth.preferredLanguage')} {...field}>
                <MenuItem value="ar">العربية</MenuItem>
                <MenuItem value="en">English</MenuItem>
              </TextField>
            )}
          />
          <Controller
            name="acceptTerms"
            control={control}
            render={({ field }) => (
              <div>
                <FormControlLabel control={<Checkbox checked={Boolean(field.value)} onChange={(e) => field.onChange(e.target.checked ? true : undefined)} />} label={t('auth.acceptTerms')} />
                {errors.acceptTerms && <FormHelperText error>{fieldMessage(errors.acceptTerms.message as string)}</FormHelperText>}
              </div>
            )}
          />
          {serverError && <Alert severity="error">{serverError}</Alert>}
          <Button type="submit" variant="contained" size="large" disabled={isSubmitting}>
            {t('auth.createAccount')}
          </Button>
          <Typography variant="body2" textAlign="center">
            {t('auth.areYouTechnician')}{' '}
            <Link component={RouterLink} to="/register/technician">
              {t('auth.registerAsTechnician')}
            </Link>
          </Typography>
          <Typography variant="body2" textAlign="center">
            {t('auth.haveAccount')}{' '}
            <Link component={RouterLink} to="/login">
              {t('auth.login')}
            </Link>
          </Typography>
        </Stack>
      </form>
    </AuthCard>
  );
}

export default RegisterCustomerPage;
