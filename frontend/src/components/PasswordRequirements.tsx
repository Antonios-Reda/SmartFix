import { Box, LinearProgress, List, ListItem, ListItemIcon, ListItemText, Typography } from '@mui/material';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import RadioButtonUncheckedIcon from '@mui/icons-material/RadioButtonUnchecked';
import { useTranslation } from 'react-i18next';
import { passwordRules } from '@/pages/public/authSchemas';

/**
 * Live checklist of the password policy (same rules as the server) + a simple strength bar.
 * Strength is derived only from the policy rules and length — it never replaces server validation.
 */
export function PasswordRequirements({ password }: { password: string }) {
  const { t } = useTranslation();
  const results = passwordRules.map((r) => ({ id: r.id, ok: r.test(password) }));
  const satisfied = results.filter((r) => r.ok).length;
  const bonus = password.length >= 14 ? 1 : 0;
  const score = password.length === 0 ? 0 : Math.min(3, Math.floor(((satisfied + bonus) / (passwordRules.length + 1)) * 3) + (satisfied === passwordRules.length ? 1 : 0));
  const level = satisfied < passwordRules.length ? (score >= 2 ? 'fair' : 'weak') : bonus ? 'strong' : 'fair';
  const strengthValue = password.length === 0 ? 0 : level === 'weak' ? 33 : level === 'fair' ? 66 : 100;
  const color = level === 'strong' ? 'success' : level === 'fair' ? 'warning' : 'error';
  const missing = results.filter((r) => !r.ok).map((r) => t(`validation.password.${r.id}`));
  return (
    <Box data-testid="password-requirements" sx={{ mt: 0.5 }}>
      <Typography variant="caption" color="text.secondary">
        {t('validation.password.title')}
      </Typography>
      <List dense disablePadding sx={{ mb: 0.5 }}>
        {results.map((r) => (
          <ListItem key={r.id} disableGutters sx={{ py: 0 }} data-testid={`password-rule-${r.id}`} data-ok={r.ok ? 'true' : 'false'}>
            <ListItemIcon sx={{ minWidth: 28 }}>
              {r.ok ? <CheckCircleOutlineIcon fontSize="small" color="success" /> : <RadioButtonUncheckedIcon fontSize="small" color="disabled" />}
            </ListItemIcon>
            <ListItemText primary={t(`validation.password.${r.id}`)} primaryTypographyProps={{ variant: 'caption', color: r.ok ? 'text.primary' : 'text.secondary' }} />
          </ListItem>
        ))}
      </List>
      {password.length > 0 && (
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
          <LinearProgress variant="determinate" value={strengthValue} color={color} sx={{ flex: 1, height: 6, borderRadius: 3 }} aria-label={t('validation.password.strength')} />
          <Typography variant="caption" color={`${color}.main`} data-testid="password-strength">
            {t('validation.password.strength')}: {t(`validation.password.${level}`)}
          </Typography>
        </Box>
      )}
      {password.length > 0 && missing.length > 0 && (
        <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 0.5 }}>
          {t('validation.password.missing', { rules: missing.join('، ') })}
        </Typography>
      )}
    </Box>
  );
}
