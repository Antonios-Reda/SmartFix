import { Alert, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material';
import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink } from 'react-router-dom';
import { complaintsApi } from '@/api/endpoints';
import { newIdempotencyKey } from '@/api/client';
import type { BookingDetailDto, UserRole } from '@/api/types';
import { StatusChip } from '@/components/StatusChip';
import { FilePicker } from '@/components/FilePicker';
import { CooldownButton } from '@/components/CooldownButton';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime } from '@/i18n/format';
import { homePathFor } from '@/auth/AuthContext';

export function ComplaintSection({ booking, role, onChanged }: { booking: BookingDetailDto; role: UserRole; onChanged: () => void }) {
  const { t } = useTranslation();
  const handleError = useApiErrorHandler();
  const [open, setOpen] = useState(false);
  const [subject, setSubject] = useState('');
  const [description, setDescription] = useState('');
  const [evidence, setEvidence] = useState<File[]>([]);
  const [key, setKey] = useState(() => newIdempotencyKey());
  const create = useMutation({
    mutationFn: () => complaintsApi.create(booking.id, subject.trim(), description.trim(), evidence, key),
    onSuccess: () => {
      setKey(newIdempotencyKey());
      setOpen(false);
      setSubject('');
      setDescription('');
      setEvidence([]);
      onChanged();
    },
    onError: handleError,
  });
  const canFile = role === 'Customer' && !booking.hasOpenComplaint && !['REQUESTED', 'DECLINED', 'CANCELLED'].includes(booking.status);
  const complaints = booking.complaints ?? [];
  return (
    <Stack spacing={1.5}>
      {complaints.length === 0 && <Typography variant="body2" color="text.secondary">{t('complaints.none')}</Typography>}
      {complaints.map((c) => (
        <Stack key={c.id} direction="row" justifyContent="space-between" alignItems="center" spacing={1}>
          <div>
            <Typography variant="body2" fontWeight={600}>
              {c.subject}
            </Typography>
            <Typography variant="caption" color="text.secondary">
              {formatDateTime(c.createdAt)}
              {c.resolutionAction ? ` · ${t(`complaints.actions.${c.resolutionAction}`)}` : ''}
            </Typography>
          </div>
          <Stack direction="row" spacing={1} alignItems="center">
            {role === 'Technician' && c.status !== 'RESOLVED' && c.technicianResponseRequired && (
              <Chip size="small" color="warning" variant="outlined" label={t('complaints.responseRequired')} />
            )}
            <StatusChip kind="complaint" value={c.status} />
            <Button size="small" component={RouterLink} to={`${homePathFor(role)}/complaints/${c.id}`}>
              {role === 'Technician' && c.status !== 'RESOLVED' ? t('complaints.respond') : t('common.open')}
            </Button>
          </Stack>
        </Stack>
      ))}
      {canFile && (
        <Button variant="outlined" color="warning" onClick={() => setOpen(true)} sx={{ alignSelf: 'flex-start' }}>
          {t('complaints.file')}
        </Button>
      )}
      <Dialog open={open} onClose={() => setOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>{t('complaints.file')}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <Alert severity="info">{t('complaints.hint')}</Alert>
            <TextField label={t('complaints.subject')} value={subject} onChange={(e) => setSubject(e.target.value)} inputProps={{ maxLength: 150 }} />
            <TextField label={t('complaints.description')} value={description} onChange={(e) => setDescription(e.target.value)} multiline minRows={4} inputProps={{ maxLength: 3000 }} />
            <FilePicker label={t('complaints.addEvidence')} files={evidence} onChange={setEvidence} multiple maxFiles={5} maxSizeMb={10} accept="image/jpeg,image/png,image/webp,application/pdf" />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button>
          <CooldownButton variant="contained" color="warning" disabled={subject.trim().length < 3 || description.trim().length < 20} onAction={() => create.mutateAsync().catch(() => undefined)}>
            {t('complaints.submit')}
          </CooldownButton>
        </DialogActions>
      </Dialog>
    </Stack>
  );
}
