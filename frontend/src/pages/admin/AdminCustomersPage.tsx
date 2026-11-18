import { Box, Button, Card, Checkbox, FormControlLabel, InputAdornment, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { adminApi } from '@/api/endpoints';
import { AccountStatusValues, type AccountStatus, type AdminCustomerDto } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { StatusChip } from '@/components/StatusChip';
import { PaginationBar } from '@/components/PaginationBar';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDate, formatNumber } from '@/i18n/format';
import { ReasonDialog } from './adminShared';

export function AdminCustomersPage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [status, setStatus] = useState<AccountStatus | ''>('');
  const [includeDeleted, setIncludeDeleted] = useState(false);
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [target, setTarget] = useState<{ customer: AdminCustomerDto; action: 'block' | 'unblock' | 'delete' } | null>(null);
  const query = useQuery({
    queryKey: ['admin', 'customers', status, includeDeleted, search, page],
    queryFn: () => adminApi.customers({ status: status || undefined, includeDeleted: includeDeleted || undefined, search: search || undefined, page, pageSize: 20 }),
  });
  const done = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin', 'customers'] });
    setTarget(null);
  };
  const block = useMutation({ mutationFn: ({ id, reason }: { id: number; reason: string }) => adminApi.blockCustomer(id, reason), onSuccess: done, onError: handleError });
  const unblock = useMutation({ mutationFn: (id: number) => adminApi.unblockCustomer(id), onSuccess: done, onError: handleError });
  const remove = useMutation({ mutationFn: ({ id, reason }: { id: number; reason: string }) => adminApi.deleteCustomer(id, reason), onSuccess: done, onError: handleError });
  return (
    <Box>
      <PageHeader title={t('nav.customers')} subtitle={t('admin.customersSubtitle')} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ mb: 2 }} component="form" onSubmit={(e) => { e.preventDefault(); setPage(1); setSearch(searchInput.trim()); }}>
        <TextField size="small" placeholder={t('admin.searchPeople')} value={searchInput} onChange={(e) => setSearchInput(e.target.value)} InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }} sx={{ flex: 1 }} />
        <TextField select size="small" label={t('admin.accountStatus')} value={status} onChange={(e) => { setPage(1); setStatus(e.target.value as AccountStatus | ''); }} sx={{ minWidth: 150 }}>
          <MenuItem value="">{t('common.all')}</MenuItem>
          {AccountStatusValues.map((v) => (
            <MenuItem key={v} value={v}>{t(`status.account.${v}`)}</MenuItem>
          ))}
        </TextField>
        <FormControlLabel control={<Checkbox size="small" checked={includeDeleted} onChange={(e) => { setPage(1); setIncludeDeleted(e.target.checked); }} />} label={t('admin.includeDeleted')} />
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
                  <TableCell>{t('auth.phone')}</TableCell>
                  <TableCell>{t('admin.accountStatus')}</TableCell>
                  <TableCell align="right">{t('nav.bookings')}</TableCell>
                  <TableCell>{t('common.createdAt')}</TableCell>
                  <TableCell align="right">{t('common.actions')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {(query.data.items ?? []).map((c) => (
                  <TableRow key={c.id} hover sx={{ opacity: c.deletedAt ? 0.6 : 1 }}>
                    <TableCell>{c.id}</TableCell>
                    <TableCell>{c.fullName}</TableCell>
                    <TableCell>{c.email}</TableCell>
                    <TableCell sx={{ direction: 'ltr', textAlign: 'start' }}>{c.phone}</TableCell>
                    <TableCell>
                      {c.deletedAt ? <StatusChip kind="content" value="Deleted" /> : <StatusChip kind="account" value={c.status} />}
                      {c.blockReason && <Typography variant="caption" display="block" color="text.secondary">{c.blockReason}</Typography>}
                    </TableCell>
                    <TableCell align="right">{formatNumber(c.bookingsCount)}</TableCell>
                    <TableCell>{formatDate(c.createdAt)}</TableCell>
                    <TableCell align="right">
                      {!c.deletedAt && (
                        <Stack direction="row" spacing={0.5} justifyContent="flex-end">
                          {c.status === 'Blocked' ? (
                            <Button size="small" onClick={() => setTarget({ customer: c, action: 'unblock' })}>{t('admin.unblock')}</Button>
                          ) : (
                            <Button size="small" color="error" onClick={() => setTarget({ customer: c, action: 'block' })}>{t('admin.block')}</Button>
                          )}
                          <Button size="small" color="error" variant="text" onClick={() => setTarget({ customer: c, action: 'delete' })}>{t('admin.softDelete')}</Button>
                        </Stack>
                      )}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
          <Box sx={{ px: 2, pb: 1 }}>
            <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
          </Box>
        </Card>
      )}
      <ReasonDialog open={target?.action === 'block'} title={t('admin.blockTitle')} label={t('bookings.reason')} description={t('admin.blockDescription')} destructive confirmLabel={t('admin.block')} onClose={() => setTarget(null)} onConfirm={(reason) => block.mutateAsync({ id: target!.customer.id, reason })} />
      <ReasonDialog open={target?.action === 'delete'} title={t('admin.deleteTitle')} label={t('bookings.reason')} description={t('admin.deleteDescription')} destructive confirmLabel={t('admin.softDelete')} onClose={() => setTarget(null)} onConfirm={(reason) => remove.mutateAsync({ id: target!.customer.id, reason })} />
      <ConfirmDialog open={target?.action === 'unblock'} title={t('admin.unblockTitle')} description={t('admin.unblockDescription')} confirmLabel={t('admin.unblock')} onClose={() => setTarget(null)} onConfirm={() => unblock.mutateAsync(target!.customer.id).catch(() => undefined)} />
    </Box>
  );
}

export default AdminCustomersPage;
