import { Button, Card, MenuItem, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from '@mui/material';
import AddCircleOutlineIcon from '@mui/icons-material/AddCircleOutline';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link as RouterLink, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { requestsApi } from '@/api/endpoints';
import type { ServiceRequestStatus } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingScreen } from '@/components/LoadingScreen';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { formatDateTime, formatMoney, pickName } from '@/i18n/format';

const STATUSES: ServiceRequestStatus[] = ['Open', 'Booked', 'Completed', 'Cancelled'];

export function RequestsListPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [status, setStatus] = useState<ServiceRequestStatus | ''>('');
  const [page, setPage] = useState(1);
  const { data, isLoading, error, refetch } = useQuery({ queryKey: ['requests', status, page], queryFn: () => requestsApi.list({ status: status || undefined, page, pageSize: 20 }) });

  return (
    <>
      <PageHeader
        title={t('nav.myRequests')}
        actions={
          <Button component={RouterLink} to="/customer/requests/new" variant="contained" startIcon={<AddCircleOutlineIcon />}>
            {t('nav.newRequest')}
          </Button>
        }
      />
      <Stack direction="row" spacing={2} sx={{ mb: 2 }}>
        <TextField select label={t('common.status')} value={status} onChange={(e) => { setStatus(e.target.value as ServiceRequestStatus | ''); setPage(1); }} sx={{ maxWidth: 220 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {STATUSES.map((s) => (
            <MenuItem key={s} value={s}>
              {t(`status.request.${s}`)}
            </MenuItem>
          ))}
        </TextField>
      </Stack>
      {isLoading && <LoadingScreen />}
      {error && <ErrorState error={error} onRetry={() => void refetch()} />}
      {data && data.items.length === 0 && <EmptyState title={t('requests.empty')} action={<Button component={RouterLink} to="/customer/requests/new" variant="contained">{t('nav.newRequest')}</Button>} />}
      {data && data.items.length > 0 && (
        <Card>
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>#</TableCell>
                  <TableCell>{t('requests.service')}</TableCell>
                  <TableCell>{t('location.area')}</TableCell>
                  <TableCell>{t('requests.preferredDate')}</TableCell>
                  <TableCell>{t('pricing.estimate')}</TableCell>
                  <TableCell>{t('common.status')}</TableCell>
                  <TableCell>{t('bookings.booking')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {data.items.map((r) => (
                  <TableRow key={r.id} hover sx={{ cursor: 'pointer' }} onClick={() => navigate(`/customer/requests/${r.id}`)}>
                    <TableCell>{r.id}</TableCell>
                    <TableCell>
                      <Typography variant="body2" fontWeight={600}>
                        {pickName(r.serviceNameAr, r.serviceNameEn)}
                      </Typography>
                      <Typography variant="caption" color="text.secondary">
                        {pickName(r.categoryNameAr, r.categoryNameEn)}
                        {r.isUrgent ? ` · ${t('requests.urgent')}` : ''}
                      </Typography>
                    </TableCell>
                    <TableCell>
                      {pickName(r.governorateNameAr, r.governorateNameEn)} – {pickName(r.areaNameAr, r.areaNameEn)}
                    </TableCell>
                    <TableCell>{formatDateTime(r.preferredDate)}</TableCell>
                    <TableCell>{formatMoney(r.estimatedTotal, r.currency ?? 'EGP')}</TableCell>
                    <TableCell>
                      <StatusChip kind="request" value={r.status} />
                    </TableCell>
                    <TableCell>{r.activeBookingStatus ? <StatusChip kind="booking" value={r.activeBookingStatus} /> : '—'}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        </Card>
      )}
      {data && <PaginationBar page={data.page} totalPages={data.totalPages} totalCount={data.totalCount} onChange={setPage} />}
    </>
  );
}

export default RequestsListPage;
