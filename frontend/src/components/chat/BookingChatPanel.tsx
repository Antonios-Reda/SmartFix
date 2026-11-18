import { Box, IconButton, Paper, Stack, TextField, Typography } from '@mui/material';
import SendIcon from '@mui/icons-material/Send';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { bookingsApi } from '@/api/endpoints';
import type { MessageDto, UserRole } from '@/api/types';
import { formatTime } from '@/i18n/format';
import { useSignalR } from '@/hooks/useSignalR';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';

/**
 * Per-booking chat: history from the REST API (persisted), live updates through the chat hub,
 * sending through the REST endpoint so every message is stored before it is broadcast.
 */
export function BookingChatPanel({ bookingId, role, readOnly = false, height = 360 }: { bookingId: number; role: UserRole; readOnly?: boolean; height?: number }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [text, setText] = useState('');
  const bottomRef = useRef<HTMLDivElement | null>(null);

  const { data: messages = [] } = useQuery({ queryKey: ['booking', bookingId, 'messages'], queryFn: () => bookingsApi.messages(bookingId, { take: 100 }) });

  useSignalR(
    '/hubs/chat',
    {
      ReceiveMessage: (message: MessageDto) => {
        if (message.bookingId !== bookingId) return;
        queryClient.setQueryData<MessageDto[]>(['booking', bookingId, 'messages'], (old = []) => (old.some((m) => m.id === message.id) ? old : [...old, message]));
      },
    },
    true,
    async (connection) => {
      await connection.invoke('JoinBooking', bookingId);
    },
  );

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ block: 'end' });
  }, [messages.length]);

  useEffect(() => {
    if (!readOnly && messages.some((m) => m.senderRole !== role && !m.readAt)) void bookingsApi.markRead(bookingId).catch(() => undefined);
  }, [bookingId, messages, readOnly, role]);

  const send = useMutation({
    mutationFn: (content: string) => bookingsApi.sendMessage(bookingId, content),
    onSuccess: (message) => {
      setText('');
      queryClient.setQueryData<MessageDto[]>(['booking', bookingId, 'messages'], (old = []) => (old.some((m) => m.id === message.id) ? old : [...old, message]));
    },
    onError: handleError,
  });

  const submit = () => {
    const content = text.trim();
    if (!content || send.isPending) return;
    send.mutate(content);
  };

  return (
    <Paper variant="outlined" sx={{ display: 'flex', flexDirection: 'column', height }}>
      <Box sx={{ flex: 1, overflowY: 'auto', p: 2, display: 'flex', flexDirection: 'column', gap: 1 }}>
        {messages.length === 0 && (
          <Typography variant="body2" color="text.secondary" textAlign="center" sx={{ my: 'auto' }}>
            {t('chat.empty')}
          </Typography>
        )}
        {messages.map((m) => {
          const mine = m.senderRole === role;
          return (
            <Box key={m.id} sx={{ alignSelf: mine ? 'flex-end' : 'flex-start', maxWidth: '80%' }}>
              <Paper elevation={0} sx={{ px: 1.5, py: 1, bgcolor: mine ? 'primary.main' : 'action.hover', color: mine ? 'primary.contrastText' : 'text.primary', borderRadius: 2 }}>
                {!mine && (
                  <Typography variant="caption" sx={{ display: 'block', opacity: 0.8 }}>
                    {m.senderName}
                  </Typography>
                )}
                <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>
                  {m.content}
                </Typography>
                <Typography variant="caption" sx={{ display: 'block', textAlign: 'end', opacity: 0.7 }}>
                  {formatTime(m.sentAt)}
                </Typography>
              </Paper>
            </Box>
          );
        })}
        <div ref={bottomRef} />
      </Box>
      {!readOnly && (
        <Stack direction="row" spacing={1} sx={{ p: 1.5, borderTop: 1, borderColor: 'divider' }}>
          <TextField
            placeholder={t('chat.placeholder')}
            value={text}
            onChange={(e) => setText(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                submit();
              }
            }}
            multiline
            maxRows={4}
            inputProps={{ maxLength: 2000, 'aria-label': t('chat.placeholder') }}
          />
          <IconButton color="primary" onClick={submit} disabled={!text.trim() || send.isPending} aria-label={t('chat.send')}>
            <SendIcon sx={{ transform: 'scaleX(var(--dir-scale, 1))' }} />
          </IconButton>
        </Stack>
      )}
    </Paper>
  );
}
