import DashboardOutlinedIcon from '@mui/icons-material/DashboardOutlined';
import EngineeringOutlinedIcon from '@mui/icons-material/EngineeringOutlined';
import PeopleOutlineOutlinedIcon from '@mui/icons-material/PeopleOutlineOutlined';
import EventAvailableOutlinedIcon from '@mui/icons-material/EventAvailableOutlined';
import ReceiptLongOutlinedIcon from '@mui/icons-material/ReceiptLongOutlined';
import PaymentsOutlinedIcon from '@mui/icons-material/PaymentsOutlined';
import AccountBalanceWalletOutlinedIcon from '@mui/icons-material/AccountBalanceWalletOutlined';
import ReportProblemOutlinedIcon from '@mui/icons-material/ReportProblemOutlined';
import CategoryOutlinedIcon from '@mui/icons-material/CategoryOutlined';
import ForumOutlinedIcon from '@mui/icons-material/ForumOutlined';
import SettingsOutlinedIcon from '@mui/icons-material/SettingsOutlined';
import HistoryOutlinedIcon from '@mui/icons-material/HistoryOutlined';
import { useTranslation } from 'react-i18next';
import { PortalLayout } from './PortalLayout';

export function AdminLayout() {
  const { t } = useTranslation();
  return (
    <PortalLayout
      role="Admin"
      title={t('nav.adminPortal')}
      profilePath="/admin/settings"
      items={[
        { to: '/admin', label: t('nav.dashboard'), icon: <DashboardOutlinedIcon />, end: true },
        { to: '/admin/technicians', label: t('nav.technicians'), icon: <EngineeringOutlinedIcon /> },
        { to: '/admin/customers', label: t('nav.customers'), icon: <PeopleOutlineOutlinedIcon /> },
        { to: '/admin/bookings', label: t('nav.bookings'), icon: <EventAvailableOutlinedIcon /> },
        { to: '/admin/payments', label: t('nav.payments'), icon: <ReceiptLongOutlinedIcon /> },
        { to: '/admin/payouts', label: t('nav.payouts'), icon: <PaymentsOutlinedIcon /> },
        { to: '/admin/settlements', label: t('nav.settlements'), icon: <AccountBalanceWalletOutlinedIcon /> },
        { to: '/admin/complaints', label: t('nav.complaints'), icon: <ReportProblemOutlinedIcon /> },
        { to: '/admin/catalog', label: t('nav.catalog'), icon: <CategoryOutlinedIcon /> },
        { to: '/admin/community', label: t('nav.community'), icon: <ForumOutlinedIcon /> },
        { to: '/admin/audit-logs', label: t('nav.auditLogs'), icon: <HistoryOutlinedIcon /> },
        { to: '/admin/settings', label: t('nav.settings'), icon: <SettingsOutlinedIcon /> },
      ]}
    />
  );
}
