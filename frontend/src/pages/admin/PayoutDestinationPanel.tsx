import ContentCopyOutlinedIcon from '@mui/icons-material/ContentCopyOutlined';
import { Alert, Box, Chip, IconButton, Stack, Tooltip, Typography } from '@mui/material';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { PaymentMethod, PayoutDestinationDto, PayoutDestinationSnapshotDto, TechnicianPayoutDetailsDto } from '@/api/types';
import { formatDateTime } from '@/i18n/format';

function CopyButton({ value }: { value: string }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);
  if (typeof navigator === 'undefined' || !navigator.clipboard) return null;
  return (
    <Tooltip title={copied ? t('payoutDetails.copied') : t('payoutDetails.copy')}>
      <IconButton
        size="small"
        aria-label={t('payoutDetails.copy')}
        onClick={() => {
          void navigator.clipboard.writeText(value).then(() => {
            setCopied(true);
            setTimeout(() => setCopied(false), 1500);
          });
        }}
      >
        <ContentCopyOutlinedIcon fontSize="inherit" />
      </IconButton>
    </Tooltip>
  );
}

export function DestinationRow({ label, value, copyable = false }: { label: string; value?: string | null; copyable?: boolean }) {
  if (!value) return null;
  return (
    <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={2}>
      <Typography variant="body2" color="text.secondary">{label}</Typography>
      <Stack direction="row" alignItems="center" spacing={0.5}>
        <Typography variant="body2" fontWeight={600} sx={{ direction: 'ltr', unicodeBidi: 'isolate', textAlign: 'end', wordBreak: 'break-all' }}>{value}</Typography>
        {copyable && <CopyButton value={value} />}
      </Stack>
    </Stack>
  );
}

/** Compact, masked destination summary for list rows (admin payouts list, technician earnings). */
export function DestinationSummary({ destination }: { destination: PayoutDestinationDto | null | undefined }) {
  const { t } = useTranslation();
  if (!destination) return <Typography variant="caption" color="text.secondary">—</Typography>;
  if (destination.state === 'MISSING') return <Chip size="small" color="warning" variant="outlined" label={t('payoutDetails.notConfigured')} />;
  if (destination.state === 'UNAVAILABLE') return <Chip size="small" variant="outlined" label={t('payoutDetails.unavailable')} />;
  const identifier = destination.method === 'INSTAPAY' ? destination.instaPayIdentifierMasked : destination.accountNumberMasked ?? destination.ibanMasked;
  return (
    <Stack spacing={0.25}>
      <Typography variant="body2">
        {destination.method ? t(`paymentMethod.${destination.method}`) : ''}
        {destination.bankName ? ` · ${destination.bankName}` : ''}
      </Typography>
      <Typography variant="caption" color="text.secondary" sx={{ direction: 'ltr', unicodeBidi: 'isolate', display: 'inline-block' }}>{identifier}</Typography>
      {destination.holderName && <Typography variant="caption" color="text.secondary">{destination.holderName}</Typography>}
      {destination.state === 'CONFIGURED' && destination.hasAlternative && (
        <Typography variant="caption" color="text.secondary">{t('payoutDetails.alternative')}</Typography>
      )}
      {destination.state === 'SNAPSHOT' && destination.source && (
        <Typography variant="caption" color="text.secondary">{t(`payoutDetails.source.${destination.source}`)}</Typography>
      )}
    </Stack>
  );
}

/**
 * The full account for one method, exactly as the administrator must type it into the bank / InstaPay app.
 * Returns null when the technician has not configured that method.
 */
export function ConfiguredAccount({ details, method }: { details: TechnicianPayoutDetailsDto; method: PaymentMethod }) {
  const { t } = useTranslation();
  if (method === 'INSTAPAY' && details.instaPay) {
    const a = details.instaPay;
    return (
      <Stack spacing={0.75}>
        <DestinationRow label={t('payoutDetails.instaPayIdentifier')} value={a.identifier ?? a.identifierMasked} copyable={Boolean(a.identifier)} />
        <DestinationRow label={t('payoutDetails.instaPayMobile')} value={a.mobile ?? a.mobileMasked} copyable={Boolean(a.mobile)} />
        <DestinationRow label={t('payoutDetails.holderName')} value={a.holderName} />
      </Stack>
    );
  }
  if (method === 'BANK_TRANSFER' && details.bank) {
    const b = details.bank;
    return (
      <Stack spacing={0.75}>
        <DestinationRow label={t('payoutDetails.bankName')} value={b.bankName} />
        <DestinationRow label={t('payoutDetails.beneficiaryName')} value={b.beneficiaryName} />
        <DestinationRow label={t('payoutDetails.accountNumber')} value={b.accountNumber ?? b.accountNumberMasked} copyable={Boolean(b.accountNumber)} />
        <DestinationRow label={t('payoutDetails.iban')} value={b.iban ?? b.ibanMasked} copyable={Boolean(b.iban)} />
      </Stack>
    );
  }
  return null;
}

/** Immutable record of where a PAID payout was sent. */
export function SnapshotView({ snapshot }: { snapshot: PayoutDestinationSnapshotDto }) {
  const { t } = useTranslation();
  return (
    <Box sx={{ p: 2, borderRadius: 1, border: 1, borderColor: 'divider' }}>
      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }} spacing={1} useFlexGap flexWrap="wrap">
        <Typography variant="subtitle2">{t('payoutDetails.snapshot')} · {t(`paymentMethod.${snapshot.method}`)}</Typography>
        <Chip size="small" variant="outlined" label={t(`payoutDetails.source.${snapshot.source}`)} />
      </Stack>
      {snapshot.decryptionFailed && <Alert severity="warning" sx={{ mb: 1 }}>{t('payoutDetails.decryptionFailed')}</Alert>}
      <Stack spacing={0.75}>
        <DestinationRow label={t('payoutDetails.holderName')} value={snapshot.holderName} />
        <DestinationRow label={t('payoutDetails.bankName')} value={snapshot.bankName} />
        <DestinationRow label={snapshot.method === 'INSTAPAY' ? t('payoutDetails.instaPayIdentifier') : t('payoutDetails.accountNumber')} value={snapshot.accountIdentifier ?? snapshot.accountIdentifierMasked} />
        <DestinationRow label={t('payoutDetails.iban')} value={snapshot.iban ?? snapshot.ibanMasked} />
        <DestinationRow label={t('payoutDetails.instaPayMobile')} value={snapshot.mobile ?? snapshot.mobileMasked} />
        <DestinationRow label={t('payouts.bankReference')} value={snapshot.transferReference} />
      </Stack>
      <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 1 }}>
        {t('payoutDetails.recordedBy', { id: snapshot.recordedByAdminId, date: formatDateTime(snapshot.recordedAt) })}
      </Typography>
      <Typography variant="caption" color="text.secondary" display="block">{t('payoutDetails.snapshotHint')}</Typography>
    </Box>
  );
}
