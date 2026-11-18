import DashboardOutlinedIcon from '@mui/icons-material/DashboardOutlined';
import AddCircleOutlineIcon from '@mui/icons-material/AddCircleOutline';
import ListAltOutlinedIcon from '@mui/icons-material/ListAltOutlined';
import EventAvailableOutlinedIcon from '@mui/icons-material/EventAvailableOutlined';
import ReportProblemOutlinedIcon from '@mui/icons-material/ReportProblemOutlined';
import FavoriteBorderOutlinedIcon from '@mui/icons-material/FavoriteBorderOutlined';
import SupportAgentOutlinedIcon from '@mui/icons-material/SupportAgentOutlined';
import PersonOutlineOutlinedIcon from '@mui/icons-material/PersonOutlineOutlined';
import { useTranslation } from 'react-i18next';
import { PortalLayout } from './PortalLayout';

export function CustomerLayout() {
  const { t } = useTranslation();
  return (
    <PortalLayout
      role="Customer"
      title={t('nav.customerPortal')}
      profilePath="/customer/profile"
      items={[
        { to: '/customer', label: t('nav.dashboard'), icon: <DashboardOutlinedIcon />, end: true },
        { to: '/customer/requests/new', label: t('nav.newRequest'), icon: <AddCircleOutlineIcon /> },
        { to: '/customer/requests', label: t('nav.myRequests'), icon: <ListAltOutlinedIcon />, end: true },
        { to: '/customer/bookings', label: t('nav.bookings'), icon: <EventAvailableOutlinedIcon /> },
        { to: '/customer/complaints', label: t('nav.complaints'), icon: <ReportProblemOutlinedIcon /> },
        { to: '/customer/favorites', label: t('nav.favorites'), icon: <FavoriteBorderOutlinedIcon /> },
        { to: '/customer/support', label: t('nav.support'), icon: <SupportAgentOutlinedIcon /> },
        { to: '/customer/profile', label: t('nav.profile'), icon: <PersonOutlineOutlinedIcon /> },
      ]}
    />
  );
}
