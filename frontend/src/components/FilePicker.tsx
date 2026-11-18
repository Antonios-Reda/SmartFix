import { Box, Button, Chip, FormHelperText, Stack, Typography } from '@mui/material';
import UploadFileOutlinedIcon from '@mui/icons-material/UploadFileOutlined';
import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';

interface FilePickerProps {
  label: string;
  files: File[];
  onChange: (files: File[]) => void;
  accept?: string;
  multiple?: boolean;
  maxFiles?: number;
  maxSizeMb?: number;
  helperText?: string;
  error?: string;
  disabled?: boolean;
}

/** Accessible file input with client-side size/count checks (the server re-validates every file). */
export function FilePicker({ label, files, onChange, accept = 'image/jpeg,image/png,image/webp', multiple = false, maxFiles = 5, maxSizeMb = 5, helperText, error, disabled }: FilePickerProps) {
  const { t } = useTranslation();
  const id = useId();
  const [rejection, setRejection] = useState<string | null>(null);
  const allowedTypes = accept.split(',').map((x) => x.trim().toLowerCase()).filter(Boolean);
  const typeAllowed = (f: File) => allowedTypes.length === 0 || allowedTypes.some((a) => (a.endsWith('/*') ? f.type.startsWith(a.slice(0, -1)) : a.startsWith('.') ? f.name.toLowerCase().endsWith(a) : f.type === a));
  const handle = (list: FileList | null) => {
    if (!list) return;
    const incoming = Array.from(list);
    const tooLarge = incoming.some((f) => f.size > maxSizeMb * 1024 * 1024);
    const badType = incoming.some((f) => !typeAllowed(f));
    const valid = incoming.filter((f) => f.size <= maxSizeMb * 1024 * 1024 && typeAllowed(f));
    const next = multiple ? [...files, ...valid] : valid.slice(0, 1);
    const tooMany = next.length > maxFiles;
    setRejection(tooLarge ? t('errors.FILE_TOO_LARGE') : badType ? t('errors.FILE_TYPE_NOT_ALLOWED') : tooMany ? t('errors.TOO_MANY_FILES') : null);
    onChange(next.slice(0, maxFiles));
  };
  return (
    <Box>
      <input id={id} type="file" accept={accept} multiple={multiple} hidden disabled={disabled} data-testid="file-input" onChange={(e) => { handle(e.target.files); e.target.value = ''; }} />
      <label htmlFor={id}>
        <Button component="span" variant="outlined" startIcon={<UploadFileOutlinedIcon />} disabled={disabled || files.length >= maxFiles}>
          {label}
        </Button>
      </label>
      <Typography variant="caption" color="text.secondary" sx={{ display: 'inline-block', marginInlineStart: 1.5 }}>
        {t('files.limits', { count: maxFiles, size: maxSizeMb })}
      </Typography>
      {files.length > 0 && (
        <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap" sx={{ mt: 1 }}>
          {files.map((f, index) => (
            <Chip key={`${f.name}-${index}`} label={`${f.name} (${(f.size / 1024).toFixed(0)} KB)`} onDelete={disabled ? undefined : () => onChange(files.filter((_, i) => i !== index))} />
          ))}
        </Stack>
      )}
      {(error || rejection || helperText) && <FormHelperText error={Boolean(error || rejection)}>{error ?? rejection ?? helperText}</FormHelperText>}
    </Box>
  );
}
