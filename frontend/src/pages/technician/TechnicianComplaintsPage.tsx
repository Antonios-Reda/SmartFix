import { Box, Button, Card, CardActionArea, CardContent, Chip, Grid2 as Grid, Stack, Tab, Tabs, Typography } from '@mui/material';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink, useNavigate, useParams } from 'react-router-dom';
import { complaintsApi } from '@/api/endpoints';
import type { ComplaintDto, ComplaintStatus } from '@/api/types';
import { EmptyState } from '@/components/EmptyState';
import { ErrorState } from '@/components/ErrorState';
import { LoadingState } from '@/components/LoadingState';
import { PageHeader } from '@/components/PageHeader';
import { PaginationBar } from '@/components/PaginationBar';
import { StatusChip } from '@/components/StatusChip';
import { formatDateTime, formatNumber, localized } from '@/i18n/format';
import { ComplaintCard } from '@/pages/customer/ComplaintsPage';
import { ComplaintThread } from '@/pages/shared/ComplaintThread';

type Filter = 'all' | 'open' | 'inProgress' | 'resolved';
const FILTER_STATUSES: Record<Filter, ComplaintStatus[] | undefined> = {
  all: undefined,
  open: ['OPEN'],
  inProgress: ['UNDER_REVIEW'],
  resolved: ['RESOLVED'],
};

function ComplaintListItem({ complaint }: { complaint: ComplaintDto }) {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  return (
    <Card>
      <CardActionArea onClick={() => navigate(`/technician/complaints/${complaint.id}`)} aria-label={`${t('complaints.complaint')} #${complaint.id}`}>
        <CardContent>
          <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1}>
            <Box sx={{ minWidth: 0 }}>
              <Typography variant="subtitle1" fontWeight={700} noWrap>{complaint.subject}</Typography>
              <Typography variant="caption" color="text.secondary" display="block">
                #{formatNumber(complaint.id)} · {t('complaints.booking')} #{formatNumber(complaint.bookingId)} · {localized(complaint.serviceNameAr, complaint.serviceNameEn, i18n.language)}
              </Typography>
              <Typography variant="caption" color="text.secondary" display="block">
                {t('complaints.submittedBy')}: {complaint.customerName ?? t('roles.Customer')} · {formatDateTime(complaint.createdAt)}
              </Typography>
              <Typography variant="body2" sx={{ mt: 1, display: '-webkit-box', WebkitLineClamp: 2, WebkitBoxOrient: 'vertical', overflow: 'hidden' }}>
                {complaint.description}
              </Typography>
            </Box>
            <Stack spacing={0.5} alignItems="flex-end" sx={{ flexShrink: 0 }}>
              <StatusChip kind="complaint" value={complaint.status} />
              {complaint.status !== 'RESOLVED' && (
                <Chip size="small" variant="outlined" color={complaint.technicianResponseRequired ? 'warning' : 'success'} label={complaint.technicianResponseRequired ? t('complaints.responseRequired') : t('complaints.responded')} />
              )}
              <Typography variant="caption" color="text.secondary">
                {t('complaints.responses')}: {formatNumber(complaint.responseCount)} · {t('complaints.lastUpdate')}: {formatDateTime(complaint.updatedAt ?? complaint.createdAt)}
              </Typography>
            </Stack>
          </Stack>
        </CardContent>
      </CardActionArea>
    </Card>
  );
}

function TechnicianComplaintDetail({ id }: { id: number }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: ['complaint', String(id)], queryFn: () => complaintsApi.get(id), enabled: Number.isFinite(id) });
  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const complaint = query.data;
  return (
    <Box>
      <PageHeader
        title={`${t('complaints.complaint')} #${formatNumber(complaint.id)}`}
        subtitle={complaint.subject ?? undefined}
        actions={<Button component={RouterLink} to="/technician/complaints">{t('complaints.back')}</Button>}
      />
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 5 }}>
          <Stack spacing={2}>
            <ComplaintCard complaint={complaint} linkBase="/technician" />
            <Typography variant="caption" color="text.secondary">{t('complaints.cannotEdit')}</Typography>
          </Stack>
        </Grid>
        <Grid size={{ xs: 12, md: 7 }}>
          <ComplaintThread complaint={complaint} role="Technician" onUpdated={(c) => { queryClient.setQueryData<ComplaintDto>(['complaint', String(id)], c); }} />
        </Grid>
      </Grid>
    </Box>
  );
}

/** `/technician/complaints` — complaints filed about the signed-in technician; `/technician/complaints/:id` opens the thread. */
export function TechnicianComplaintsPage() {
  const { t } = useTranslation();
  const { id } = useParams();
  const [filter, setFilter] = useState<Filter>('all');
  const [page, setPage] = useState(1);
  const list = useQuery({
    queryKey: ['complaints', 'technician', filter, page],
    queryFn: () => complaintsApi.list({ page, pageSize: 10, status: FILTER_STATUSES[filter] }),
    enabled: !id,
  });
  if (id) return <TechnicianComplaintDetail id={Number(id)} />;
  return (
    <Box>
      <PageHeader title={t('nav.complaints')} subtitle={t('complaints.technicianSubtitle')} />
      <Tabs value={filter} onChange={(_, v: Filter) => { setFilter(v); setPage(1); }} sx={{ mb: 2 }} variant="scrollable" allowScrollButtonsMobile>
        {(Object.keys(FILTER_STATUSES) as Filter[]).map((f) => (
          <Tab key={f} value={f} label={t(`complaints.filters.${f}`)} />
        ))}
      </Tabs>
      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => list.refetch()} />}
      {list.data && (
        <Stack spacing={2}>
          {(list.data.items ?? []).length === 0 && <EmptyState title={filter === 'all' ? t('complaints.none') : t('complaints.noneForFilter')} />}
          {(list.data.items ?? []).map((c) => (
            <ComplaintListItem key={c.id} complaint={c} />
          ))}
          <PaginationBar page={page} totalPages={list.data.totalPages} totalCount={list.data.totalCount} onChange={setPage} />
        </Stack>
      )}
    </Box>
  );
}

export default TechnicianComplaintsPage;
