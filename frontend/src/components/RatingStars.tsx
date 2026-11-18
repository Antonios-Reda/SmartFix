import { Rating, Stack, Typography } from '@mui/material';
import { formatNumber } from '@/i18n/format';

export function RatingStars({ value, count, size = 'small' }: { value: number; count?: number; size?: 'small' | 'medium' }) {
  return (
    <Stack direction="row" spacing={0.5} alignItems="center">
      <Rating value={value} precision={0.5} readOnly size={size} />
      <Typography variant="caption" color="text.secondary">
        {formatNumber(value, 1)}
        {count !== undefined ? ` (${formatNumber(count)})` : ''}
      </Typography>
    </Stack>
  );
}
