import { Alert, Button, Card, CardContent, Checkbox, FormControlLabel, Grid2 as Grid, MenuItem, Stack, Step, StepLabel, Stepper, TextField, Typography } from '@mui/material';
import { zodResolver } from '@hookform/resolvers/zod';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useEffect, useMemo, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { z } from 'zod';
import { catalogApi, requestsApi } from '@/api/endpoints';
import { newIdempotencyKey } from '@/api/client';
import { PageHeader } from '@/components/PageHeader';
import { FilePicker } from '@/components/FilePicker';
import { MapPicker } from '@/components/map/MapPicker';
import { QuoteBreakdown } from '@/pages/shared/QuoteBreakdown';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { useFieldMessage, useApplyApiErrors } from '@/pages/public/useFormErrors';
import { pickName, formatMoney } from '@/i18n/format';
import { toApiError } from '@/api/errors';
import { AppointmentPicker } from '@/components/AppointmentPicker';

export const newRequestSchema = z.object({
  categoryId: z.coerce.number().int().positive('REQUIRED'),
  serviceId: z.coerce.number().int().positive('REQUIRED'),
  description: z.string().trim().min(20, 'DESCRIPTION_TOO_SHORT').max(2000, 'DESCRIPTION_TOO_LONG'),
  quantity: z.coerce.number().positive('QUANTITY_INVALID').max(100000),
  isUrgent: z.boolean(),
  governorateId: z.coerce.number().int().positive('REQUIRED'),
  areaId: z.coerce.number().int().positive('REQUIRED'),
  address: z.string().trim().min(10, 'ADDRESS_TOO_SHORT').max(300),
  preferredDate: z.string().min(1, 'REQUIRED'),
});
type Form = z.infer<typeof newRequestSchema>;

