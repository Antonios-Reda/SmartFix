import { Box, Button, InputAdornment, MenuItem, Stack, TextField, FormControlLabel, Checkbox } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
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

export function AdminBookingsPage() {
  const { t } = useTranslation();
  const [status, setStatus] = useState<BookingStatus | ''>('');
  const [activeOnly, setActiveOnly] = useState(false);
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const query = useQuery({
    queryKey: ['bookings', 'admin', status, activeOnly, search, page],
    queryFn: () => bookingsApi.list({ status: status ? [status] : undefined, activeOnly: activeOnly || undefined, search: search || undefined, page, pageSize: 25 }),
  });
  return (
    <Box>
      <PageHeader title={t('nav.bookings')} subtitle={t('admin.bookingsSubtitle')} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ mb: 2 }} component="form" onSubmit={(e) => { e.preventDefault(); setPage(1); setSearch(searchInput.trim()); }}>
        <TextField size="small" placeholder={t('admin.searchBookings')} value={searchInput} onChange={(e) => setSearchInput(e.target.value)} InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }} sx={{ flex: 1 }} />
        <TextField select size="small" label={t('common.status')} value={status} onChange={(e) => { setPage(1); setStatus(e.target.value as BookingStatus | ''); }} sx={{ minWidth: 180 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {BookingStatusValues.map((s) => (
            <MenuItem key={s} value={s}>{t(`status.booking.${s}`)}</MenuItem>
          ))}
        </TextField>
        <FormControlLabel control={<Checkbox size="small" checked={activeOnly} onChange={(e) => { setPage(1); setActiveOnly(e.target.checked); }} />} label={t('bookings.activeOnly')} />
        <Button type="submit" variant="outlined">{t('common.search')}</Button>
      </Stack>
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && (
        <>
          <BookingsTable items={query.data.items ?? []} role="Admin" />
          <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
        </>
      )}
    </Box>
  );
}

export default AdminBookingsPage;
