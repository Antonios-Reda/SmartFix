import { Alert, Button, Grid2 as Grid, Stack, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { Link as RouterLink, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { techniciansApi } from '@/api/endpoints';
import { PageHeader } from '@/components/PageHeader';
import { LoadingScreen } from '@/components/LoadingScreen';
import { ErrorState } from '@/components/ErrorState';
import { StatusChip } from '@/components/StatusChip';
import { StatCard } from '@/pages/shared/StatCard';
import { BookingsTable } from '@/pages/shared/BookingsTable';
import { useAuth } from '@/auth/AuthContext';
import { formatMoney, formatNumber } from '@/i18n/format';

export function TechnicianDashboardPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const navigate = useNavigate();
  const { data, isLoading, error, refetch } = useQuery({ queryKey: ['technician', 'dashboard'], queryFn: techniciansApi.dashboard });
  if (isLoading) return <LoadingScreen />;
  if (error || !data) return <ErrorState error={error} onRetry={() => void refetch()} />;
  return (
    <>
      <PageHeader title={t('dashboard.welcome', { name: user?.fullName ?? '' })} subtitle={t('dashboard.technicianSubtitle')} actions={<StatusChip kind="verification" value={data.verificationStatus} size="medium" />} />
      {data.isBlockedFromNewJobs && (
        <Alert severity="warning" sx={{ mb: 3 }} action={<Button color="inherit" size="small" component={RouterLink} to="/technician/earnings?tab=commission">{t('earnings.tabCommission')}</Button>}>
          {t('earnings.blockedBanner', { amount: formatMoney(data.outstandingCommission, data.payouts.currency ?? 'EGP') })}
        </Alert>
      )}
      {data.verificationStatus !== 'Verified' && (
        <Alert
          severity={data.verificationStatus === 'Rejected' ? 'error' : 'warning'}
          sx={{ mb: 3 }}
          action={
            <Button color="inherit" size="small" component={RouterLink} to="/technician/verification">
              {t('verification.open')}
            </Button>
          }
        >
          {t(`verification.banner.${data.verificationStatus}`)}
          {data.verificationNote && ` — ${data.verificationNote}`}
        </Alert>
      )}
      {!data.profileComplete && (
        <Alert severity="info" sx={{ mb: 3 }} action={<Button color="inherit" size="small" component={RouterLink} to="/technician/profile">{t('nav.profile')}</Button>}>
          {t('dashboard.profileIncomplete')}
        </Alert>
      )}
      <Grid container spacing={2} sx={{ mb: 3 }}>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.pendingRequests')} value={formatNumber(data.pendingRequests)} onClick={() => navigate('/technician/bookings?status=REQUESTED')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.activeBookings')} value={`${formatNumber(data.activeBookings)} / ${formatNumber(data.maxActiveBookings)}`} onClick={() => navigate('/technician/bookings')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.completedBookings')} value={formatNumber(data.completedBookings)} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.rating')} value={data.ratingCount > 0 ? `${formatNumber(data.averageRating, 1)} (${formatNumber(data.ratingCount)})` : '—'} onClick={() => navigate('/technician/reviews')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('earnings.heldPayout')} value={formatMoney(data.payouts.heldPayout, data.payouts.currency ?? 'EGP')} onClick={() => navigate('/technician/earnings')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('earnings.availablePayout')} value={formatMoney(data.payouts.availablePayout, data.payouts.currency ?? 'EGP')} onClick={() => navigate('/technician/earnings')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('earnings.paidPayout')} value={formatMoney(data.payouts.paidPayout, data.payouts.currency ?? 'EGP')} onClick={() => navigate('/technician/earnings')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('earnings.outstanding')} value={formatMoney(data.outstandingCommission, data.payouts.currency ?? 'EGP')} onClick={() => navigate('/technician/earnings?tab=commission')} />
        </Grid>
      </Grid>
      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1.5 }}>
        <Typography variant="h3">{t('dashboard.recentBookings')}</Typography>
        <Button component={RouterLink} to="/technician/bookings" size="small">
          {t('common.viewAll')}
        </Button>
      </Stack>
      <BookingsTable items={data.recentBookings ?? []} role="Technician" />
    </>
  );
}

export default TechnicianDashboardPage;
