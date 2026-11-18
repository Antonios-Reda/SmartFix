import { Alert, Box, Button, Card, CardContent, CardHeader, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, Grid, Stack, TextField, Typography } from '@mui/material';
import PhoneIcon from '@mui/icons-material/Phone';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink, useParams } from 'react-router-dom';
import { bookingsApi } from '@/api/endpoints';
import type { BookingDetailDto, BookingStatus, UserRole } from '@/api/types';
import { useAuth, homePathFor } from '@/auth/AuthContext';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { StatusChip } from '@/components/StatusChip';
import { CooldownButton } from '@/components/CooldownButton';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { ImageGallery } from '@/components/ImageGallery';
import { BookingChatPanel } from '@/components/chat/BookingChatPanel';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { useSignalR } from '@/hooks/useSignalR';
import { localized, formatDateTime, formatMoney } from '@/i18n/format';
import { QuoteBreakdown } from '@/pages/shared/QuoteBreakdown';
import { BookingTimeline } from './BookingTimeline';
import { WorkPhotosSection } from './WorkPhotosSection';
import { TrackingSection } from './TrackingSection';
import { PaymentSection } from './PaymentSection';
import { ReviewSection } from './ReviewSection';
import { ComplaintSection } from './ComplaintSection';

const TECH_TRANSITIONS: BookingStatus[] = ['ON_THE_WAY', 'ARRIVED', 'IN_PROGRESS', 'COMPLETED'];
const CHAT_STATUSES: BookingStatus[] = ['ACCEPTED', 'ON_THE_WAY', 'ARRIVED', 'IN_PROGRESS', 'COMPLETED'];

function ReasonDialog({ open, title, label, onClose, onConfirm, destructive }: { open: boolean; title: string; label: string; onClose: () => void; onConfirm: (reason: string) => Promise<unknown>; destructive?: boolean }) {
  const { t } = useTranslation();
  const [reason, setReason] = useState('');
  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        <TextField autoFocus fullWidth multiline minRows={2} label={label} value={reason} onChange={(e) => setReason(e.target.value)} inputProps={{ maxLength: 500 }} sx={{ mt: 1 }} />
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.back')}</Button>
        <CooldownButton variant="contained" color={destructive ? 'error' : 'primary'} onAction={() => onConfirm(reason.trim()).then(() => setReason('')).catch(() => undefined)}>
          {t('common.confirm')}
        </CooldownButton>
      </DialogActions>
    </Dialog>
  );
}

/**
 * Shared booking detail page used by all three portals. Available actions come from the server
 * (`allowedTransitions`, `canClose`, payment/review/complaint state) and are additionally gated by role.
 */
