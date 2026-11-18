import { zodResolver } from '@hookform/resolvers/zod';
import { Avatar, Box, Card, CardContent, CardHeader, Checkbox, Chip, FormControlLabel, Grid2 as Grid, MenuItem, Stack, Switch, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { z } from 'zod';
import { catalogApi, techniciansApi } from '@/api/endpoints';
import type { AreaDto, AvailabilitySlotDto, TechnicianProfileDto } from '@/api/types';
import { useAuth } from '@/auth/AuthContext';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { CooldownButton } from '@/components/CooldownButton';
import { FilePicker } from '@/components/FilePicker';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { useProtectedImage } from '@/hooks/useProtectedImage';
import { localized } from '@/i18n/format';
import { ChangePasswordCard } from '@/pages/shared/ChangePasswordCard';
import { useApplyApiErrors, useFieldMessage } from '@/pages/public/useFormErrors';
import { egyptianPhoneSchema } from '@/pages/public/authSchemas';
import { PayoutDetailsCard } from './PayoutDetailsCard';

const schema = z.object({
  fullName: z.string().trim().min(3, 'NAME_TOO_SHORT').max(120, 'NAME_TOO_LONG'),
  nickname: z.string().trim().min(2, 'NICKNAME_TOO_SHORT').max(60, 'NICKNAME_TOO_LONG'),
  phone: egyptianPhoneSchema,
  preferredLanguage: z.enum(['ar', 'en']),
  bio: z.string().trim().max(1000, 'BIO_TOO_LONG'),
  yearsOfExperience: z.coerce.number().int('INVALID_NUMBER').min(0, 'INVALID_NUMBER').max(60, 'INVALID_NUMBER'),
  isAvailable: z.boolean(),
});
type FormValues = z.infer<typeof schema>;

function ProfileForm({ profile }: { profile: TechnicianProfileDto }) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const { refreshUser } = useAuth();
  const { enqueueSnackbar } = useSnackbar();
  const handleError = useApiErrorHandler();
  const message = useFieldMessage();
  const form = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      fullName: profile.fullName ?? '',
      nickname: profile.nickname ?? '',
      phone: profile.phone ?? '',
      preferredLanguage: (profile.preferredLanguage as 'ar' | 'en') ?? 'ar',
      bio: profile.bio ?? '',
      yearsOfExperience: profile.yearsOfExperience,
      isAvailable: profile.isAvailable,
    },
  });
  const applyApiErrors = useApplyApiErrors(form.setError);
  const fieldError = (name: keyof FormValues) => message(form.formState.errors[name]?.message as string | undefined);
  const save = useMutation({
    mutationFn: (values: FormValues) => techniciansApi.update(values),
    onSuccess: async (data) => {
      queryClient.setQueryData(['technician', 'profile'], data);
      await refreshUser();
      if (data.preferredLanguage && data.preferredLanguage !== i18n.language) await i18n.changeLanguage(data.preferredLanguage);
      form.reset(form.getValues());
      enqueueSnackbar(t('profile.saved'), { variant: 'success' });
    },
    onError: (e) => {
      if (!applyApiErrors(e)) handleError(e);
    },
  });
  const submit = form.handleSubmit((v) => save.mutate(v));
  return (
    <Stack component="form" spacing={2} onSubmit={submit} noValidate>
      <FormControlLabel control={<Switch checked={form.watch('isAvailable')} onChange={(e) => form.setValue('isAvailable', e.target.checked, { shouldDirty: true })} />} label={t('technician.availableNow')} />
      <TextField label={t('auth.fullName')} {...form.register('fullName')} error={Boolean(fieldError('fullName'))} helperText={fieldError('fullName')} />
      <TextField label={t('auth.nickname')} {...form.register('nickname')} error={Boolean(fieldError('nickname'))} helperText={fieldError('nickname') ?? t('auth.nicknameHint')} />
      <TextField label={t('auth.email')} value={profile.email ?? ''} disabled />
      <TextField label={t('auth.phone')} {...form.register('phone')} error={Boolean(fieldError('phone'))} helperText={fieldError('phone')} inputProps={{ dir: 'ltr' }} />
      <TextField label={t('technician.yearsOfExperience')} type="number" {...form.register('yearsOfExperience')} error={Boolean(fieldError('yearsOfExperience'))} helperText={fieldError('yearsOfExperience')} inputProps={{ min: 0, max: 60 }} />
      <TextField label={t('technician.bio')} multiline minRows={3} {...form.register('bio')} error={Boolean(fieldError('bio'))} helperText={fieldError('bio')} />
      <TextField select label={t('auth.preferredLanguage')} value={form.watch('preferredLanguage')} onChange={(e) => form.setValue('preferredLanguage', e.target.value as 'ar' | 'en', { shouldDirty: true })}>
        <MenuItem value="ar">العربية</MenuItem>
        <MenuItem value="en">English</MenuItem>
      </TextField>
      <CooldownButton type="submit" variant="contained" disabled={!form.formState.isDirty} onAction={async () => submit()} sx={{ alignSelf: 'flex-start' }}>
        {t('common.save')}
      </CooldownButton>
    </Stack>
  );
}

