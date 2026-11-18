import { Chip, type ChipProps } from '@mui/material';
import { useTranslation } from 'react-i18next';

type Kind = 'booking' | 'payment' | 'request' | 'complaint' | 'verification' | 'payout' | 'account' | 'content' | 'settlement' | 'debt';

const colors: Record<string, ChipProps['color']> = {
  REQUESTED: 'info', ACCEPTED: 'primary', ON_THE_WAY: 'secondary', ARRIVED: 'secondary', IN_PROGRESS: 'warning', COMPLETED: 'success', CLOSED: 'default',
  DECLINED: 'error', CANCELLED: 'default',
  PENDING_PAYMENT: 'warning', AWAITING_VERIFICATION: 'info', PAID: 'success', REJECTED: 'error',
  PENDING_VERIFICATION: 'info', VERIFIED: 'success', OUTSTANDING: 'warning', SETTLED: 'success',
  Open: 'info', Booked: 'primary', Completed: 'success', Cancelled: 'default',
  OPEN: 'warning', UNDER_REVIEW: 'info', RESOLVED: 'success',
  PendingVerification: 'warning', Verified: 'success', Rejected: 'error',
  PENDING: 'default', AVAILABLE: 'primary',
  Active: 'success', Blocked: 'error',
  Visible: 'success', Hidden: 'warning', Deleted: 'default',
};

export function StatusChip({ kind, value, size = 'small' }: { kind: Kind; value: string | null | undefined; size?: ChipProps['size'] }) {
  const { t } = useTranslation();
  if (!value) return null;
  return <Chip size={size} color={colors[value] ?? 'default'} variant="outlined" label={t(`status.${kind}.${value}`, { defaultValue: value })} />;
}
