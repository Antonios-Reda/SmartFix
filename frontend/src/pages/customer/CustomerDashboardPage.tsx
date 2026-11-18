import { Button, Grid2 as Grid, Stack, Typography } from '@mui/material';
import AddCircleOutlineIcon from '@mui/icons-material/AddCircleOutline';
import { useQuery } from '@tanstack/react-query';
import { Link as RouterLink, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { customersApi } from '@/api/endpoints';
import { PageHeader } from '@/components/PageHeader';
import { LoadingScreen } from '@/components/LoadingScreen';
import { ErrorState } from '@/components/ErrorState';
import { StatCard } from '@/pages/shared/StatCard';
import { BookingsTable } from '@/pages/shared/BookingsTable';
import { useAuth } from '@/auth/AuthContext';
import { formatNumber } from '@/i18n/format';

export function CustomerDashboardPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const navigate = useNavigate();
  const { data, isLoading, error, refetch } = useQuery({ queryKey: ['customer', 'dashboard'], queryFn: customersApi.dashboard });
  if (isLoading) return <LoadingScreen />;
  if (error || !data) return <ErrorState error={error} onRetry={() => void refetch()} />;
  return (
    <>
      <PageHeader
        title={t('dashboard.welcome', { name: user?.fullName ?? '' })}
        subtitle={t('dashboard.customerSubtitle')}
        actions={
          <Button component={RouterLink} to="/customer/requests/new" variant="contained" startIcon={<AddCircleOutlineIcon />}>
            {t('nav.newRequest')}
          </Button>
        }
      />
      <Grid container spacing={2} sx={{ mb: 3 }}>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.openRequests')} value={formatNumber(data.openRequests)} onClick={() => navigate('/customer/requests')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.activeBookings')} value={formatNumber(data.activeBookings)} onClick={() => navigate('/customer/bookings')} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.completedBookings')} value={formatNumber(data.completedBookings)} />
        </Grid>
        <Grid size={{ xs: 6, md: 3 }}>
          <StatCard label={t('dashboard.pendingPayments')} value={formatNumber(data.pendingPayments)} />
        </Grid>
      </Grid>
      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1.5 }}>
        <Typography variant="h3">{t('dashboard.recentBookings')}</Typography>
        <Button component={RouterLink} to="/customer/bookings" size="small">
          {t('common.viewAll')}
        </Button>
      </Stack>
      <BookingsTable items={data.recentBookings ?? []} role="Customer" />
    </>
  );
}

export default CustomerDashboardPage;
