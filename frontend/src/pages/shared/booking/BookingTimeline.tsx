import { Box, Stack, Typography } from '@mui/material';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import RadioButtonUncheckedIcon from '@mui/icons-material/RadioButtonUnchecked';
import { useTranslation } from 'react-i18next';
import type { BookingDetailDto } from '@/api/types';
import { formatDateTime } from '@/i18n/format';

const STEPS: { status: string; field: keyof BookingDetailDto }[] = [
  { status: 'REQUESTED', field: 'createdAt' },
  { status: 'ACCEPTED', field: 'acceptedAt' },
  { status: 'ON_THE_WAY', field: 'onTheWayAt' },
  { status: 'ARRIVED', field: 'arrivedAt' },
  { status: 'IN_PROGRESS', field: 'startedAt' },
  { status: 'COMPLETED', field: 'completedAt' },
  { status: 'CLOSED', field: 'closedAt' },
];

export function BookingTimeline({ booking }: { booking: BookingDetailDto }) {
  const { t } = useTranslation();
  const terminal = booking.status === 'DECLINED' || booking.status === 'CANCELLED';
  return (
    <Stack spacing={1}>
      {STEPS.map((step) => {
        const at = booking[step.field] as string | null | undefined;
        const done = Boolean(at);
        return (
          <Stack key={step.status} direction="row" spacing={1.5} alignItems="center" sx={{ opacity: done ? 1 : 0.55 }}>
            {done ? <CheckCircleOutlineIcon color="success" fontSize="small" /> : <RadioButtonUncheckedIcon fontSize="small" />}
            <Box sx={{ flex: 1 }}>
              <Typography variant="body2" fontWeight={done ? 600 : 400}>
                {t(`status.booking.${step.status}`)}
              </Typography>
              {at && (
                <Typography variant="caption" color="text.secondary">
                  {formatDateTime(at)}
                </Typography>
              )}
            </Box>
          </Stack>
        );
      })}
      {terminal && (
        <Typography variant="body2" color="error">
          {t(`status.booking.${booking.status}`)} · {formatDateTime(booking.declinedAt ?? booking.cancelledAt)}
          {(booking.declineReason || booking.cancelReason) && ` — ${booking.declineReason ?? booking.cancelReason}`}
        </Typography>
      )}
    </Stack>
  );
}
