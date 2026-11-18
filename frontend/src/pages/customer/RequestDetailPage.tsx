import { Alert, Avatar, Box, Button, Card, CardContent, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, Grid2 as Grid, IconButton, Stack, Tooltip, Typography } from '@mui/material';
import FavoriteBorderIcon from '@mui/icons-material/FavoriteBorder';
import FavoriteIcon from '@mui/icons-material/Favorite';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link as RouterLink, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { bookingsApi, customersApi, requestsApi } from '@/api/endpoints';
import { newIdempotencyKey } from '@/api/client';
import type { TechnicianSuggestionDto } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingScreen } from '@/components/LoadingScreen';
import { ErrorState } from '@/components/ErrorState';
import { StatusChip } from '@/components/StatusChip';
import { ImageGallery } from '@/components/ImageGallery';
import { CooldownButton } from '@/components/CooldownButton';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { AppointmentPicker } from '@/components/AppointmentPicker';
import { toApiError } from '@/api/errors';
import { RatingStars } from '@/components/RatingStars';
import { QuoteBreakdown } from '@/pages/shared/QuoteBreakdown';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatPercent, pickName } from '@/i18n/format';

function SuggestionCard({ suggestion, onBook, disabled, isFavorite, onToggleFavorite }: { suggestion: TechnicianSuggestionDto; onBook: () => Promise<unknown>; disabled: boolean; isFavorite: boolean; onToggleFavorite: () => void }) {
  const { t } = useTranslation();
  return (
    <Card sx={{ height: '100%' }}>
      <CardContent>
        <Stack direction="row" spacing={1.5} alignItems="flex-start">
          <Avatar sx={{ bgcolor: 'primary.main' }}>{suggestion.displayName?.charAt(0)}</Avatar>
          <Box sx={{ flex: 1, minWidth: 0 }}>
            <Stack direction="row" justifyContent="space-between" alignItems="center">
              <Typography variant="h5" noWrap>
                {suggestion.displayName}
              </Typography>
              <Tooltip title={isFavorite ? t('favorites.remove') : t('favorites.add')}>
                <IconButton size="small" onClick={onToggleFavorite} aria-label={isFavorite ? t('favorites.remove') : t('favorites.add')}>
                  {isFavorite ? <FavoriteIcon color="secondary" fontSize="small" /> : <FavoriteBorderIcon fontSize="small" />}
                </IconButton>
              </Tooltip>
            </Stack>
            <RatingStars value={suggestion.averageRating} count={suggestion.ratingCount} />
            <Typography variant="caption" color="text.secondary">
              {t('technician.yearsShort', { count: suggestion.yearsOfExperience })} · {t('suggestions.activeJobs', { count: suggestion.activeBookings })}
            </Typography>
            {suggestion.bio && (
              <Typography variant="body2" sx={{ mt: 1, display: '-webkit-box', WebkitLineClamp: 3, WebkitBoxOrient: 'vertical', overflow: 'hidden' }}>
                {suggestion.bio}
              </Typography>
            )}
            <Stack direction="row" spacing={0.5} useFlexGap flexWrap="wrap" sx={{ mt: 1 }}>
              {suggestion.coversArea && <Chip size="small" label={t('suggestions.coversArea')} color="success" variant="outlined" />}
              {suggestion.isAvailableNow && <Chip size="small" label={t('suggestions.availableNow')} color="info" variant="outlined" />}
              {suggestion.isFavorite && <Chip size="small" label={t('favorites.favorite')} color="secondary" variant="outlined" />}
            </Stack>
          </Box>
        </Stack>
        <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mt: 2 }}>
          <Typography variant="caption" color="text.secondary">
            {t('suggestions.matchScore', { score: suggestion.matchScore })}
          </Typography>
          <CooldownButton variant="contained" size="small" disabled={disabled} onAction={onBook}>
            {t('suggestions.book')}
          </CooldownButton>
        </Stack>
      </CardContent>
    </Card>
  );
}

