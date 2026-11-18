import { Box, Card, CardContent, Chip, Stack, Typography, Link } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink, useParams } from 'react-router-dom';
import { complaintsApi } from '@/api/endpoints';
import type { ComplaintDto } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { ImageGallery } from '@/components/ImageGallery';
import { localized, formatDateTime, formatMoney } from '@/i18n/format';
import { ComplaintThread } from '@/pages/shared/ComplaintThread';

export function ComplaintCard({ complaint, linkBase }: { complaint: ComplaintDto; linkBase: string }) {
  const { t, i18n } = useTranslation();
  const images = (complaint.evidence ?? []).filter((e) => !(e.fileName ?? '').toLowerCase().endsWith('.pdf'));
  const pdfs = (complaint.evidence ?? []).filter((e) => (e.fileName ?? '').toLowerCase().endsWith('.pdf'));
  return (
    <Card>
      <CardContent>
        <Stack spacing={1.5}>
          <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1}>
            <Box>
              <Typography variant="subtitle1" fontWeight={700}>
                {complaint.subject}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                {formatDateTime(complaint.createdAt)} · {localized(complaint.serviceNameAr, complaint.serviceNameEn, i18n.language)} ·{' '}
                <Link component={RouterLink} to={`${linkBase}/bookings/${complaint.bookingId}`}>
                  {t('bookings.booking')} #{complaint.bookingId}
                </Link>
              </Typography>
            </Box>
            <Stack spacing={0.5} alignItems="flex-end">
              <StatusChip kind="complaint" value={complaint.status} />
              {complaint.responseCount > 0 && (
                <Typography variant="caption" color="text.secondary">{t('complaints.responses')}: {complaint.responseCount}</Typography>
              )}
            </Stack>
          </Stack>
          <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap' }}>
            {complaint.description}
          </Typography>
          {images.length > 0 && <ImageGallery urls={images.map((e) => e.url ?? '')} altPrefix={t('complaints.evidence')} />}
          {pdfs.length > 0 && (
            <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
              {pdfs.map((p) => (
                <Chip key={p.id} component="a" href={p.url ?? '#'} target="_blank" rel="noopener" clickable label={p.fileName} variant="outlined" />
              ))}
            </Stack>
          )}
          {complaint.status === 'RESOLVED' && (
            <Box sx={{ p: 1.5, borderRadius: 1, bgcolor: 'action.hover' }}>
              <Typography variant="subtitle2">{t('complaints.resolution')}</Typography>
              <Typography variant="body2">
                {complaint.resolutionAction ? t(`complaints.actions.${complaint.resolutionAction}`) : '—'}
                {complaint.refundAmount != null && ` · ${t('complaints.refund')}: ${formatMoney(complaint.refundAmount)}`}
              </Typography>
              {complaint.resolutionNote && <Typography variant="body2" color="text.secondary">{complaint.resolutionNote}</Typography>}
              <Typography variant="caption" color="text.secondary">
                {formatDateTime(complaint.resolvedAt)}
              </Typography>
            </Box>
          )}
        </Stack>
      </CardContent>
    </Card>
  );
}

/** Customer complaints list; `/customer/complaints/:id` shows the same card for a single complaint. */
export function ComplaintsPage() {
  const { t } = useTranslation();
  const { id } = useParams();
  const [page, setPage] = useState(1);
  const single = useQuery({ queryKey: ['complaint', id], queryFn: () => complaintsApi.get(Number(id)), enabled: Boolean(id) });
  const list = useQuery({ queryKey: ['complaints', page], queryFn: () => complaintsApi.list({ page, pageSize: 10 }), enabled: !id });
  const q = id ? single : list;
  return (
    <Box>
      <PageHeader title={t('nav.complaints')} subtitle={t('complaints.subtitle')} />
      {q.isLoading && <LoadingState />}
      {q.isError && <ErrorState error={q.error} onRetry={() => q.refetch()} />}
      {id && single.data && (
        <Stack spacing={2}>
          <ComplaintCard complaint={single.data} linkBase="/customer" />
          <ComplaintThread complaint={single.data} role="Customer" />
        </Stack>
      )}
      {!id && list.data && (
        <Stack spacing={2}>
          {(list.data.items ?? []).length === 0 && <EmptyState title={t('complaints.none')} />}
          {(list.data.items ?? []).map((c) => (
            <Stack key={c.id} spacing={0.5}>
              <ComplaintCard complaint={c} linkBase="/customer" />
              <Link component={RouterLink} to={`/customer/complaints/${c.id}`} variant="body2" sx={{ alignSelf: 'flex-end' }}>
                {t('complaints.timeline')} →
              </Link>
            </Stack>
          ))}
          <PaginationBar page={page} totalPages={list.data.totalPages} totalCount={list.data.totalCount} onChange={setPage} />
        </Stack>
      )}
    </Box>
  );
}

export default ComplaintsPage;