export function NewRequestPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const errorMessage = useErrorMessage();
  const fieldMessage = useFieldMessage();
  const [step, setStep] = useState(0);
  const [images, setImages] = useState<File[]>([]);
  const [pin, setPin] = useState<{ lat: number; lng: number } | null>(null);
  const [serverError, setServerError] = useState<string | null>(null);
  const [scheduleError, setScheduleError] = useState<string | null>(null);
  // One idempotency key per form instance: retries after a network error never create duplicates.
  const [idempotencyKey] = useState(() => newIdempotencyKey());

  const { data: catalog = [] } = useQuery({ queryKey: ['catalog', 'services'], queryFn: catalogApi.services });
  const { data: governorates = [] } = useQuery({ queryKey: ['catalog', 'governorates'], queryFn: catalogApi.governorates });
  const { data: pricing } = useQuery({ queryKey: ['catalog', 'pricing'], queryFn: catalogApi.pricing });


  const { control, register, handleSubmit, watch, setValue, setError, trigger, formState: { errors } } = useForm<Form>({
    resolver: zodResolver(newRequestSchema),
    defaultValues: { categoryId: Number(params.get('categoryId')) || 0, serviceId: 0, description: '', quantity: 1, isUrgent: false, governorateId: 0, areaId: 0, address: '', preferredDate: '' },
  });
  const applyApiErrors = useApplyApiErrors(setError);

  const categoryId = watch('categoryId');
  const serviceId = watch('serviceId');
  const quantity = watch('quantity');
  const isUrgent = watch('isUrgent');
  const governorateId = watch('governorateId');

  const services = useMemo(() => catalog.find((c) => c.category.id === categoryId)?.services ?? [], [catalog, categoryId]);
  const service = services.find((s) => s.id === serviceId) ?? null;
  const isFixed = service?.pricingUnit === 'FIXED';

  useEffect(() => {
    if (isFixed) setValue('quantity', 1);
  }, [isFixed, setValue]);

  const { data: areas = [] } = useQuery({ queryKey: ['catalog', 'areas', governorateId], queryFn: () => catalogApi.areas(governorateId), enabled: governorateId > 0 });
  const { data: quote } = useQuery({
    queryKey: ['quote', serviceId, quantity, isUrgent],
    queryFn: () => catalogApi.quote(serviceId, isFixed ? 1 : Number(quantity), isUrgent),
    enabled: serviceId > 0 && Number(quantity) > 0,
  });

  const create = useMutation({
    mutationFn: (values: Form) =>
      requestsApi.create(
        {
          serviceId: values.serviceId, description: values.description, governorateId: values.governorateId, areaId: values.areaId, address: values.address,
          latitude: pin?.lat ?? null, longitude: pin?.lng ?? null, preferredDate: values.preferredDate, isUrgent: values.isUrgent,
          quantity: isFixed ? 1 : values.quantity, images,
        },
        idempotencyKey,
      ),
    onSuccess: (request) => navigate(`/customer/requests/${request.id}`),
    onError: (error) => {
      const api = toApiError(error);
      if (api.code === 'INVALID_SCHEDULE' || api.code === 'SCHEDULE_CONFLICT') {
        // Server-side scheduling verdict (Cairo time): surface it on the field with the next available slot.
        const next = typeof api.data.nextAvailable === 'string' ? api.data.nextAvailable.replace('T', ' ') : null;
        const reason = typeof api.data.reason === 'string' ? api.data.reason : null;
        setScheduleError(reason === 'PAST' && next ? t('requests.schedule.past', { next }) : reason === 'TOO_FAR' ? t('requests.schedule.tooFar', { days: 90 }) : t(`errors.${api.code}`));
        setError('preferredDate', { type: 'server', message: api.code });
        setStep(1);
        return;
      }
      if (!applyApiErrors(error)) setServerError(errorMessage(error));
    },
  });

  const stepFields: (keyof Form)[][] = [['categoryId', 'serviceId', 'description', 'quantity', 'isUrgent'], ['governorateId', 'areaId', 'address', 'preferredDate'], []];
  const next = async () => {
    if (await trigger(stepFields[step])) setStep((s) => s + 1);
  };
  const submit = handleSubmit((values) => {
    setServerError(null);
    create.mutate(values);
  });
  const steps = [t('requests.stepService'), t('requests.stepLocation'), t('requests.stepReview')];

  return (
    <>
      <PageHeader title={t('requests.newTitle')} subtitle={t('requests.newSubtitle')} />
      <Stepper activeStep={step} sx={{ mb: 3 }}>
        {steps.map((label) => (
          <Step key={label}>
            <StepLabel>{label}</StepLabel>
          </Step>
        ))}
      </Stepper>
      <form onSubmit={submit} noValidate>
        <Grid container spacing={3}>
          <Grid size={{ xs: 12, md: 8 }}>
            <Card>
              <CardContent>
                {step === 0 && (
                  <Stack spacing={2}>
                    <Controller
                      name="categoryId"
                      control={control}
                      render={({ field }) => (
                        <TextField select label={t('requests.category')} value={field.value || ''} onChange={(e) => { field.onChange(Number(e.target.value)); setValue('serviceId', 0); }} error={Boolean(errors.categoryId)} helperText={fieldMessage(errors.categoryId?.message)}>
                          {catalog.map((c) => (
                            <MenuItem key={c.category.id} value={c.category.id}>
                              {pickName(c.category.nameAr, c.category.nameEn)}
                            </MenuItem>
                          ))}
                        </TextField>
                      )}
                    />
                    <Controller
                      name="serviceId"
                      control={control}
                      render={({ field }) => (
                        <TextField select label={t('requests.service')} value={field.value || ''} onChange={(e) => field.onChange(Number(e.target.value))} disabled={!categoryId} error={Boolean(errors.serviceId)} helperText={fieldMessage(errors.serviceId?.message)}>
                          {services.map((s) => (
                            <MenuItem key={s.id} value={s.id}>
                              {pickName(s.nameAr, s.nameEn)} — {formatMoney(s.basePrice, s.currency ?? 'EGP')} / {t(`pricingUnit.${s.pricingUnit}`)}
                            </MenuItem>
                          ))}
                        </TextField>
                      )}
                    />
                    {service && (service.descriptionAr || service.descriptionEn) && <Alert severity="info">{pickName(service.descriptionAr, service.descriptionEn)}</Alert>}
                    <TextField label={t('requests.description')} multiline minRows={4} inputProps={{ maxLength: 2000 }} {...register('description')} error={Boolean(errors.description)} helperText={fieldMessage(errors.description?.message) ?? t('requests.descriptionHint')} />
                    {!isFixed && service && (
                      <TextField label={`${t('pricing.quantity')} (${t(`pricingUnit.${service.pricingUnit}`)})`} type="number" inputProps={{ min: 1, step: service.pricingUnit === 'METER' ? '0.5' : '1', max: pricing?.maxQuantity ?? 1000 }} {...register('quantity')} error={Boolean(errors.quantity)} helperText={fieldMessage(errors.quantity?.message)} />
                    )}
                    <Controller name="isUrgent" control={control} render={({ field }) => <FormControlLabel control={<Checkbox checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />} label={t('requests.urgentLabel', { rate: Math.round((pricing?.urgentSurchargeRate ?? 0.1) * 100) })} />} />
                    <FilePicker label={t('requests.addPhotos')} files={images} onChange={setImages} multiple maxFiles={5} maxSizeMb={5} helperText={t('requests.photosHint')} />
                  </Stack>
                )}
                {step === 1 && (
                  <Stack spacing={2}>
                    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                      <Controller
                        name="governorateId"
                        control={control}
                        render={({ field }) => (
                          <TextField select label={t('location.governorate')} value={field.value || ''} onChange={(e) => { field.onChange(Number(e.target.value)); setValue('areaId', 0); }} error={Boolean(errors.governorateId)} helperText={fieldMessage(errors.governorateId?.message)}>
                            {governorates.map((g) => (
                              <MenuItem key={g.id} value={g.id}>
                                {pickName(g.nameAr, g.nameEn)}
                              </MenuItem>
                            ))}
                          </TextField>
                        )}
                      />
                      <Controller
                        name="areaId"
                        control={control}
                        render={({ field }) => (
                          <TextField select label={t('location.area')} value={field.value || ''} onChange={(e) => field.onChange(Number(e.target.value))} disabled={!governorateId} error={Boolean(errors.areaId)} helperText={fieldMessage(errors.areaId?.message)}>
                            {areas.map((a) => (
                              <MenuItem key={a.id} value={a.id}>
                                {pickName(a.nameAr, a.nameEn)}
                              </MenuItem>
                            ))}
                          </TextField>
                        )}
                      />
                    </Stack>
                    <TextField label={t('location.address')} multiline minRows={2} inputProps={{ maxLength: 300 }} {...register('address')} error={Boolean(errors.address)} helperText={fieldMessage(errors.address?.message) ?? t('location.addressHint')} />
                    <Typography variant="subtitle2">{t('requests.preferredDate')}</Typography>
                    <Controller
                      control={control}
                      name="preferredDate"
                      render={({ field }) => (
                        <AppointmentPicker value={field.value} onChange={field.onChange} error={Boolean(errors.preferredDate)} helperText={scheduleError ?? fieldMessage(errors.preferredDate?.message)} />
                      )}
                    />
                    <MapPicker value={pin} onChange={setPin} />
                  </Stack>
                )}
                {step === 2 && (
                  <Stack spacing={2}>
                    <Typography variant="h4">{t('requests.reviewTitle')}</Typography>
                    <Typography variant="body2">
                      <strong>{t('requests.service')}:</strong> {service ? pickName(service.nameAr, service.nameEn) : '—'}
                    </Typography>
                    <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap' }}>
                      <strong>{t('requests.description')}:</strong> {watch('description')}
                    </Typography>
                    <Typography variant="body2">
                      <strong>{t('location.address')}:</strong> {watch('address')} ({pickName(governorates.find((g) => g.id === governorateId)?.nameAr, governorates.find((g) => g.id === governorateId)?.nameEn)} – {pickName(areas.find((a) => a.id === watch('areaId'))?.nameAr, areas.find((a) => a.id === watch('areaId'))?.nameEn)})
                    </Typography>
                    <Typography variant="body2">
                      <strong>{t('requests.photos')}:</strong> {images.length}
                    </Typography>
                    {serverError && <Alert severity="error">{serverError}</Alert>}
                  </Stack>
                )}
                <Stack direction="row" justifyContent="space-between" sx={{ mt: 3 }}>
                  <Button disabled={step === 0} onClick={() => setStep((s) => s - 1)}>
                    {t('common.back')}
                  </Button>
                  {step < 2 ? (
                    <Button variant="contained" onClick={() => void next()}>
                      {t('common.next')}
                    </Button>
                  ) : (
                    <Button type="submit" variant="contained" disabled={create.isPending}>
                      {t('requests.submit')}
                    </Button>
                  )}
                </Stack>
              </CardContent>
            </Card>
          </Grid>
          <Grid size={{ xs: 12, md: 4 }}>
            <Card>
              <CardContent>
                <Typography variant="h4" sx={{ mb: 1.5 }}>
                  {t('pricing.estimate')}
                </Typography>
                {quote ? <QuoteBreakdown quote={quote} /> : <Typography variant="body2" color="text.secondary">{t('pricing.selectService')}</Typography>}
                <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1.5 }}>
                  {t('pricing.disclaimer')}
                </Typography>
              </CardContent>
            </Card>
          </Grid>
        </Grid>
      </form>
    </>
  );
}

export default NewRequestPage;
