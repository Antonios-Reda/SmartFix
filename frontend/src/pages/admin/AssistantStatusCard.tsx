import { Alert, Box, Button, Card, CardContent, CardHeader, Chip, CircularProgress, Stack, Typography } from '@mui/material';
import NetworkCheckIcon from '@mui/icons-material/NetworkCheck';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { adminApi } from '@/api/endpoints';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';

/**
 * Read-only view of the support assistant (Gemini) configuration plus a "Test connection" action.
 * Everything shown comes from GET /api/admin/assistant/status and POST /api/admin/assistant/probe — the API key
 * itself is never transmitted; it is configured on the server only (User Secrets / environment / Docker .env).
 */
export function AssistantStatusCard() {
  const { t } = useTranslation();
  const errorMessage = useErrorMessage();
  const status = useQuery({ queryKey: ['admin', 'assistant-status'], queryFn: adminApi.assistantStatus });
  const probe = useMutation({ mutationFn: adminApi.assistantProbe });

  const row = (label: string, value: React.ReactNode) => (
    <Stack direction="row" spacing={2} justifyContent="space-between" alignItems="center">
      <Typography variant="body2" color="text.secondary">
        {label}
      </Typography>
      <Typography variant="body2" component="div" sx={{ textAlign: 'end' }}>
        {value}
      </Typography>
    </Stack>
  );

  const data = status.data;
  const result = probe.data;
  const failureText = (code?: string | null) => (code ? t(`support.fallbackReasons.${code}`, { defaultValue: t('support.fallbackReasons.DEFAULT') }) : t('support.fallbackReasons.DEFAULT'));

  return (
    <Card>
      <CardHeader
        title={t('settings.assistantTitle')}
        subheader={t('settings.assistantHelp')}
        action={
          data ? (
            <Box sx={{ pt: 1, pr: 1 }}>
              <Chip size="small" color={data.configured ? 'success' : 'default'} variant={data.configured ? 'filled' : 'outlined'} label={data.configured ? t('settings.assistantConfiguredYes') : t('settings.assistantConfiguredNo')} />
            </Box>
          ) : undefined
        }
      />
      <CardContent>
        {status.isPending && <CircularProgress size={20} />}
        {status.isError && <Alert severity="error">{errorMessage(status.error)}</Alert>}
        {data && (
          <Stack spacing={1.5}>
            {row(t('settings.assistantModel'), <code dir="ltr">{data.model}</code>)}
            {row(t('settings.assistantEndpoint'), <code dir="ltr">{data.baseUrlHost}</code>)}
            {row(t('settings.assistantThinking'), <code dir="ltr">{data.thinkingLevel ?? t('settings.assistantModelDefault')}</code>)}
            {row(t('settings.assistantTimeout'), <span dir="ltr">{`${data.timeoutSeconds}s / ${data.maxRetries}`}</span>)}
            {row(t('settings.assistantLimits'), t('settings.assistantLimitsValue', { history: data.historyWindow, perHour: data.maxMessagesPerHour, maxInput: data.maxInputLength, maxOutput: data.maxOutputTokens }))}
            <Stack direction="row" spacing={1} alignItems="center" sx={{ pt: 1 }}>
              <Button variant="outlined" size="small" startIcon={probe.isPending ? <CircularProgress size={14} /> : <NetworkCheckIcon />} onClick={() => probe.mutate()} disabled={probe.isPending}>
                {t('settings.assistantProbe')}
              </Button>
              <Typography variant="caption" color="text.secondary">
                {t('settings.assistantProbeHint')}
              </Typography>
            </Stack>
            {probe.isError && <Alert severity="error">{errorMessage(probe.error)}</Alert>}
            {result && (
              <Alert severity={result.ok ? 'success' : 'warning'} data-testid="assistant-probe-result">
                <Typography variant="body2" fontWeight={600}>
                  {result.ok ? t('settings.assistantProbeOk', { model: result.model, ms: result.latencyMs }) : t('settings.assistantProbeFailed', { failure: failureText(result.failureCode) })}
                </Typography>
                {!result.ok && (
                  <Typography variant="caption" component="div" sx={{ mt: 0.5, fontFamily: 'monospace', wordBreak: 'break-word' }} dir="ltr">
                    {[result.failureCode, result.httpStatus ? t('settings.assistantProbeHttp', { status: result.httpStatus }) : null, result.detail].filter(Boolean).join(' · ')}
                  </Typography>
                )}
              </Alert>
            )}
          </Stack>
        )}
      </CardContent>
    </Card>
  );
}
