import { Alert, Box, Card, CardContent, CardHeader, Chip, Stack, TextField, Typography } from '@mui/material';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { complaintsApi } from '@/api/endpoints';
import { toApiError } from '@/api/errors';
import type { ComplaintDto, ComplaintResponseDto, UserRole } from '@/api/types';
import { CooldownButton } from '@/components/CooldownButton';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime, formatMoney } from '@/i18n/format';
import { useFieldMessage } from '@/pages/public/useFormErrors';

export const RESPONSE_MIN = 5;
export const RESPONSE_MAX = 2000;

function roleColor(role: UserRole): 'default' | 'primary' | 'secondary' {
  if (role === 'Admin') return 'secondary';
  if (role === 'Technician') return 'primary';
  return 'default';
}

function ResponseBubble({ response, me }: { response: ComplaintResponseDto; me: boolean }) {
  const { t } = useTranslation();
  return (
    <Box
      sx={{
        p: 1.5,
        borderRadius: 2,
        maxWidth: '92%',
        alignSelf: me ? 'flex-end' : 'flex-start',
        bgcolor: response.senderRole === 'Admin' ? 'secondary.50' : me ? 'primary.50' : 'action.hover',
        border: 1,
        borderColor: 'divider',
      }}
    >
      <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 0.5 }} useFlexGap flexWrap="wrap">
        <Chip size="small" color={roleColor(response.senderRole)} variant="outlined" label={t(`complaints.role.${response.senderRole}`, { defaultValue: response.senderRole })} />
        <Typography variant="caption" color="text.secondary">
          {response.senderName ? `${response.senderName} · ` : ''}{formatDateTime(response.createdAt)}
        </Typography>
      </Stack>
      <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>{response.content}</Typography>
    </Box>
  );
}

/**
 * Chronological complaint timeline (filed → responses → resolution) plus the append-only reply box.
 * Responses never change the complaint status: only an administrator resolves a complaint.
 * `role` is the viewer's role (used to align own messages and to decide whose turn it is); the server decides who may post.
 */
