import { Box, MenuItem, Stack, TextField } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { bookingsApi } from '@/api/endpoints';
import { BookingStatusValues, type BookingStatus } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { PaginationBar } from '@/components/PaginationBar';
import { BookingsTable } from '@/pages/shared/BookingsTable';
import type { UserRole } from '@/api/types';

/** Bookings list shared by customer and technician portals (filters by status, paginated). */
export function BookingsListPage({ role }: { role: UserRole }) {
  const { t } = useTranslation();
  const [status, setStatus] = useState<BookingStatus | ''>('');
  const [activeOnly, setActiveOnly] = useState(false);
  const [page, setPage] = useState(1);
  const query = useQuery({
    queryKey: ['bookings', role, status, activeOnly, page],
    queryFn: () => bookingsApi.list({ status: status ? [status] : undefined, activeOnly: activeOnly || undefined, page, pageSize: 20 }),
  });
  return (
    <Box>
      <PageHeader
        title={t('nav.bookings')}
        actions={
          <Stack direction="row" spacing={1}>
            <TextField select size="small" label={t('common.status')} value={activeOnly ? 'ACTIVE' : status} onChange={(e) => { const v = e.target.value; setPage(1); if (v === 'ACTIVE') { setActiveOnly(true); setStatus(''); } else { setActiveOnly(false); setStatus(v as BookingStatus | ''); } }} sx={{ minWidth: 200 }}>
              <MenuItem value="">{t('common.all')}</MenuItem>
              <MenuItem value="ACTIVE">{t('bookings.activeOnly')}</MenuItem>
              {BookingStatusValues.map((s) => (
                <MenuItem key={s} value={s}>
                  {t(`status.booking.${s}`)}
                </MenuItem>
              ))}
            </TextField>
          </Stack>
        }
      />
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && (
        <>
          <BookingsTable items={query.data.items ?? []} role={role} />
          <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
        </>
      )}
    </Box>
  );
}

export default BookingsListPage;
