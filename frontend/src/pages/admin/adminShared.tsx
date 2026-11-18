import { Button, Dialog, DialogActions, DialogContent, DialogTitle, TextField } from '@mui/material';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { CooldownButton } from '@/components/CooldownButton';

/** Generic "enter a reason/note then confirm" dialog used by admin moderation actions. */
export function ReasonDialog({
  open,
  title,
  label,
  description,
  required = true,
  destructive = false,
  confirmLabel,
  onClose,
  onConfirm,
}: {
  open: boolean;
  title: string;
  label: string;
  description?: string;
  required?: boolean;
  destructive?: boolean;
  confirmLabel?: string;
  onClose: () => void;
  onConfirm: (value: string) => Promise<unknown>;
}) {
  const { t } = useTranslation();
  const [value, setValue] = useState('');
  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        {description && <p style={{ marginTop: 0 }}>{description}</p>}
        <TextField autoFocus fullWidth multiline minRows={2} label={label} value={value} onChange={(e) => setValue(e.target.value)} inputProps={{ maxLength: 500 }} sx={{ mt: 1 }} />
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <CooldownButton variant="contained" color={destructive ? 'error' : 'primary'} disabled={required && value.trim().length < 3} onAction={() => onConfirm(value.trim()).then(() => setValue('')).catch(() => undefined)}>
          {confirmLabel ?? t('common.confirm')}
        </CooldownButton>
      </DialogActions>
    </Dialog>
  );
}
