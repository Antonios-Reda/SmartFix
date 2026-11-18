import { Box, Card, CardContent, Stack, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { techniciansApi } from '@/api/endpoints';
import { useAuth } from '@/auth/AuthContext';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { RatingStars } from '@/components/RatingStars';
import { PaginationBar } from '@/components/PaginationBar';
import { formatDateTime, localized } from '@/i18n/format';

export function ReviewsPage() {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const [page, setPage] = useState(1);
  const query = useQuery({ queryKey: ['technician', 'reviews', user?.id, page], queryFn: () => techniciansApi.reviews(user!.id, { page, pageSize: 10 }), enabled: Boolean(user) });
  return (
    <Box>
      <PageHeader title={t('nav.reviews')} subtitle={t('reviews.subtitle')} />
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && (
        <Stack spacing={2}>
          {(query.data.items ?? []).length === 0 && <EmptyState title={t('reviews.empty')} />}
          {(query.data.items ?? []).map((r) => (
            <Card key={r.id}>
              <CardContent>
                <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
                  <RatingStars value={r.rating} size="medium" />
                  <Typography variant="caption" color="text.secondary">
                    {formatDateTime(r.createdAt)}
                  </Typography>
                </Stack>
                <Typography variant="subtitle2">
                  {r.customerDisplayName} · {localized(r.serviceNameAr, r.serviceNameEn, i18n.language)}
                </Typography>
                {r.comment && (
                  <Typography variant="body2" sx={{ mt: 0.5, whiteSpace: 'pre-wrap' }}>
                    {r.comment}
                  </Typography>
                )}
              </CardContent>
            </Card>
          ))}
          <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
        </Stack>
      )}
    </Box>
  );
}

export default ReviewsPage;
