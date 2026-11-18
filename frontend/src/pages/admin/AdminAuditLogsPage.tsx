import { Box, Button, Card, Collapse, IconButton, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography } from '@mui/material';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import { useQuery } from '@tanstack/react-query';
import { Fragment, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { adminApi } from '@/api/endpoints';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { PaginationBar } from '@/components/PaginationBar';
import { formatDateTime } from '@/i18n/format';

function prettyJson(value?: string | null): string {
  if (!value) return '';
  try {
    return JSON.stringify(JSON.parse(value), null, 2);
  } catch {
    return value;
  }
}

/** Read-only audit trail of admin actions (metadata never contains secrets or national IDs — enforced server-side). */
export function AdminAuditLogsPage() {
  const { t } = useTranslation();
  const [filters, setFilters] = useState({ action: '', entityType: '', from: '', to: '' });
  const [applied, setApplied] = useState(filters);
  const [page, setPage] = useState(1);
  const [expanded, setExpanded] = useState<number | null>(null);
  const query = useQuery({
    queryKey: ['admin', 'audit', applied, page],
    queryFn: () => adminApi.auditLogs({ action: applied.action || undefined, entityType: applied.entityType || undefined, from: applied.from ? new Date(applied.from).toISOString() : undefined, to: applied.to ? new Date(applied.to).toISOString() : undefined, page, pageSize: 50 }),
  });
  return (
    <Box>
      <PageHeader title={t('nav.auditLogs')} subtitle={t('admin.auditSubtitle')} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ mb: 2 }} component="form" onSubmit={(e) => { e.preventDefault(); setPage(1); setApplied(filters); }}>
        <TextField size="small" label={t('audit.action')} value={filters.action} onChange={(e) => setFilters({ ...filters, action: e.target.value })} />
        <TextField size="small" label={t('audit.entityType')} value={filters.entityType} onChange={(e) => setFilters({ ...filters, entityType: e.target.value })} />
        <TextField size="small" type="date" label={t('audit.from')} InputLabelProps={{ shrink: true }} value={filters.from} onChange={(e) => setFilters({ ...filters, from: e.target.value })} />
        <TextField size="small" type="date" label={t('audit.to')} InputLabelProps={{ shrink: true }} value={filters.to} onChange={(e) => setFilters({ ...filters, to: e.target.value })} />
        <Button type="submit" variant="outlined">{t('common.apply')}</Button>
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
                  <TableCell />
                  <TableCell>{t('audit.when')}</TableCell>
                  <TableCell>{t('audit.admin')}</TableCell>
                  <TableCell>{t('audit.action')}</TableCell>
                  <TableCell>{t('audit.entity')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {(query.data.items ?? []).map((row) => (
                  <Fragment key={row.id}>
                    <TableRow hover onClick={() => setExpanded(expanded === row.id ? null : row.id)} sx={{ cursor: row.metadataJson ? 'pointer' : 'default' }}>
                      <TableCell padding="checkbox">{row.metadataJson && <IconButton size="small" sx={{ transform: expanded === row.id ? 'rotate(180deg)' : 'none' }}><ExpandMoreIcon fontSize="small" /></IconButton>}</TableCell>
                      <TableCell>{formatDateTime(row.createdAt)}</TableCell>
                      <TableCell>{row.adminEmail}</TableCell>
                      <TableCell><code>{row.action}</code></TableCell>
                      <TableCell>{row.entityType} #{row.entityId}</TableCell>
                    </TableRow>
                    {row.metadataJson && (
                      <TableRow>
                        <TableCell colSpan={5} sx={{ py: 0, borderBottom: expanded === row.id ? undefined : 'none' }}>
                          <Collapse in={expanded === row.id} unmountOnExit>
                            <Typography component="pre" variant="caption" sx={{ m: 0, py: 1, whiteSpace: 'pre-wrap', direction: 'ltr', textAlign: 'left', fontFamily: 'monospace' }}>
                              {prettyJson(row.metadataJson)}
                            </Typography>
                          </Collapse>
                        </TableCell>
                      </TableRow>
                    )}
                  </Fragment>
                ))}
              </TableBody>
            </Table>
          )}
          <Box sx={{ px: 2, pb: 1 }}>
            <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
          </Box>
        </Card>
      )}
    </Box>
  );
}

export default AdminAuditLogsPage;
