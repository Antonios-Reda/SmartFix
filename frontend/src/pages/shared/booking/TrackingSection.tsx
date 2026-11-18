import { Alert, Box, Chip, Stack, Switch, FormControlLabel, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { bookingsApi } from '@/api/endpoints';
import type { BookingDetailDto, LocationUpdateDto, TrackingSnapshotDto, UserRole } from '@/api/types';
import { TrackingMap } from '@/components/map/TrackingMap';
import { useSignalR } from '@/hooks/useSignalR';
import { useLocationSharing } from '@/hooks/useLocationSharing';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatNumber, formatRelative } from '@/i18n/format';

/**
 * Customer/admin: live map fed by the tracking hub. Technician: consent switch + real GPS sharing.
 * Only active while the booking is ON_THE_WAY (server-enforced).
 */
export function TrackingSection({ booking, role, onChanged }: { booking: BookingDetailDto; role: UserRole; onChanged: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const active = booking.status === 'ON_THE_WAY';
  const isTechnician = role === 'Technician';

  const { data: snapshot } = useQuery({ queryKey: ['booking', booking.id, 'tracking'], queryFn: () => bookingsApi.tracking(booking.id), enabled: active, refetchInterval: active ? 30_000 : false });

  useSignalR(
    '/hubs/tracking',
    {
      LocationUpdated: (update: LocationUpdateDto) => {
        if (update.bookingId !== booking.id) return;
        queryClient.setQueryData<TrackingSnapshotDto>(['booking', booking.id, 'tracking'], (old) => (old ? { ...old, lastLocation: update, trackingActive: true } : old));
        void queryClient.invalidateQueries({ queryKey: ['booking', booking.id, 'tracking'] });
      },
      TrackingStateChanged: () => {
        void queryClient.invalidateQueries({ queryKey: ['booking', booking.id, 'tracking'] });
        onChanged();
      },
    },
    active && !isTechnician,
    async (connection) => {
      await connection.invoke('JoinTracking', booking.id);
    },
  );

  const consent = useMutation({ mutationFn: (enabled: boolean) => bookingsApi.trackingConsent(booking.id, enabled), onSuccess: onChanged, onError: handleError });
  const sharing = useLocationSharing(booking.id, isTechnician && active && booking.trackingActive);

  if (!active && !booking.trackingConsentAt) return null;
  const destination = booking.latitude != null && booking.longitude != null ? { lat: booking.latitude, lng: booking.longitude } : null;
  const technicianPos = snapshot?.lastLocation ? { lat: snapshot.lastLocation.latitude, lng: snapshot.lastLocation.longitude } : null;

  return (
    <Stack spacing={2}>
      {isTechnician && active && (
        <Box>
          <FormControlLabel
            control={<Switch checked={booking.trackingActive} onChange={(e) => consent.mutate(e.target.checked)} disabled={consent.isPending} />}
            label={t('tracking.shareMyLocation')}
          />
          <Typography variant="caption" color="text.secondary" sx={{ display: 'block' }}>
            {t('tracking.consentNotice')}
          </Typography>
          {booking.trackingActive && (
            <Stack direction="row" spacing={1} alignItems="center" sx={{ mt: 1 }} useFlexGap flexWrap="wrap">
              <Chip size="small" color={sharing.state === 'sharing' ? 'success' : sharing.state === 'denied' || sharing.state === 'error' ? 'error' : 'default'} label={t(`tracking.sharing.${sharing.state}`)} />
              {sharing.lastSentAt && (
                <Typography variant="caption" color="text.secondary">
                  {t('tracking.lastSent', { when: formatRelative(sharing.lastSentAt), count: sharing.updatesSent })}
                </Typography>
              )}
              {sharing.lastError && <Chip size="small" variant="outlined" color="warning" label={t(`errors.${sharing.lastError}`, { defaultValue: sharing.lastError })} />}
            </Stack>
          )}
          {sharing.state === 'denied' && <Alert severity="warning" sx={{ mt: 1 }}>{t('tracking.permissionDenied')}</Alert>}
        </Box>
      )}
      {!isTechnician && active && !booking.trackingActive && <Alert severity="info">{t('tracking.waitingForConsent')}</Alert>}
      {(technicianPos || destination) && <TrackingMap destination={destination} technician={technicianPos} />}
      {snapshot && snapshot.lastLocation && (
        <Stack direction="row" spacing={2} useFlexGap flexWrap="wrap">
          <Typography variant="body2">
            {t('tracking.distance')}: <strong>{snapshot.distanceKm != null ? `${formatNumber(snapshot.distanceKm, 1)} ${t('units.km')}` : '—'}</strong>
          </Typography>
          <Typography variant="body2">
            {t('tracking.eta')}: <strong>{snapshot.etaMinutes != null ? t('tracking.etaValue', { minutes: Math.round(snapshot.etaMinutes) }) : '—'}</strong>
            <Typography component="span" variant="caption" color="text.secondary">
              {' '}
              ({t('tracking.etaEstimateNote', { speed: formatNumber(snapshot.averageSpeedKmh) })})
            </Typography>
          </Typography>
          <Typography variant="caption" color="text.secondary">
            {t('tracking.updated', { when: formatRelative(snapshot.lastLocation.recordedAt) })}
          </Typography>
        </Stack>
      )}
    </Stack>
  );
}
