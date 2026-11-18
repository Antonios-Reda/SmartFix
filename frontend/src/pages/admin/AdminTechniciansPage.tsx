import { Box, Button, Card, InputAdornment, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography, FormControlLabel, Checkbox } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { adminApi } from '@/api/endpoints';
import { AccountStatusValues, VerificationStatusValues, type AccountStatus, type VerificationStatus } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { RatingStars } from '@/components/RatingStars';
import { formatDate, formatNumber } from '@/i18n/format';

export function AdminTechniciansPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const verification = (params.get('verification') ?? '') as VerificationStatus | '';
  const status = (params.get('status') ?? '') as AccountStatus | '';
  const includeDeleted = params.get('deleted') === '1';
  const search = params.get('q') ?? '';
  const page = Number(params.get('page') ?? '1');
  const [searchInput, setSearchInput] = useState(search);
  const update = (patch: Record<string, string>) => {
    const next = new URLSearchParams(params);
    Object.entries(patch).forEach(([k, v]) => (v ? next.set(k, v) : next.delete(k)));
    if (!('page' in patch)) next.delete('page');
    setParams(next);
  };
  const query = useQuery({
    queryKey: ['admin', 'technicians', verification, status, includeDeleted, search, page],
    queryFn: () => adminApi.technicians({ verification: verification || undefined, status: status || undefined, includeDeleted: includeDeleted || undefined, search: search || undefined, page, pageSize: 20 }),
  });
  return (
    <Box>
      <PageHeader title={t('nav.technicians')} subtitle={t('admin.techniciansSubtitle')} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ mb: 2 }} component="form" onSubmit={(e) => { e.preventDefault(); update({ q: searchInput.trim() }); }}>
        <TextField size="small" placeholder={t('admin.searchPeople')} value={searchInput} onChange={(e) => setSearchInput(e.target.value)} InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }} sx={{ flex: 1 }} />
        <TextField select size="small" label={t('verification.status')} value={verification} onChange={(e) => update({ verification: e.target.value })} sx={{ minWidth: 180 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {VerificationStatusValues.map((v) => (
            <MenuItem key={v} value={v}>{t(`status.verification.${v}`)}</MenuItem>
          ))}
        </TextField>
        <TextField select size="small" label={t('admin.accountStatus')} value={status} onChange={(e) => update({ status: e.target.value })} sx={{ minWidth: 150 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {AccountStatusValues.map((v) => (
            <MenuItem key={v} value={v}>{t(`status.account.${v}`)}</MenuItem>
          ))}
        </TextField>
        <FormControlLabel control={<Checkbox size="small" checked={includeDeleted} onChange={(e) => update({ deleted: e.target.checked ? '1' : '' })} />} label={t('admin.includeDeleted')} />
        <Button type="submit" variant="outlined">{t('common.search')}</Button>
      </Stack>
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && (
        <Card>
          {(query.data.items ?? []).length === 0 ? (
            <EmptyState title={t('common.noResults')} />
          ) : (
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>#</TableCell>
                  <TableCell>{t('auth.fullName')}</TableCell>
                  <TableCell>{t('auth.email')}</TableCell>
                  <TableCell>{t('verification.status')}</TableCell>
                  <TableCell>{t('admin.accountStatus')}</TableCell>
                  <TableCell>{t('dashboard.rating')}</TableCell>
                  <TableCell align="right">{t('dashboard.activeBookings')}</TableCell>
                  <TableCell align="right">{t('verification.documents')}</TableCell>
                  <TableCell>{t('common.createdAt')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {(query.data.items ?? []).map((row) => (
                  <TableRow key={row.id} hover sx={{ cursor: 'pointer', opacity: row.deletedAt ? 0.6 : 1 }} onClick={() => navigate(`/admin/technicians/${row.id}`)}>
                    <TableCell>{row.id}</TableCell>
                    <TableCell>
                      <Typography variant="body2" fontWeight={600}>{row.fullName}</Typography>
                      <Typography variant="caption" color="text.secondary">{row.nickname}</Typography>
                    </TableCell>
                    <TableCell>
                      <Typography variant="body2">{row.email}</Typography>
                      <Typography variant="caption" color="text.secondary" sx={{ direction: 'ltr', display: 'inline-block' }}>{row.phone}</Typography>
                    </TableCell>
                    <TableCell><StatusChip kind="verification" value={row.verificationStatus} /></TableCell>
                    <TableCell>{row.deletedAt ? <StatusChip kind="content" value="Deleted" /> : <StatusChip kind="account" value={row.status} />}</TableCell>
                    <TableCell><RatingStars value={row.averageRating} count={row.ratingCount} /></TableCell>
                    <TableCell align="right">{formatNumber(row.activeBookings)}</TableCell>
                    <TableCell align="right">{formatNumber(row.documentCount)}</TableCell>
                    <TableCell>{formatDate(row.createdAt)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
          <Box sx={{ px: 2, pb: 1 }}>
            <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={(p) => update({ page: String(p) })} />
          </Box>
        </Card>
      )}
    </Box>
  );
}

export default AdminTechniciansPage;