function PhotoCard({ profile }: { profile: TechnicianProfileDto }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const { refreshUser } = useAuth();
  const [files, setFiles] = useState<File[]>([]);
  const { src } = useProtectedImage(profile.photoUrl ?? null);
  const upload = useMutation({
    mutationFn: () => techniciansApi.uploadPhoto(files[0]),
    onSuccess: async (data) => {
      queryClient.setQueryData(['technician', 'profile'], data);
      setFiles([]);
      await refreshUser();
    },
    onError: handleError,
  });
  return (
    <Stack direction="row" spacing={2} alignItems="center">
      <Avatar src={src ?? undefined} sx={{ width: 80, height: 80 }}>
        {(profile.fullName ?? '?').slice(0, 1)}
      </Avatar>
      <Stack spacing={1} sx={{ flex: 1 }}>
        <FilePicker label={t('profile.choosePhoto')} files={files} onChange={setFiles} maxFiles={1} maxSizeMb={5} />
        <CooldownButton size="small" variant="outlined" disabled={files.length === 0} onAction={() => upload.mutateAsync().catch(() => undefined)} sx={{ alignSelf: 'flex-start' }}>
          {t('common.upload')}
        </CooldownButton>
      </Stack>
    </Stack>
  );
}

function SkillsCard({ profile }: { profile: TechnicianProfileDto }) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const categories = useQuery({ queryKey: ['catalog', 'categories'], queryFn: catalogApi.categories });
  const [selected, setSelected] = useState<number[]>(() => (profile.skills ?? []).map((s) => s.id));
  useEffect(() => setSelected((profile.skills ?? []).map((s) => s.id)), [profile.skills]);
  const save = useMutation({ mutationFn: () => techniciansApi.updateSkills(selected), onSuccess: (data) => queryClient.setQueryData(['technician', 'profile'], data), onError: handleError });
  const dirty = JSON.stringify([...selected].sort()) !== JSON.stringify((profile.skills ?? []).map((s) => s.id).sort());
  return (
    <Stack spacing={1.5}>
      <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
        {(categories.data ?? []).map((c) => {
          const on = selected.includes(c.id);
          return <Chip key={c.id} label={localized(c.nameAr, c.nameEn, i18n.language)} color={on ? 'primary' : 'default'} variant={on ? 'filled' : 'outlined'} onClick={() => setSelected((s) => (on ? s.filter((x) => x !== c.id) : [...s, c.id]))} />;
        })}
      </Stack>
      <CooldownButton variant="contained" size="small" disabled={!dirty || selected.length === 0} onAction={() => save.mutateAsync().catch(() => undefined)} sx={{ alignSelf: 'flex-start' }}>
        {t('common.save')}
      </CooldownButton>
    </Stack>
  );
}

function AreasCard({ profile }: { profile: TechnicianProfileDto }) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const governorates = useQuery({ queryKey: ['catalog', 'governorates'], queryFn: catalogApi.governorates });
  const [govId, setGovId] = useState<number | ''>('');
  const areas = useQuery({ queryKey: ['catalog', 'areas', govId], queryFn: () => catalogApi.areas(Number(govId)), enabled: govId !== '' });
  const [selected, setSelected] = useState<AreaDto[]>(() => profile.areas ?? []);
  useEffect(() => setSelected(profile.areas ?? []), [profile.areas]);
  const save = useMutation({ mutationFn: () => techniciansApi.updateAreas(selected.map((a) => a.id)), onSuccess: (data) => queryClient.setQueryData(['technician', 'profile'], data), onError: handleError });
  const toggle = (area: AreaDto) => setSelected((s) => (s.some((a) => a.id === area.id) ? s.filter((a) => a.id !== area.id) : [...s, area]));
  const dirty = JSON.stringify(selected.map((a) => a.id).sort()) !== JSON.stringify((profile.areas ?? []).map((a) => a.id).sort());
  const govName = (id: number) => {
    const g = (governorates.data ?? []).find((x) => x.id === id);
    return g ? localized(g.nameAr, g.nameEn, i18n.language) : '';
  };
  return (
    <Stack spacing={2}>
      <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
        {selected.length === 0 && <Typography variant="body2" color="text.secondary">{t('technician.noAreas')}</Typography>}
        {selected.map((a) => (
          <Chip key={a.id} label={`${localized(a.nameAr, a.nameEn, i18n.language)} · ${govName(a.governorateId)}`} onDelete={() => toggle(a)} color="primary" />
        ))}
      </Stack>
      <TextField select label={t('location.governorate')} value={govId} onChange={(e) => setGovId(Number(e.target.value))} size="small">
        {(governorates.data ?? []).map((g) => (
          <MenuItem key={g.id} value={g.id}>
            {localized(g.nameAr, g.nameEn, i18n.language)}
          </MenuItem>
        ))}
      </TextField>
      {govId !== '' && (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr 1fr', md: '1fr 1fr 1fr' } }}>
          {(areas.data ?? []).map((a) => (
            <FormControlLabel key={a.id} control={<Checkbox size="small" checked={selected.some((x) => x.id === a.id)} onChange={() => toggle(a)} />} label={localized(a.nameAr, a.nameEn, i18n.language)} />
          ))}
        </Box>
      )}
      <CooldownButton variant="contained" size="small" disabled={!dirty || selected.length === 0} onAction={() => save.mutateAsync().catch(() => undefined)} sx={{ alignSelf: 'flex-start' }}>
        {t('common.save')}
      </CooldownButton>
    </Stack>
  );
}