export function BookingDetailPage() {
  const { id } = useParams();
  const bookingId = Number(id);
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const role = (user?.role ?? 'Customer') as UserRole;
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [cancelOpen, setCancelOpen] = useState(false);
  const [declineOpen, setDeclineOpen] = useState(false);
  const [acceptOpen, setAcceptOpen] = useState(false);
  const [closeOpen, setCloseOpen] = useState(false);

  const query = useQuery({ queryKey: ['booking', bookingId], queryFn: () => bookingsApi.get(bookingId), enabled: Number.isFinite(bookingId) });
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['booking', bookingId] });
    void queryClient.invalidateQueries({ queryKey: ['bookings'] });
    void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
  };

  // Live updates: any status/payment change pushed by the server refreshes this page.
  useSignalR('/hubs/notifications', { BookingUpdated: (payload: { bookingId?: number }) => { if (!payload || payload.bookingId === bookingId) refresh(); } }, Number.isFinite(bookingId));

  const onSuccess = (data: BookingDetailDto) => {
    queryClient.setQueryData(['booking', bookingId], data);
    refresh();
  };
  const accept = useMutation({ mutationFn: () => bookingsApi.accept(bookingId), onSuccess: (d) => { onSuccess(d); setAcceptOpen(false); }, onError: handleError });
  const decline = useMutation({ mutationFn: (reason: string) => bookingsApi.decline(bookingId, reason), onSuccess: (d) => { onSuccess(d); setDeclineOpen(false); }, onError: handleError });
  const cancel = useMutation({ mutationFn: (reason: string) => bookingsApi.cancel(bookingId, reason), onSuccess: (d) => { onSuccess(d); setCancelOpen(false); }, onError: handleError });
  const setStatus = useMutation({ mutationFn: (status: BookingStatus) => bookingsApi.setStatus(bookingId, status), onSuccess, onError: handleError });
  const close = useMutation({ mutationFn: () => bookingsApi.close(bookingId), onSuccess: (d) => { onSuccess(d); setCloseOpen(false); }, onError: handleError });

  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const booking = query.data;
  const allowed = booking.allowedTransitions ?? [];
  const isTechnician = role === 'Technician';
  const isCustomer = role === 'Customer';
  const isAdmin = role === 'Admin';
  const counterpart = isTechnician ? booking.customer : booking.technician;
  const nextTech = TECH_TRANSITIONS.filter((s) => allowed.includes(s));
  const canCancel = isCustomer && allowed.includes('CANCELLED');
  const chatEnabled = CHAT_STATUSES.includes(booking.status);
  const home = homePathFor(role);
  const nextStatusHint = (s: BookingStatus) => (s === 'IN_PROGRESS' ? t('photos.beforeRequired') : s === 'COMPLETED' ? t('photos.afterRequired') : undefined);

  return (
    <Box>
      <PageHeader
        title={`${t('bookings.booking')} #${booking.id}`}
        subtitle={`${localized(booking.serviceNameAr, booking.serviceNameEn, i18n.language)} · ${localized(booking.categoryNameAr, booking.categoryNameEn, i18n.language)}`}
        actions={
          <Stack direction="row" spacing={1} alignItems="center">
            <StatusChip kind="booking" value={booking.status} />
            {booking.quote?.isUrgent && <Chip size="small" color="warning" label={t('requests.urgent')} />}
          </Stack>
        }
      />

      {/* Action bar */}
      <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap" sx={{ mb: 3 }}>
        {isTechnician && booking.status === 'REQUESTED' && (
          <>
            <CooldownButton variant="contained" onAction={async () => setAcceptOpen(true)}>
              {t('bookings.accept')}
            </CooldownButton>
            <Button variant="outlined" color="error" onClick={() => setDeclineOpen(true)}>
              {t('bookings.decline')}
            </Button>
          </>
        )}
        {isTechnician &&
          nextTech.map((s) => {
            // The server reports why the next step would be refused by the payment gate (cash not confirmed / transfer not verified).
            const blocked = Boolean(booking.nextStepBlockedCode) && s !== 'DECLINED' && s !== 'CANCELLED';
            return (
              <Stack key={s} spacing={0.5}>
                <CooldownButton variant="contained" disabled={blocked} onAction={() => setStatus.mutateAsync(s).catch(() => undefined)}>
                  {t(`bookings.markAs.${s}`)}
                </CooldownButton>
                {blocked ? (
                  <Typography variant="caption" color="warning.main">
                    {t(`payments.blocked.${booking.nextStepBlockedCode}`, { defaultValue: t(`errors.${booking.nextStepBlockedCode}`) })}
                  </Typography>
                ) : (
                  nextStatusHint(s) && (
                    <Typography variant="caption" color="text.secondary">
                      {nextStatusHint(s)}
                    </Typography>
                  )
                )}
              </Stack>
            );
          })}
        {canCancel && (
          <Button variant="outlined" color="error" onClick={() => setCancelOpen(true)}>
            {t('bookings.cancel')}
          </Button>
        )}
        {isAdmin && booking.status === 'COMPLETED' && (
          <Stack spacing={0.5}>
            <Button variant="contained" disabled={!booking.canClose} onClick={() => setCloseOpen(true)}>
              {t('bookings.close')}
            </Button>
            {!booking.canClose && (
              <Typography variant="caption" color="text.secondary">
                {t('bookings.closeRequirements')}
              </Typography>
            )}
          </Stack>
        )}
        {isCustomer && (
          <Button component={RouterLink} to={`${home}/requests/${booking.serviceRequestId}`}>
            {t('requests.request')} #{booking.serviceRequestId}
          </Button>
        )}
      </Stack>

      {isTechnician && booking.status === 'REQUESTED' && <Alert severity="info" sx={{ mb: 2 }}>{t('bookings.requestedHint')}</Alert>}
      {isCustomer && booking.status === 'REQUESTED' && <Alert severity="info" sx={{ mb: 2 }}>{t('bookings.waitingTechnician')}</Alert>}

      <Grid container spacing={3}>
        <Grid item xs={12} md={7}>
          <Stack spacing={3}>
            <Card>
              <CardHeader title={t('bookings.details')} />
              <CardContent>
                <Stack spacing={1.5}>
                  <Stack direction="row" spacing={2} alignItems="center">
                    <Box sx={{ flex: 1 }}>
                      <Typography variant="caption" color="text.secondary">
                        {isTechnician ? t('roles.Customer') : t('roles.Technician')}
                      </Typography>
                      <Typography variant="body1" fontWeight={600}>
                        {counterpart?.displayName ?? '—'}
                      </Typography>
                      {counterpart?.phone && (
                        <Stack direction="row" spacing={0.5} alignItems="center">
                          <PhoneIcon fontSize="inherit" />
                          <Typography variant="body2" component="a" href={`tel:${counterpart.phone}`} sx={{ direction: 'ltr', unicodeBidi: 'embed' }}>
                            {counterpart.phone}
                          </Typography>
                        </Stack>
                      )}
                      {!counterpart?.phone && !isAdmin && (
                        <Typography variant="caption" color="text.secondary">
                          {t('bookings.contactAfterAccept')}
                        </Typography>
                      )}
                    </Box>
                    {isAdmin && (
                      <Box sx={{ flex: 1 }}>
                        <Typography variant="caption" color="text.secondary">
                          {t('roles.Customer')}
                        </Typography>
                        <Typography variant="body1" fontWeight={600}>
                          {booking.customer?.displayName}
                        </Typography>
                        <Typography variant="body2">{booking.customer?.phone}</Typography>
                      </Box>
                    )}
                  </Stack>
                  <Divider />
                  <Typography variant="body2">
                    <strong>{t('bookings.preferredDate')}:</strong> {formatDateTime(booking.preferredDate)}
                  </Typography>
                  <Typography variant="body2">
                    <strong>{t('location.address')}:</strong> {booking.address} — {localized(booking.areaNameAr, booking.areaNameEn, i18n.language)}, {localized(booking.governorateNameAr, booking.governorateNameEn, i18n.language)}
                  </Typography>
                  {booking.description && (
                    <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap' }}>
                      <strong>{t('requests.description')}:</strong> {booking.description}
                    </Typography>
                  )}
                  {(booking.requestImages?.length ?? 0) > 0 && <ImageGallery urls={(booking.requestImages ?? []).map((i) => i.url ?? '')} altPrefix={t('requests.photo')} />}
                </Stack>
              </CardContent>
            </Card>

            {(booking.status === 'ON_THE_WAY' || booking.trackingConsentAt) && (
              <Card>
                <CardHeader title={t('tracking.title')} />
                <CardContent>
                  <TrackingSection booking={booking} role={role} onChanged={refresh} />
                </CardContent>
              </Card>
            )}

            <Card>
              <CardHeader title={t('photos.title')} subheader={t('photos.subtitle')} />
              <CardContent>
                <WorkPhotosSection booking={booking} canUpload={isTechnician} onChanged={refresh} />
              </CardContent>
            </Card>

            {chatEnabled || booking.status === 'CLOSED' ? (
              <Card>
                <CardHeader title={t('chat.title')} subheader={chatEnabled ? undefined : t('chat.readOnly')} />
                <CardContent>
                  <BookingChatPanel bookingId={booking.id} role={role} readOnly={!chatEnabled || isAdmin} />
                </CardContent>
              </Card>
            ) : null}
          </Stack>
        </Grid>

        <Grid item xs={12} md={5}>
          <Stack spacing={3}>
            <Card>
              <CardHeader title={t('bookings.timeline')} />
              <CardContent>
                <BookingTimeline booking={booking} />
              </CardContent>
            </Card>
            <Card>
              <CardHeader title={t('pricing.estimate')} subheader={`${t('bookings.total')}: ${formatMoney(booking.quote?.totalAmount ?? 0, booking.quote?.currency ?? 'EGP')}`} />
              <CardContent>
                <QuoteBreakdown quote={booking.quote} showCommission={isTechnician || isAdmin} />
              </CardContent>
            </Card>
            {booking.status !== 'REQUESTED' && booking.status !== 'DECLINED' && (
              <Card>
                <CardHeader title={t('payments.title')} />
                <CardContent>
                  <PaymentSection booking={booking} role={role} onChanged={refresh} />
                </CardContent>
              </Card>
            )}
            {['COMPLETED', 'CLOSED'].includes(booking.status) && (
              <Card>
                <CardHeader title={t('reviews.title')} />
                <CardContent>
                  <ReviewSection booking={booking} role={role} onChanged={refresh} />
                </CardContent>
              </Card>
            )}
            {!['REQUESTED', 'DECLINED'].includes(booking.status) && (
              <Card>
                <CardHeader title={t('complaints.title')} />
                <CardContent>
                  <ComplaintSection booking={booking} role={role} onChanged={refresh} />
                </CardContent>
              </Card>
            )}
          </Stack>
        </Grid>
      </Grid>

      <ConfirmDialog open={acceptOpen} title={t('bookings.acceptTitle')} description={t('bookings.acceptDescription')} confirmLabel={t('bookings.accept')} onClose={() => setAcceptOpen(false)} onConfirm={() => accept.mutateAsync().catch(() => undefined)} />
      <ConfirmDialog open={closeOpen} title={t('bookings.closeTitle')} description={t('bookings.closeDescription')} confirmLabel={t('bookings.close')} onClose={() => setCloseOpen(false)} onConfirm={() => close.mutateAsync().catch(() => undefined)} />
      <ReasonDialog open={declineOpen} title={t('bookings.declineTitle')} label={t('bookings.reason')} destructive onClose={() => setDeclineOpen(false)} onConfirm={(r) => decline.mutateAsync(r)} />
      <ReasonDialog open={cancelOpen} title={t('bookings.cancelTitle')} label={t('bookings.reason')} destructive onClose={() => setCancelOpen(false)} onConfirm={(r) => cancel.mutateAsync(r)} />
    </Box>
  );
}

export default BookingDetailPage;
