import { Alert, Box, Button, Chip, CircularProgress, IconButton, Paper, Stack, TextField, Typography } from '@mui/material';
import SendIcon from '@mui/icons-material/Send';
import { useMutation } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { chatApi } from '@/api/endpoints';
import type { ChatMessageDto, ChatSessionDto } from '@/api/types';
import { useErrorMessage } from '@/hooks/useApiErrorHandler';
import { pickName } from '@/i18n/format';

const MAX_CHARS = 1000;

/** Assistant messages written by the backend instead of the model carry a {"fallback":true,...} marker. */
export function isFallbackMessage(m: ChatMessageDto): boolean {
  return m.role === 'Assistant' && Boolean(m.structuredJson?.includes('"fallback":true'));
}

/**
 * Plain support assistant (Gemini via the backend). The first step is always the language choice;
 * replies are rendered as plain text only. Works in degraded mode when no API key is configured: the backend then
 * answers with a marked fallback message plus a stable ASSISTANT_* reason code that is translated here — never a
 * silent failure, never a raw provider error, never a key.
 */
export function SupportChatWidget({ height = 480 }: { height?: number }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const errorMessage = useErrorMessage();
  const [session, setSession] = useState<ChatSessionDto | null>(null);
  const [messages, setMessages] = useState<ChatMessageDto[]>([]);
  const [text, setText] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [fallbackReason, setFallbackReason] = useState<string | null>(null);
  const [suggestedCategory, setSuggestedCategory] = useState<{ id: number; name: string } | null>(null);
  const bottomRef = useRef<HTMLDivElement | null>(null);
  const fallbackText = (reason: string) => t(`support.fallbackReasons.${reason}`, { defaultValue: t('support.fallbackReasons.DEFAULT') });

  const start = useMutation({
    mutationFn: () => chatApi.createSession(),
    onSuccess: (s) => {
      setSession(s);
      setMessages(s.messages ?? []);
    },
    onError: (e) => setError(errorMessage(e)),
  });

  useEffect(() => {
    start.mutate();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  useEffect(() => {
    bottomRef.current?.scrollIntoView?.({ block: 'end' });
  }, [messages.length]);

  const setLanguage = useMutation({
    mutationFn: (language: 'ar' | 'en') => chatApi.setLanguage(session!.id, language),
    onSuccess: (s) => {
      setSession(s);
      setMessages(s.messages ?? []);
      setError(null);
    },
    onError: (e) => setError(errorMessage(e)),
  });

  const send = useMutation({
    mutationFn: (content: string) => chatApi.send(session!.id, content),
    onSuccess: (reply) => {
      setMessages((old) => [...old, reply.userMessage, reply.reply]);
      setSession((s) => (s ? { ...s, remainingMessagesThisHour: reply.remainingMessagesThisHour } : s));
      setText('');
      setError(null);
      setFallbackReason(reply.assistantStatus === 'FALLBACK' ? reply.fallbackReason ?? 'DEFAULT' : null);
      if (reply.classification) setSuggestedCategory({ id: reply.classification.categoryId, name: pickName(reply.classification.nameAr, reply.classification.nameEn) });
    },
    onError: (e) => setError(errorMessage(e)),
  });

  const submit = () => {
    const content = text.trim();
    if (!content || !session?.language || send.isPending) return;
    send.mutate(content);
  };

  return (
    <Paper variant="outlined" sx={{ display: 'flex', flexDirection: 'column', height }}>
      <Box sx={{ px: 2, py: 1.5, borderBottom: 1, borderColor: 'divider' }}>
        <Typography variant="subtitle1">{t('support.title')}</Typography>
        <Typography variant="caption" color="text.secondary">
          {session?.assistantAvailable === false ? t('support.degraded') : t('support.subtitle')}
        </Typography>
      </Box>
      <Box sx={{ flex: 1, overflowY: 'auto', p: 2, display: 'flex', flexDirection: 'column', gap: 1 }}>
        {start.isPending && <CircularProgress size={24} sx={{ m: 'auto' }} />}
        {session && !session.language && (
          <Box sx={{ m: 'auto', textAlign: 'center' }}>
            <Typography variant="body1" sx={{ mb: 2 }}>
              Choose your language / اختر لغتك
            </Typography>
            <Stack direction="row" spacing={1} justifyContent="center">
              <Button variant="outlined" onClick={() => setLanguage.mutate('ar')} disabled={setLanguage.isPending}>
                العربية
              </Button>
              <Button variant="outlined" onClick={() => setLanguage.mutate('en')} disabled={setLanguage.isPending}>
                English
              </Button>
            </Stack>
          </Box>
        )}
        {messages.map((m) => {
          const mine = m.role === 'User';
          const fallback = isFallbackMessage(m);
          return (
            <Box key={m.id} sx={{ alignSelf: mine ? 'flex-end' : 'flex-start', maxWidth: '85%' }}>
              <Paper
                elevation={0}
                sx={{
                  px: 1.5,
                  py: 1,
                  bgcolor: mine ? 'primary.main' : 'action.hover',
                  color: mine ? 'primary.contrastText' : 'text.primary',
                  borderRadius: 2,
                  ...(fallback ? { borderInlineStart: 3, borderColor: 'warning.main' } : {}),
                }}
              >
                <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>
                  {m.content}
                </Typography>
              </Paper>
              {fallback && (
                <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5 }}>
                  {t('support.systemMessage')}
                </Typography>
              )}
            </Box>
          );
        })}
        {suggestedCategory && (
          <Stack direction="row" spacing={1} alignItems="center" sx={{ mt: 1 }}>
            <Chip label={t('support.suggestedCategory', { name: suggestedCategory.name })} variant="outlined" />
            <Button size="small" onClick={() => navigate(`/customer/requests/new?categoryId=${suggestedCategory.id}`)}>
              {t('support.createRequest')}
            </Button>
          </Stack>
        )}
        <div ref={bottomRef} />
      </Box>
      {fallbackReason && (
        <Alert severity="warning" onClose={() => setFallbackReason(null)} sx={{ mx: 1.5, mb: 1 }} data-testid="assistant-fallback">
          <Typography variant="body2" fontWeight={600}>
            {t('support.fallbackTitle')}
          </Typography>
          <Typography variant="body2">{fallbackText(fallbackReason)}</Typography>
          {fallbackReason !== 'DEFAULT' && (
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5 }} dir="ltr">
              {t('support.fallbackCode', { code: fallbackReason })}
            </Typography>
          )}
        </Alert>
      )}
      {error && (
        <Alert severity="warning" onClose={() => setError(null)} sx={{ mx: 1.5, mb: 1 }}>
          {error}
        </Alert>
      )}
      <Stack direction="row" spacing={1} sx={{ p: 1.5, borderTop: 1, borderColor: 'divider' }} alignItems="flex-end">
        <TextField
          placeholder={session?.language ? t('support.placeholder') : t('support.chooseLanguageFirst')}
          value={text}
          onChange={(e) => setText(e.target.value.slice(0, MAX_CHARS))}
          disabled={!session?.language || send.isPending}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && !e.shiftKey) {
              e.preventDefault();
              submit();
            }
          }}
          multiline
          maxRows={4}
          helperText={session ? `${text.length}/${MAX_CHARS} · ${t('support.remaining', { count: session.remainingMessagesThisHour })}` : undefined}
          inputProps={{ maxLength: MAX_CHARS, 'aria-label': t('support.placeholder') }}
        />
        <IconButton color="primary" onClick={submit} disabled={!text.trim() || !session?.language || send.isPending} aria-label={t('chat.send')} sx={{ mb: session ? 2.5 : 0 }}>
          {send.isPending ? <CircularProgress size={20} /> : <SendIcon />}
        </IconButton>
      </Stack>
    </Paper>
  );
}
