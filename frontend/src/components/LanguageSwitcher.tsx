import { Button, Tooltip } from '@mui/material';
import TranslateOutlinedIcon from '@mui/icons-material/TranslateOutlined';
import { useTranslation } from 'react-i18next';

/**
 * Shows ONLY the alternative language: "EN" while the UI is Arabic, "عربي" while it is English.
 * Switching persists through the i18n `languageChanged` handler (localStorage `smartfix.language`) and flips dir/lang.
 */
export function LanguageSwitcher({ size = 'small', color = 'inherit' }: { size?: 'small' | 'medium'; color?: 'inherit' | 'primary' }) {
  const { i18n } = useTranslation();
  const current = (i18n.resolvedLanguage ?? i18n.language ?? 'ar').startsWith('ar') ? 'ar' : 'en';
  const target = current === 'ar' ? 'en' : 'ar';
  const label = target === 'en' ? 'EN' : 'عربي';
  const tooltip = target === 'en' ? 'Switch to English' : 'التغيير إلى العربية';
  return (
    <Tooltip title={tooltip}>
      <Button
        size={size}
        color={color}
        variant="text"
        onClick={() => void i18n.changeLanguage(target)}
        aria-label={tooltip}
        lang={target}
        startIcon={<TranslateOutlinedIcon fontSize="small" />}
        sx={{ minWidth: 0, px: 1.5, fontWeight: 600, letterSpacing: 0.2, textTransform: 'none' }}
        data-testid="language-switcher"
      >
        {label}
      </Button>
    </Tooltip>
  );
}
