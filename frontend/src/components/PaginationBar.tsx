import { Pagination, Stack, Typography } from '@mui/material';
import { useTranslation } from 'react-i18next';

export function PaginationBar({ page, totalPages, totalCount, onChange }: { page: number; totalPages: number; totalCount: number; onChange: (page: number) => void }) {
  const { t } = useTranslation();
  if (totalPages <= 1) return null;
  return (
    <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mt: 2 }}>
      <Typography variant="caption" color="text.secondary">
        {t('common.totalItems', { count: totalCount })}
      </Typography>
      <Pagination page={page} count={totalPages} onChange={(_, p) => onChange(p)} size="small" />
    </Stack>
  );
}
