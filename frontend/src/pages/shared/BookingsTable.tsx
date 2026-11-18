import { Card, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from '@mui/material';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import type { BookingSummaryDto, UserRole } from '@/api/types';
import { StatusChip } from '@/components/StatusChip';
import { EmptyState } from '@/components/EmptyState';
import { formatDateTime, formatMoney, pickName } from '@/i18n/format';
import { homePathFor } from '@/auth/AuthContext';

/** Reusable bookings list used by all three portals; the counter-party column depends on the viewer role. */
export function BookingsTable({ items, role }: { items: BookingSummaryDto[]; role: UserRole }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  if (items.length === 0) return <EmptyState title={t('bookings.empty')} />;
  return (
    <Card>
      <TableContainer>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>#</TableCell>
              <TableCell>{t('bookings.service')}</TableCell>
              {role !== 'Customer' && <TableCell>{t('roles.Customer')}</TableCell>}
              {role !== 'Technician' && <TableCell>{t('roles.Technician')}</TableCell>}
              <TableCell>{t('bookings.preferredDate')}</TableCell>
              <TableCell>{t('bookings.total')}</TableCell>
              <TableCell>{t('bookings.status')}</TableCell>
              <TableCell>{t('payments.status')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {items.map((b) => (
              <TableRow key={b.id} hover sx={{ cursor: 'pointer' }} onClick={() => navigate(`${homePathFor(role)}/bookings/${b.id}`)}>
                <TableCell>{b.id}</TableCell>
                <TableCell>
                  <Typography variant="body2" fontWeight={600}>
                    {pickName(b.serviceNameAr, b.serviceNameEn)}
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    {pickName(b.areaNameAr, b.areaNameEn)}
                    {b.isUrgent ? ` · ${t('requests.urgent')}` : ''}
                  </Typography>
                </TableCell>
                {role !== 'Customer' && <TableCell>{b.customer?.displayName}</TableCell>}
                {role !== 'Technician' && <TableCell>{b.technician?.displayName}</TableCell>}
                <TableCell>{formatDateTime(b.preferredDate)}</TableCell>
                <TableCell>{formatMoney(b.totalAmount, b.currency ?? 'EGP')}</TableCell>
                <TableCell>
                  <StatusChip kind="booking" value={b.status} />
                </TableCell>
                <TableCell>
                  <StatusChip kind="payment" value={b.paymentStatus} />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>
    </Card>
  );
}
