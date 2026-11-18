import DashboardOutlinedIcon from '@mui/icons-material/DashboardOutlined';
import EventAvailableOutlinedIcon from '@mui/icons-material/EventAvailableOutlined';
import VerifiedUserOutlinedIcon from '@mui/icons-material/VerifiedUserOutlined';
import PaymentsOutlinedIcon from '@mui/icons-material/PaymentsOutlined';
import ReportProblemOutlinedIcon from '@mui/icons-material/ReportProblemOutlined';
import ForumOutlinedIcon from '@mui/icons-material/ForumOutlined';
import StarBorderOutlinedIcon from '@mui/icons-material/StarBorderOutlined';
import PersonOutlineOutlinedIcon from '@mui/icons-material/PersonOutlineOutlined';
import { useTranslation } from 'react-i18next';
import { PortalLayout } from './PortalLayout';

export function TechnicianLayout() {
  const { t } = useTranslation();
  return (
    <PortalLayout
      role="Technician"
      title={t('nav.technicianPortal')}
      profilePath="/technician/profile"
      items={[
        { to: '/technician', label: t('nav.dashboard'), icon: <DashboardOutlinedIcon />, end: true },
        { to: '/technician/bookings', label: t('nav.jobs'), icon: <EventAvailableOutlinedIcon /> },
        { to: '/technician/verification', label: t('nav.verification'), icon: <VerifiedUserOutlinedIcon /> },
        { to: '/technician/earnings', label: t('nav.earnings'), icon: <PaymentsOutlinedIcon /> },
        { to: '/technician/complaints', label: t('nav.complaints'), icon: <ReportProblemOutlinedIcon /> },
        { to: '/technician/reviews', label: t('nav.reviews'), icon: <StarBorderOutlinedIcon /> },
        { to: '/technician/community', label: t('nav.community'), icon: <ForumOutlinedIcon /> },
        { to: '/technician/profile', label: t('nav.profile'), icon: <PersonOutlineOutlinedIcon /> },
      ]}
    />
  );
}
