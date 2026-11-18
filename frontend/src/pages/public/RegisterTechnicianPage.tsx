import { Alert, Autocomplete, Button, Checkbox, Chip, FormControlLabel, FormHelperText, Link, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { PasswordRequirements } from '@/components/PasswordRequirements';
import { Link as RouterLink, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { catalogApi } from '@/api/endpoints';
import { useAuth } from '@/auth/AuthContext';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { pickName } from '@/i18n/format';
import { AuthCard } from './AuthCard';
import { registerTechnicianSchema, type RegisterTechnicianForm } from './authSchemas';
import { useApplyApiErrors, useFieldMessage } from './useFormErrors';

export function RegisterTechnicianPage() {
  const { t, i18n } = useTranslation();
  const { registerTechnician } = useAuth();
  const navigate = useNavigate();
  const errorMessage = useErrorMessage();
  const fieldMessage = useFieldMessage();
  const [serverError, setServerError] = useState<string | null>(null);

  const { data: categories = [] } = useQuery({ queryKey: ['catalog', 'categories'], queryFn: catalogApi.categories });
  const { data: governorates = [] } = useQuery({ queryKey: ['catalog', 'governorates'], queryFn: catalogApi.governorates });

  const { control, register, handleSubmit, setError, watch, setValue, formState: { errors, isSubmitting } } = useForm<RegisterTechnicianForm>({
    resolver: zodResolver(registerTechnicianSchema),
    defaultValues: {
      fullName: '', nickname: '', email: '', phone: '', password: '', confirmPassword: '', bio: '', yearsOfExperience: 0,
      preferredLanguage: (i18n.resolvedLanguage ?? 'ar').startsWith('ar') ? 'ar' : 'en', skillCategoryIds: [], governorateId: 0, areaIds: [], acceptTerms: undefined as unknown as true,
    },
  });
  const applyApiErrors = useApplyApiErrors(setError);
  const governorateId = watch('governorateId');
  const passwordValue = watch('password') ?? '';
  const { data: areas = [] } = useQuery({ queryKey: ['catalog', 'areas', governorateId], queryFn: () => catalogApi.areas(governorateId), enabled: governorateId > 0 });

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await registerTechnician({
        fullName: values.fullName, nickname: values.nickname, email: values.email, phone: values.phone, password: values.password, preferredLanguage: values.preferredLanguage,
        bio: values.bio || null, yearsOfExperience: values.yearsOfExperience, skillCategoryIds: values.skillCategoryIds, areaIds: values.areaIds,
      });
      navigate('/technician/verification', { replace: true });
    } catch (error) {
      if (!applyApiErrors(error)) setServerError(errorMessage(error));
    }
  });

  return (
    <AuthCard title={t('auth.registerTechnicianTitle')} subtitle={t('auth.registerTechnicianSubtitle')} maxWidth={640}>
      <form onSubmit={onSubmit} noValidate>
        <Stack spacing={2}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextField label={t('auth.fullName')} autoComplete="name" {...register('fullName')} error={Boolean(errors.fullName)} helperText={fieldMessage(errors.fullName?.message)} />
            <TextField label={t('auth.nickname')} {...register('nickname')} error={Boolean(errors.nickname)} helperText={fieldMessage(errors.nickname?.message) ?? t('auth.nicknameHint')} />
          </Stack>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextField label={t('auth.email')} type="email" autoComplete="email" {...register('email')} error={Boolean(errors.email)} helperText={fieldMessage(errors.email?.message)} />
            <TextField label={t('auth.phone')} type="tel" placeholder="01xxxxxxxxx" inputProps={{ dir: 'ltr' }} {...register('phone')} error={Boolean(errors.phone)} helperText={fieldMessage(errors.phone?.message)} />
          </Stack>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextField label={t('auth.password')} type="password" autoComplete="new-password" {...register('password')} error={Boolean(errors.password)} helperText={fieldMessage(errors.password?.message)} />
          <PasswordRequirements password={passwordValue} />
            <TextField label={t('auth.confirmPassword')} type="password" autoComplete="new-password" {...register('confirmPassword')} error={Boolean(errors.confirmPassword)} helperText={fieldMessage(errors.confirmPassword?.message)} />
          </Stack>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextField label={t('technician.yearsOfExperience')} type="number" inputProps={{ min: 0, max: 60 }} {...register('yearsOfExperience')} error={Boolean(errors.yearsOfExperience)} helperText={fieldMessage(errors.yearsOfExperience?.message)} />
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
          </Stack>
          <Controller
            name="skillCategoryIds"
            control={control}
            render={({ field }) => (
              <Autocomplete
                multiple
                options={categories}
                getOptionLabel={(c) => pickName(c.nameAr, c.nameEn)}
                value={categories.filter((c) => field.value.includes(c.id))}
                onChange={(_, value) => field.onChange(value.map((c) => c.id))}
                renderTags={(value, getTagProps) => value.map((option, index) => <Chip {...getTagProps({ index })} key={option.id} label={pickName(option.nameAr, option.nameEn)} size="small" />)}
                renderInput={(params) => <TextField {...params} label={t('technician.skills')} error={Boolean(errors.skillCategoryIds)} helperText={fieldMessage(errors.skillCategoryIds?.message)} />}
              />
            )}
          />
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <Controller
              name="governorateId"
              control={control}
              render={({ field }) => (
                <TextField
                  select
                  label={t('location.governorate')}
                  value={field.value || ''}
                  onChange={(e) => {
                    field.onChange(Number(e.target.value));
                    setValue('areaIds', []);
                  }}
                  error={Boolean(errors.governorateId)}
                  helperText={fieldMessage(errors.governorateId?.message)}
                >
                  {governorates.map((g) => (
                    <MenuItem key={g.id} value={g.id}>
                      {pickName(g.nameAr, g.nameEn)}
                    </MenuItem>
                  ))}
                </TextField>
              )}
            />
            <Controller
              name="areaIds"
              control={control}
              render={({ field }) => (
                <Autocomplete
                  multiple
                  fullWidth
                  disabled={!governorateId}
                  options={areas}
                  getOptionLabel={(a) => pickName(a.nameAr, a.nameEn)}
                  value={areas.filter((a) => field.value.includes(a.id))}
                  onChange={(_, value) => field.onChange(value.map((a) => a.id))}
                  renderInput={(params) => <TextField {...params} label={t('technician.serviceAreas')} error={Boolean(errors.areaIds)} helperText={fieldMessage(errors.areaIds?.message)} />}
                />
              )}
            />
          </Stack>
          <TextField label={t('technician.bio')} multiline minRows={2} inputProps={{ maxLength: 1000 }} {...register('bio')} error={Boolean(errors.bio)} helperText={fieldMessage(errors.bio?.message)} />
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
          <Alert severity="info">{t('auth.technicianVerificationNotice')}</Alert>
          {serverError && <Alert severity="error">{serverError}</Alert>}
          <Button type="submit" variant="contained" size="large" disabled={isSubmitting}>
            {t('auth.createAccount')}
          </Button>
          <Typography variant="body2" textAlign="center">
            {t('auth.haveAccount')}{' '}
            <Link component={RouterLink} to="/login?role=Technician">
              {t('auth.login')}
            </Link>
          </Typography>
        </Stack>
      </form>
    </AuthCard>
  );
}

export default RegisterTechnicianPage;
