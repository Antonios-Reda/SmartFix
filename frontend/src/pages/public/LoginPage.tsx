import { Alert, Button, Link, Stack, TextField, ToggleButton, ToggleButtonGroup, Typography } from '@mui/material';
import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { Link as RouterLink, useNavigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import type { UserRole } from '@/api/types';
import { homePathFor, useAuth } from '@/auth/AuthContext';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { AuthCard } from './AuthCard';
import { loginSchema, type LoginForm } from './authSchemas';
import { useFieldMessage } from './useFormErrors';

const ROLES: UserRole[] = ['Customer', 'Technician', 'Admin'];

export function LoginPage() {
  const { t } = useTranslation();
  const { login } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const errorMessage = useErrorMessage();
  const fieldMessage = useFieldMessage();
  const [serverError, setServerError] = useState<string | null>(null);
  const initialRole = (ROLES.includes(params.get('role') as UserRole) ? params.get('role') : 'Customer') as UserRole;

  const { control, register, handleSubmit, formState: { errors, isSubmitting } } = useForm<LoginForm>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '', role: initialRole },
  });

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      const user = await login(values.email, values.password, values.role);
      const returnUrl = params.get('returnUrl');
      navigate(returnUrl && returnUrl.startsWith(homePathFor(user.role)) ? returnUrl : homePathFor(user.role), { replace: true });
    } catch (error) {
      setServerError(errorMessage(error));
    }
  });

  return (
    <AuthCard title={t('auth.loginTitle')} subtitle={t('auth.loginSubtitle')}>
      <form onSubmit={onSubmit} noValidate>
        <Stack spacing={2}>
          <Controller
            name="role"
            control={control}
            render={({ field }) => (
              <ToggleButtonGroup exclusive fullWidth size="small" value={field.value} onChange={(_, v: UserRole | null) => v && field.onChange(v)} aria-label={t('auth.role')}>
                {ROLES.map((r) => (
                  <ToggleButton key={r} value={r}>
                    {t(`roles.${r}`)}
                  </ToggleButton>
                ))}
              </ToggleButtonGroup>
            )}
          />
          <TextField label={t('auth.email')} type="email" autoComplete="email" {...register('email')} error={Boolean(errors.email)} helperText={fieldMessage(errors.email?.message)} />
          <TextField label={t('auth.password')} type="password" autoComplete="current-password" {...register('password')} error={Boolean(errors.password)} helperText={fieldMessage(errors.password?.message)} />
          {serverError && <Alert severity="error">{serverError}</Alert>}
          <Button type="submit" variant="contained" size="large" disabled={isSubmitting}>
            {t('auth.login')}
          </Button>
          <Stack direction="row" justifyContent="space-between">
            <Link component={RouterLink} to="/forgot-password" variant="body2">
              {t('auth.forgotPassword')}
            </Link>
            <Typography variant="body2">
              {t('auth.noAccount')}{' '}
              <Link component={RouterLink} to="/register">
                {t('auth.register')}
              </Link>
            </Typography>
          </Stack>
        </Stack>
      </form>
    </AuthCard>
  );
}

export default LoginPage;
