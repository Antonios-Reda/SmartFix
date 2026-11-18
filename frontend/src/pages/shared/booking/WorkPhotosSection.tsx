import { Box, Stack, Typography } from '@mui/material';
import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { bookingsApi } from '@/api/endpoints';
import type { BookingDetailDto, WorkPhotoType } from '@/api/types';
import { FilePicker } from '@/components/FilePicker';
import { ImageGallery } from '@/components/ImageGallery';
import { CooldownButton } from '@/components/CooldownButton';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';

function Uploader({ bookingId, type, onDone }: { bookingId: number; type: WorkPhotoType; onDone: () => void }) {
  const { t } = useTranslation();
  const handleError = useApiErrorHandler();
  const [files, setFiles] = useState<File[]>([]);
  const upload = useMutation({ mutationFn: () => bookingsApi.uploadPhotos(bookingId, type, files), onSuccess: () => { setFiles([]); onDone(); }, onError: handleError });
  return (
    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} alignItems={{ sm: 'center' }}>
      <FilePicker label={t(`photos.add${type === 'BEFORE' ? 'Before' : 'After'}`)} files={files} onChange={setFiles} multiple maxFiles={5} maxSizeMb={5} />
      <CooldownButton variant="contained" size="small" disabled={files.length === 0} onAction={() => upload.mutateAsync().catch(() => undefined)}>
        {t('common.upload')}
      </CooldownButton>
    </Stack>
  );
}

/** Before/after photos: required by the server before IN_PROGRESS and COMPLETED respectively. */
export function WorkPhotosSection({ booking, canUpload, onChanged }: { booking: BookingDetailDto; canUpload: boolean; onChanged: () => void }) {
  const { t } = useTranslation();
  const before = (booking.workPhotos ?? []).filter((p) => p.type === 'BEFORE');
  const after = (booking.workPhotos ?? []).filter((p) => p.type === 'AFTER');
  const canBefore = canUpload && ['ARRIVED', 'IN_PROGRESS'].includes(booking.status);
  const canAfter = canUpload && booking.status === 'IN_PROGRESS';
  return (
    <Stack spacing={2}>
      <Box>
        <Typography variant="subtitle2" sx={{ mb: 1 }}>
          {t('photos.before')} ({before.length})
        </Typography>
        {before.length > 0 ? <ImageGallery urls={before.map((p) => p.url ?? '')} altPrefix={t('photos.before')} /> : <Typography variant="body2" color="text.secondary">{t('photos.none')}</Typography>}
        {canBefore && <Box sx={{ mt: 1 }}><Uploader bookingId={booking.id} type="BEFORE" onDone={onChanged} /></Box>}
      </Box>
      <Box>
        <Typography variant="subtitle2" sx={{ mb: 1 }}>
          {t('photos.after')} ({after.length})
        </Typography>
        {after.length > 0 ? <ImageGallery urls={after.map((p) => p.url ?? '')} altPrefix={t('photos.after')} /> : <Typography variant="body2" color="text.secondary">{t('photos.none')}</Typography>}
        {canAfter && <Box sx={{ mt: 1 }}><Uploader bookingId={booking.id} type="AFTER" onDone={onChanged} /></Box>}
      </Box>
    </Stack>
  );
}