export function ComplaintThread({ complaint, role, onUpdated, canRespond = true }: { complaint: ComplaintDto; role: UserRole; onUpdated?: (c: ComplaintDto) => void; canRespond?: boolean }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const message = useFieldMessage();
  const { enqueueSnackbar } = useSnackbar();
  const [content, setContent] = useState('');
  const [fieldError, setFieldError] = useState<string | undefined>();
  const responses = complaint.responses ?? [];
  const closed = complaint.status === 'RESOLVED';

  const send = useMutation({
    mutationFn: () => complaintsApi.respond(complaint.id, content.trim()),
    onSuccess: (data) => {
      setContent('');
      setFieldError(undefined);
      queryClient.setQueryData(['complaint', String(complaint.id)], data);
      void queryClient.invalidateQueries({ queryKey: ['complaints'] });
      void queryClient.invalidateQueries({ queryKey: ['admin', 'complaint', complaint.id] });
      void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      enqueueSnackbar(t('complaints.sent'), { variant: 'success' });
      onUpdated?.(data);
    },
    onError: (e) => {
      const apiError = toApiError(e);
      const code = apiError.fieldErrors().content;
      if (code) setFieldError(code);
      else handleError(e);
    },
  });

  const trimmed = content.trim();
  const tooShort = trimmed.length > 0 && trimmed.length < RESPONSE_MIN;
  const valid = trimmed.length >= RESPONSE_MIN && trimmed.length <= RESPONSE_MAX;

  return (
    <Card>
      <CardHeader
        title={t('complaints.timeline')}
        subheader={`${t('complaints.lastUpdate')}: ${formatDateTime(complaint.updatedAt ?? complaint.createdAt)}`}
        action={
          role === 'Technician' && !closed ? (
            <Chip size="small" color={complaint.technicianResponseRequired ? 'warning' : 'success'} label={complaint.technicianResponseRequired ? t('complaints.responseRequired') : t('complaints.responded')} />
          ) : undefined
        }
      />
      <CardContent>
        <Stack spacing={1.5}>
          <Box sx={{ p: 1.5, borderRadius: 2, bgcolor: 'action.hover', alignSelf: role === 'Customer' ? 'flex-end' : 'flex-start', maxWidth: '92%', border: 1, borderColor: 'divider' }}>
            <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 0.5 }} useFlexGap flexWrap="wrap">
              <Chip size="small" variant="outlined" label={t('complaints.role.Customer')} />
              <Typography variant="caption" color="text.secondary">{complaint.customerName ? `${complaint.customerName} · ` : ''}{t('complaints.filed')} · {formatDateTime(complaint.createdAt)}</Typography>
            </Stack>
            <Typography variant="subtitle2">{complaint.subject}</Typography>
            <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>{complaint.description}</Typography>
          </Box>

          {responses.length === 0 && !closed && (
            <Typography variant="body2" color="text.secondary">{t('complaints.noResponses')}</Typography>
          )}
          {responses.map((r) => (
            <ResponseBubble key={r.id} response={r} me={r.senderRole === role} />
          ))}

          {closed && (
            <Box sx={{ p: 1.5, borderRadius: 2, bgcolor: 'success.50', border: 1, borderColor: 'success.light' }}>
              <Stack direction="row" spacing={1} alignItems="center" sx={{ mb: 0.5 }} useFlexGap flexWrap="wrap">
                <Chip size="small" color="secondary" variant="outlined" label={t('complaints.role.Admin')} />
                <Typography variant="caption" color="text.secondary">{t('complaints.resolved')} · {formatDateTime(complaint.resolvedAt)}</Typography>
              </Stack>
              <Typography variant="subtitle2">{t('complaints.adminDecision')}</Typography>
              <Typography variant="body2">
                {complaint.resolutionAction ? t(`complaints.actions.${complaint.resolutionAction}`) : '—'}
                {complaint.refundAmount != null && ` · ${t('complaints.refund')}: ${formatMoney(complaint.refundAmount)}`}
              </Typography>
              {complaint.resolutionNote && <Typography variant="body2" color="text.secondary" sx={{ whiteSpace: 'pre-wrap' }}>{complaint.resolutionNote}</Typography>}
            </Box>
          )}

          {closed ? (
            <Alert severity="info">{t('complaints.closedForResponses')}</Alert>
          ) : canRespond ? (
            <Stack
              component="form"
              spacing={1}
              noValidate
              onSubmit={(e) => {
                e.preventDefault();
                if (valid && !send.isPending) send.mutate();
              }}
            >
              <TextField
                label={t('complaints.respond')}
                placeholder={t('complaints.responsePlaceholder')}
                value={content}
                onChange={(e) => { setContent(e.target.value); if (fieldError) setFieldError(undefined); }}
                multiline
                minRows={3}
                inputProps={{ maxLength: RESPONSE_MAX, 'aria-label': t('complaints.respond') }}
                error={Boolean(fieldError) || tooShort}
                helperText={fieldError ? message(fieldError) : tooShort ? message('RESPONSE_TOO_SHORT') : `${trimmed.length}/${RESPONSE_MAX}`}
              />
              <Stack direction="row" spacing={2} alignItems="center" justifyContent="space-between" useFlexGap flexWrap="wrap">
                {role === 'Technician' && <Typography variant="caption" color="text.secondary">{t('complaints.cannotEdit')}</Typography>}
                <CooldownButton type="submit" variant="contained" disabled={!valid || send.isPending} onAction={async () => { if (valid) await send.mutateAsync().catch(() => undefined); }} sx={{ ml: 'auto' }}>
                  {t('complaints.send')}
                </CooldownButton>
              </Stack>
            </Stack>
          ) : null}
        </Stack>
      </CardContent>
    </Card>
  );
}
