import { Divider, Stack, Typography } from '@mui/material';
import { useTranslation } from 'react-i18next';
import type { PriceQuoteDto } from '@/api/types';
import { formatMoney, formatNumber, formatPercent } from '@/i18n/format';

/** Server-computed price breakdown (never recalculated on the client). */
export function QuoteBreakdown({ quote, showCommission = false }: { quote: PriceQuoteDto; showCommission?: boolean }) {
  const { t } = useTranslation();
  const currency = quote.currency ?? 'EGP';
  const Row = ({ label, value, strong }: { label: string; value: string; strong?: boolean }) => (
    <Stack direction="row" justifyContent="space-between">
      <Typography variant="body2" fontWeight={strong ? 700 : 400}>
        {label}
      </Typography>
      <Typography variant="body2" fontWeight={strong ? 700 : 400}>
        {value}
      </Typography>
    </Stack>
  );
  return (
    <Stack spacing={0.75}>
      <Row label={`${t('pricing.unitPrice')} (${t(`pricingUnit.${quote.pricingUnit}`)})`} value={formatMoney(quote.unitPrice, currency)} />
      <Row label={t('pricing.quantity')} value={formatNumber(quote.quantity, 2)} />
      <Row label={t('pricing.base')} value={formatMoney(quote.baseAmount, currency)} />
      {quote.isUrgent && <Row label={`${t('pricing.urgentFee')} (${formatPercent(quote.urgentRate)})`} value={formatMoney(quote.urgentFee, currency)} />}
      <Divider />
      <Row label={t('pricing.total')} value={formatMoney(quote.totalAmount, currency)} strong />
      {showCommission && (
        <>
          <Row label={`${t('pricing.commission')} (${formatPercent(quote.commissionRate)})`} value={formatMoney(quote.commissionAmount, currency)} />
          <Row label={t('pricing.payout')} value={formatMoney(quote.technicianPayout, currency)} strong />
        </>
      )}
    </Stack>
  );
}