export function RequestDetailPage() {
  const { t } = useTranslation();
  const { id } = useParams();
  const requestId = Number(id);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const { enqueueSnackbar } = useSnackbar();
  const [cancelOpen, setCancelOpen] = useState(false);
  // A fresh idempotency key per request page; if the first booking click fails on the network, the retry replays safely.
  const [bookingKey, setBookingKey] = useState(() => newIdempotencyKey());

  const { data: request, isLoading, error, refetch } = useQuery({ queryKey: ['request', requestId], queryFn: () => requestsApi.get(requestId), enabled: Number.isFinite(requestId) });
  const canBook = request?.status === 'Open';
  const { data: suggestions = [], isLoading: loadingSuggestions } = useQuery({ queryKey: ['request', requestId, 'suggestions'], queryFn: () => requestsApi.suggestions(requestId), enabled: Boolean(canBook) });
  const { data: favorites = [] } = useQuery({ queryKey: ['favorites'], queryFn: customersApi.favorites });

  const book = useMutation({
    mutationFn: (technicianId: number) => bookingsApi.create(requestId, technicianId, bookingKey),
    onSuccess: (booking) => {
      setBookingKey(newIdempotencyKey());
      void queryClient.invalidateQueries({ queryKey: ['request', requestId] });
      enqueueSnackbar(t('bookings.created'), { variant: 'success' });
      navigate(`/customer/bookings/${booking.id}`);
    },
    onError: handleError,
  });
  const cancel = useMutation({ mutationFn: () => requestsApi.cancel(requestId), onSuccess: () => { setCancelOpen(false); void refetch(); }, onError: handleError });
  const [rescheduleOpen, setRescheduleOpen] = useState(false);
  const [scheduleError, setScheduleError] = useState<string | null>(null);
  const reschedule = useMutation({
    mutationFn: (preferredDate: string) => requestsApi.reschedule(requestId, preferredDate),
    onSuccess: () => {
      setRescheduleOpen(false);
      setScheduleError(null);
      enqueueSnackbar(t('requests.schedule.rescheduled'), { variant: 'success' });
      void refetch();
      void queryClient.invalidateQueries({ queryKey: ['bookings'] });
    },
    onError: (e) => {
      const api = toApiError(e);
      if (api.code === 'INVALID_SCHEDULE' || api.code === 'SCHEDULE_CONFLICT') {
        const next = typeof api.data.nextAvailable === 'string' ? api.data.nextAvailable.replace('T', ' ') : null;
        setScheduleError(api.data.reason === 'PAST' && next ? t('requests.schedule.past', { next }) : t(`errors.${api.code}`));
        return;
      }
      handleError(e);
    },
  });
  const reanalyze = useMutation({ mutationFn: () => requestsApi.reanalyze(requestId), onSuccess: () => void refetch(), onError: handleError });
  const toggleFavorite = useMutation({
    mutationFn: (technicianId: number) => (favorites.some((f) => f.technicianId === technicianId) ? customersApi.removeFavorite(technicianId) : customersApi.addFavorite(technicianId)),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['favorites'] }),
    onError: handleError,
  });

  if (isLoading) return <LoadingScreen />;
  if (error || !request) return <ErrorState error={error} onRetry={() => void refetch()} />;
  const ai = request.aiAnalysis;

  return (
    <>
      <PageHeader
        title={`${t('requests.request')} #${request.id}`}
        subtitle={pickName(request.service?.nameAr, request.service?.nameEn)}
        actions={
          <>
            <StatusChip kind="request" value={request.status} size="medium" />
            {request.status === 'Open' && (
              <Button color="error" variant="outlined" onClick={() => setCancelOpen(true)}>
                {t('requests.cancel')}
              </Button>
            )}
          </>
        }
      />
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 8 }}>
          <Card sx={{ mb: 3 }}>
            <CardContent>
              <Typography variant="h4" sx={{ mb: 1 }}>
                {t('requests.details')}
              </Typography>
              <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', mb: 2 }}>
                {request.description}
              </Typography>
              <Grid container spacing={1}>
                <Grid size={{ xs: 12, sm: 6 }}>
                  <Typography variant="caption" color="text.secondary">
                    {t('location.address')}
                  </Typography>
                  <Typography variant="body2">
                    {request.address}
                    <br />
                    {pickName(request.governorate?.nameAr, request.governorate?.nameEn)} – {pickName(request.area?.nameAr, request.area?.nameEn)}
                  </Typography>
                </Grid>
                <Grid size={{ xs: 12, sm: 6 }}>
                  <Typography variant="caption" color="text.secondary">
                    {t('requests.preferredDate')}
                  </Typography>
                  <Typography variant="body2">
                    {formatDateTime(request.preferredDate)}
                    {request.isUrgent ? ` · ${t('requests.urgent')}` : ''}
                  </Typography>
                  {(request.status === 'Open' || request.status === 'Booked') && (
                    <Button size="small" onClick={() => setRescheduleOpen(true)} sx={{ mt: 0.5 }}>
                      {t('requests.schedule.reschedule')}
                    </Button>
                  )}
                </Grid>
              </Grid>
              {(request.images?.length ?? 0) > 0 && (
                <Box sx={{ mt: 2 }}>
                  <Typography variant="caption" color="text.secondary">
                    {t('requests.photos')}
                  </Typography>
                  <ImageGallery urls={(request.images ?? []).map((i) => i.url ?? '')} altPrefix={t('requests.photo')} />
                </Box>
              )}
            </CardContent>
          </Card>

          {canBook && (
            <>
              <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1.5 }}>
                <Typography variant="h3">{t('suggestions.title')}</Typography>
                <Typography variant="caption" color="text.secondary">
                  {t('suggestions.subtitle')}
                </Typography>
              </Stack>
              {loadingSuggestions && <LoadingScreen />}
              {!loadingSuggestions && suggestions.length === 0 && <Alert severity="info">{t('suggestions.none')}</Alert>}
              <Grid container spacing={2}>
                {suggestions.map((s) => (
                  <Grid key={s.id} size={{ xs: 12, sm: 6 }}>
                    <SuggestionCard
                      suggestion={s}
                      disabled={book.isPending}
                      onBook={() => book.mutateAsync(s.id).catch(() => undefined)}
                      isFavorite={favorites.some((f) => f.technicianId === s.id)}
                      onToggleFavorite={() => toggleFavorite.mutate(s.id)}
                    />
                  </Grid>
                ))}
              </Grid>
            </>
          )}

          {(request.bookings?.length ?? 0) > 0 && (
            <Card sx={{ mt: 3 }}>
              <CardContent>
                <Typography variant="h4" sx={{ mb: 1 }}>
                  {t('nav.bookings')}
                </Typography>
                <Stack divider={<Divider />} spacing={1}>
                  {request.bookings?.map((b) => (
                    <Stack key={b.id} direction="row" justifyContent="space-between" alignItems="center">
                      <Typography variant="body2">
                        #{b.id} · {b.technician?.displayName} · {formatDateTime(b.createdAt)}
                      </Typography>
                      <Stack direction="row" spacing={1} alignItems="center">
                        <StatusChip kind="booking" value={b.status} />
                        <Button component={RouterLink} to={`/customer/bookings/${b.id}`} size="small">
                          {t('common.open')}
                        </Button>
                      </Stack>
                    </Stack>
                  ))}
                </Stack>
              </CardContent>
            </Card>
          )}
        </Grid>
        <Grid size={{ xs: 12, md: 4 }}>
          <Card sx={{ mb: 3 }}>
            <CardContent>
              <Typography variant="h4" sx={{ mb: 1.5 }}>
                {t('pricing.estimate')}
              </Typography>
              <QuoteBreakdown quote={request.estimatedQuote} />
            </CardContent>
          </Card>
          <Card>
            <CardContent>
              <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
                <Typography variant="h4">{t('ai.title')}</Typography>
                <Button size="small" onClick={() => reanalyze.mutate()} disabled={reanalyze.isPending}>
                  {t('ai.rerun')}
                </Button>
              </Stack>
              {!ai || ai.status !== 'Completed' ? (
                <Alert severity="info">{t('ai.unavailable')}</Alert>
              ) : (
                <Stack spacing={1}>
                  <Typography variant="body2">
                    {t('ai.predictedCategory')}: <strong>{pickName(ai.predictedCategoryNameAr, ai.predictedCategoryNameEn) || t('ai.unknown')}</strong> ({formatPercent(ai.confidence)})
                  </Typography>
                  {!ai.matchesSelectedCategory && ai.predictedCategoryId && <Alert severity="warning">{t('ai.mismatch')}</Alert>}
                  {ai.aiSummary && <Typography variant="body2" color="text.secondary">{ai.aiSummary}</Typography>}
                  {(ai.clarificationQuestions?.length ?? 0) > 0 && (
                    <Box>
                      <Typography variant="caption" color="text.secondary">
                        {t('ai.questions')}
                      </Typography>
                      <ul style={{ margin: 0, paddingInlineStart: 18 }}>
                        {ai.clarificationQuestions?.map((q) => (
                          <li key={q}>
                            <Typography variant="body2">{q}</Typography>
                          </li>
                        ))}
                      </ul>
                    </Box>
                  )}
                  <Typography variant="caption" color="text.secondary">
                    {t('ai.disclaimer', { provider: ai.provider })}
                  </Typography>
                </Stack>
              )}
            </CardContent>
          </Card>
        </Grid>
      </Grid>
      <RescheduleDialog open={rescheduleOpen} current={request.preferredDate} onClose={() => setRescheduleOpen(false)} onSubmit={(iso) => reschedule.mutateAsync(iso)} error={scheduleError} />
      <ConfirmDialog open={cancelOpen} title={t('requests.cancelTitle')} description={t('requests.cancelDescription')} destructive confirmLabel={t('requests.cancel')} onClose={() => setCancelOpen(false)} onConfirm={() => cancel.mutateAsync()} />
    </>
  );
}

export default RequestDetailPage;

/** Customer reschedule (REQUESTED/ACCEPTED only — the server refuses once the technician is on the way). */
function RescheduleDialog({ open, current, error, onClose, onSubmit }: { open: boolean; current: string; error: string | null; onClose: () => void; onSubmit: (isoUtc: string) => Promise<unknown> }) {
  const { t } = useTranslation();
  const [value, setValue] = useState('');
  const [busy, setBusy] = useState(false);
  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="sm">
      <DialogTitle>{t('requests.schedule.reschedule')}</DialogTitle>
      <DialogContent>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>{t('requests.preferredDate')}: {formatDateTime(current)}</Typography>
        <AppointmentPicker value={value} onChange={setValue} error={Boolean(error)} helperText={error ?? undefined} />
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <Button variant="contained" disabled={!value || busy} onClick={() => { setBusy(true); onSubmit(value).catch(() => undefined).finally(() => setBusy(false)); }}>
          {t('common.save')}
        </Button>
      </DialogActions>
    </Dialog>
  );
}

