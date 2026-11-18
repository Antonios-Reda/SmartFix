import { Card, CardContent, CardHeader, Grid2 as Grid, Stack, Typography, Chip } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { adminApi } from '@/api/endpoints';
import { PageHeader } from '@/components/PageHeader';
import { LoadingScreen } from '@/components/LoadingScreen';
import { ErrorState } from '@/components/ErrorState';
import { StatusChip } from '@/components/StatusChip';
import { StatCard } from '@/pages/shared/StatCard';
import { formatDateTime, formatMoney, formatNumber } from '@/i18n/format';

export function AdminDashboardPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { data, isLoading, error, refetch } = useQuery({ queryKey: ['admin', 'dashboard'], queryFn: adminApi.dashboard, refetchInterval: 60_000 });
  if (isLoading) return <LoadingScreen />;
  if (error || !data) return <ErrorState error={error} onRetry={() => void refetch()} />;
  const byStatus = Object.entries(data.bookingsByStatus ?? {});
  return (
    <>
      <PageHeader title={t('nav.dashboard')} subtitle={t('dashboard.adminSubtitle')} />
      <Grid container spacing={2} sx={{ mb: 3 }}>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.pendingVerifications')} value={formatNumber(data.pendingVerifications)} onClick={() => navigate('/admin/technicians?verification=PendingVerification')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.paymentsAwaitingReview')} value={formatNumber(data.paymentsAwaitingReview)} onClick={() => navigate('/admin/payments')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.openComplaints')} value={formatNumber(data.openComplaints)} onClick={() => navigate('/admin/complaints')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.pendingPayouts')} value={formatNumber(data.pendingPayouts)} onClick={() => navigate('/admin/payouts')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.settlementsAwaiting')} value={formatNumber(data.settlementsAwaitingVerification)} onClick={() => navigate('/admin/settlements')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.outstandingCommission')} value={formatMoney(data.outstandingCommission)} onClick={() => navigate('/admin/settlements')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.openBookings')} value={formatNumber(data.openBookings)} onClick={() => navigate('/admin/bookings')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.totalCustomers')} value={formatNumber(data.totalCustomers)} onClick={() => navigate('/admin/customers')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.totalTechnicians')} value={formatNumber(data.totalTechnicians)} onClick={() => navigate('/admin/technicians')} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><StatCard label={t('dashboard.verifiedTechnicians')} value={formatNumber(data.verifiedTechnicians)} /></Grid>
      </Grid>
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 5 }}>
          <Card>
            <CardHeader title={t('dashboard.bookingsByStatus')} />
            <CardContent>
              <Stack spacing={1}>
                {byStatus.length === 0 && <Typography variant="body2" color="text.secondary">{t('common.noData')}</Typography>}
                {byStatus.map(([status, count]) => (
                  <Stack key={status} direction="row" justifyContent="space-between" alignItems="center">
                    <StatusChip kind="booking" value={status} />
                    <Typography variant="body2" fontWeight={600}>
                      {formatNumber(count)}
                    </Typography>
                  </Stack>
                ))}
              </Stack>
            </CardContent>
          </Card>
        </Grid>
        <Grid size={{ xs: 12, md: 7 }}>
          <Card>
            <CardHeader title={t('dashboard.recentAudit')} />
            <CardContent>
              <Stack spacing={1.5}>
                {(data.recentAudit ?? []).length === 0 && <Typography variant="body2" color="text.secondary">{t('common.noData')}</Typography>}
                {(data.recentAudit ?? []).map((a) => (
                  <Stack key={a.id} direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
                    <Chip size="small" label={a.action} variant="outlined" />
                    <Typography variant="body2">
                      {a.entityType} #{a.entityId}
                    </Typography>
                    <Typography variant="caption" color="text.secondary" sx={{ marginInlineStart: 'auto' }}>
                      {a.adminEmail} · {formatDateTime(a.createdAt)}
                    </Typography>
                  </Stack>
                ))}
              </Stack>
            </CardContent>
          </Card>
        </Grid>
      </Grid>
    </>
  );
}

export default AdminDashboardPage;
