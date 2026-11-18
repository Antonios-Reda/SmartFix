import { Typography, type TypographyProps } from '@mui/material';
import { formatMoney } from '@/i18n/format';

export function MoneyText({ amount, currency = 'EGP', ...props }: { amount: number | null | undefined; currency?: string | null } & TypographyProps) {
  return (
    <Typography component="span" {...props}>
      {formatMoney(amount, currency ?? 'EGP')}
    </Typography>
  );
}
