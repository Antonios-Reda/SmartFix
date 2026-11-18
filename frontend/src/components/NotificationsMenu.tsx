import { Badge, Box, Button, Divider, IconButton, List, ListItemButton, ListItemText, Popover, Tooltip, Typography } from '@mui/material';
import NotificationsNoneOutlinedIcon from '@mui/icons-material/NotificationsNoneOutlined';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { notificationsApi } from '@/api/endpoints';
import type { NotificationDto, UserRole } from '@/api/types';
import { formatRelative } from '@/i18n/format';
import { useSignalR } from '@/hooks/useSignalR';
import { homePathFor } from '@/auth/AuthContext';

function targetFor(role: UserRole, n: NotificationDto): string | null {
  const base = homePathFor(role);
  if (n.referenceType === 'Booking' && n.referenceId) return `${base}/bookings/${n.referenceId}`;
  if (n.referenceType === 'Complaint' && n.referenceId) return `${base}/complaints/${n.referenceId}`;
  if (n.referenceType === 'Payment' && n.referenceId) return role === 'Admin' ? `${base}/payments` : null;
  if (n.referenceType === 'Technician') return role === 'Technician' ? `${base}/verification` : `${base}/technicians/${n.referenceId}`;
  if (n.referenceType === 'Payout') return role === 'Technician' ? `${base}/earnings` : `${base}/payouts`;
  return null;
}

export function NotificationsMenu({ role }: { role: UserRole }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { enqueueSnackbar } = useSnackbar();
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);

  const { data } = useQuery({ queryKey: ['notifications', 'menu'], queryFn: () => notificationsApi.list({ page: 1, pageSize: 10 }), refetchInterval: 60_000 });
  const unread = data?.items.filter((n) => !n.isRead).length ?? 0;

  useSignalR('/hubs/notifications', {
    NotificationCreated: (n: NotificationDto) => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      enqueueSnackbar(t(`notifications.types.${n.type}`, { defaultValue: t('notifications.new') }), { variant: 'info' });
    },
  });

  const markRead = useMutation({ mutationFn: (id: number) => notificationsApi.markRead(id), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['notifications'] }) });
  const markAll = useMutation({ mutationFn: () => notificationsApi.markAllRead(), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['notifications'] }) });

  return (
    <>
      <Tooltip title={t('notifications.title')}>
        <IconButton color="inherit" onClick={(e) => setAnchor(e.currentTarget)} aria-label={t('notifications.title')}>
          <Badge badgeContent={unread} color="secondary" max={9}>
            <NotificationsNoneOutlinedIcon />
          </Badge>
        </IconButton>
      </Tooltip>
      <Popover open={Boolean(anchor)} anchorEl={anchor} onClose={() => setAnchor(null)} anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }} slotProps={{ paper: { sx: { width: 360, maxWidth: '95vw' } } }}>
        <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', px: 2, py: 1.5 }}>
          <Typography variant="subtitle1">{t('notifications.title')}</Typography>
          <Button size="small" onClick={() => markAll.mutate()} disabled={unread === 0}>
            {t('notifications.markAllRead')}
          </Button>
        </Box>
        <Divider />
        <List dense disablePadding sx={{ maxHeight: 400, overflow: 'auto' }}>
          {(data?.items ?? []).length === 0 && (
            <Typography variant="body2" color="text.secondary" sx={{ p: 2 }}>
              {t('notifications.empty')}
            </Typography>
          )}
          {data?.items.map((n) => (
            <ListItemButton
              key={n.id}
              selected={!n.isRead}
              onClick={() => {
                if (!n.isRead) markRead.mutate(n.id);
                const target = targetFor(role, n);
                setAnchor(null);
                if (target) navigate(target);
              }}
            >
              <ListItemText
                primary={t(`notifications.types.${n.type}`, { defaultValue: n.type })}
                secondary={formatRelative(n.createdAt)}
                primaryTypographyProps={{ fontWeight: n.isRead ? 400 : 600, variant: 'body2' }}
              />
            </ListItemButton>
          ))}
        </List>
      </Popover>
    </>
  );
}
