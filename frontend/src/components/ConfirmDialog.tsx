import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, TextField } from '@mui/material';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { CooldownButton } from './CooldownButton';

interface ConfirmDialogProps {
  open: boolean;
  title: string;
  description?: string;
  confirmLabel?: string;
  destructive?: boolean;
  /** When set, a required text field (reason/note) is shown and passed to onConfirm. */
  reasonLabel?: string;
  reasonRequired?: boolean;
  onClose: () => void;
  onConfirm: (reason: string) => Promise<unknown> | unknown;
}

export function ConfirmDialog({ open, title, description, confirmLabel, destructive, reasonLabel, reasonRequired = true, onClose, onConfirm }: ConfirmDialogProps) {
  const { t } = useTranslation();
  const [reason, setReason] = useState('');
  const needsReason = Boolean(reasonLabel) && reasonRequired && reason.trim().length < 3;
  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="xs">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        {description && <DialogContentText sx={{ mb: reasonLabel ? 2 : 0 }}>{description}</DialogContentText>}
        {reasonLabel && (
          <TextField label={reasonLabel} value={reason} onChange={(e) => setReason(e.target.value)} multiline minRows={2} autoFocus inputProps={{ maxLength: 500 }} />
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <CooldownButton
          variant="contained"
          color={destructive ? 'error' : 'primary'}
          disabled={needsReason}
          onAction={async () => {
            await onConfirm(reason.trim());
            setReason('');
          }}
        >
          {confirmLabel ?? t('common.confirm')}
        </CooldownButton>
      </DialogActions>
    </Dialog>
  );
}
