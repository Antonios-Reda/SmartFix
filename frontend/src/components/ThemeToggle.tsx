import { IconButton, Tooltip } from '@mui/material';
import DarkModeOutlinedIcon from '@mui/icons-material/DarkModeOutlined';
import LightModeOutlinedIcon from '@mui/icons-material/LightModeOutlined';
import { useTranslation } from 'react-i18next';
import { useThemeMode } from '@/app/ThemeModeContext';

export function ThemeToggle() {
  const { mode, toggle } = useThemeMode();
  const { t } = useTranslation();
  return (
    <Tooltip title={mode === 'light' ? t('common.darkMode') : t('common.lightMode')}>
      <IconButton onClick={toggle} aria-label={mode === 'light' ? t('common.darkMode') : t('common.lightMode')} color="inherit">
        {mode === 'light' ? <DarkModeOutlinedIcon /> : <LightModeOutlinedIcon />}
      </IconButton>
    </Tooltip>
  );
}
