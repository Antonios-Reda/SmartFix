import { Rating, Stack, TextField, Typography } from '@mui/material';
import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { bookingsApi } from '@/api/endpoints';
import { newIdempotencyKey } from '@/api/client';
import type { BookingDetailDto, UserRole } from '@/api/types';
import { CooldownButton } from '@/components/CooldownButton';
import { RatingStars } from '@/components/RatingStars';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime } from '@/i18n/format';

export function ReviewSection({ booking, role, onChanged }: { booking: BookingDetailDto; role: UserRole; onChanged: () => void }) {
  const { t } = useTranslation();
  const handleError = useApiErrorHandler();
  const [rating, setRating] = useState<number | null>(5);
  const [comment, setComment] = useState('');
  const [key, setKey] = useState(() => newIdempotencyKey());
  const submit = useMutation({
    mutationFn: () => bookingsApi.review(booking.id, rating ?? 0, comment.trim() || null, key),
    onSuccess: () => {
      setKey(newIdempotencyKey());
      onChanged();
    },
    onError: handleError,
  });
  const canReview = role === 'Customer' && !booking.review && ['COMPLETED', 'CLOSED'].includes(booking.status);
  if (booking.review) {
    return (
      <Stack spacing={0.5}>
        <RatingStars value={booking.review.rating} size="medium" />
        {booking.review.comment && <Typography variant="body2">{booking.review.comment}</Typography>}
        <Typography variant="caption" color="text.secondary">
          {formatDateTime(booking.review.createdAt)}
        </Typography>
      </Stack>
    );
  }
  if (!canReview) return <Typography variant="body2" color="text.secondary">{t('reviews.notYet')}</Typography>;
  return (
    <Stack spacing={1.5}>
      <Rating value={rating} onChange={(_, v) => setRating(v)} size="large" />
      <TextField label={t('reviews.comment')} multiline minRows={2} value={comment} onChange={(e) => setComment(e.target.value)} inputProps={{ maxLength: 1000 }} />
      <CooldownButton variant="contained" disabled={!rating} onAction={() => submit.mutateAsync().catch(() => undefined)} sx={{ alignSelf: 'flex-start' }}>
        {t('reviews.submit')}
      </CooldownButton>
    </Stack>
  );
}