const DAYS = [6, 0, 1, 2, 3, 4, 5]; // Saturday-first week (Egypt)

function AvailabilityCard({ profile }: { profile: TechnicianProfileDto }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const initial = useMemo(() => {
    const map = new Map<number, AvailabilitySlotDto>();
    (profile.availability ?? []).forEach((s) => map.set(s.dayOfWeek, s));
    return map;
  }, [profile.availability]);
  const [slots, setSlots] = useState<Map<number, AvailabilitySlotDto>>(initial);
  useEffect(() => setSlots(initial), [initial]);
  const save = useMutation({ mutationFn: () => techniciansApi.updateAvailability({ slots: [...slots.values()] }), onSuccess: (data) => queryClient.setQueryData(['technician', 'profile'], data), onError: handleError });
  const update = (day: number, patch: Partial<AvailabilitySlotDto> | null) =>
    setSlots((prev) => {
      const next = new Map(prev);
      if (patch === null) next.delete(day);
      else next.set(day, { dayOfWeek: day, startTime: '09:00', endTime: '17:00', ...prev.get(day), ...patch });
      return next;
    });
  const normalize = (s: string | null | undefined) => (s ?? '').slice(0, 5);
  return (
    <Stack spacing={1}>
      {DAYS.map((day) => {
        const slot = slots.get(day);
        return (
          <Stack key={day} direction="row" spacing={1} alignItems="center">
            <FormControlLabel sx={{ minWidth: 140 }} control={<Checkbox checked={Boolean(slot)} onChange={(e) => update(day, e.target.checked ? {} : null)} />} label={t(`days.${day}`)} />
            <TextField type="time" size="small" disabled={!slot} value={normalize(slot?.startTime) || '09:00'} onChange={(e) => update(day, { startTime: e.target.value })} inputProps={{ step: 900 }} />
            <Typography variant="body2">–</Typography>
            <TextField type="time" size="small" disabled={!slot} value={normalize(slot?.endTime) || '17:00'} onChange={(e) => update(day, { endTime: e.target.value })} inputProps={{ step: 900 }} />
          </Stack>
        );
      })}
      <CooldownButton variant="contained" size="small" onAction={() => save.mutateAsync().catch(() => undefined)} sx={{ alignSelf: 'flex-start' }}>
        {t('common.save')}
      </CooldownButton>
    </Stack>
  );
}

export function TechnicianProfilePage() {
  const { t } = useTranslation();
  const profile = useQuery({ queryKey: ['technician', 'profile'], queryFn: techniciansApi.me });
  if (profile.isLoading) return <LoadingState />;
  if (profile.isError || !profile.data) return <ErrorState error={profile.error} onRetry={() => profile.refetch()} />;
  const p = profile.data;
  return (
    <Box>
      <PageHeader title={t('nav.profile')} subtitle={t('technician.profileSubtitle')} />
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Stack spacing={3}>
            <Card>
              <CardHeader title={t('profile.photo')} />
              <CardContent>
                <PhotoCard profile={p} />
              </CardContent>
            </Card>
            <Card>
              <CardHeader title={t('profile.personal')} />
              <CardContent>
                <ProfileForm profile={p} />
              </CardContent>
            </Card>
            <ChangePasswordCard />
          </Stack>
        </Grid>
        <Grid size={{ xs: 12, md: 6 }}>
          <Stack spacing={3}>
            <PayoutDetailsCard />
            <Card>
              <CardHeader title={t('technician.skills')} subheader={t('technician.skillsHint')} />
              <CardContent>
                <SkillsCard profile={p} />
              </CardContent>
            </Card>
            <Card>
              <CardHeader title={t('technician.serviceAreas')} subheader={t('technician.areasHint')} />
              <CardContent>
                <AreasCard profile={p} />
              </CardContent>
            </Card>
            <Card>
              <CardHeader title={t('technician.availability')} subheader={t('technician.availabilityHint')} />
              <CardContent>
                <AvailabilityCard profile={p} />
              </CardContent>
            </Card>
          </Stack>
        </Grid>
      </Grid>
    </Box>
  );
}

export default TechnicianProfilePage;
