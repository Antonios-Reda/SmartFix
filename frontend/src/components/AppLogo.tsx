import { Box, Typography, useTheme } from '@mui/material';
import { BRAND_ACCENT, BRAND_PRIMARY } from '@/app/theme';

export type LogoVariant = 'horizontal' | 'icon';
export type LogoTone = 'auto' | 'light' | 'dark';

/**
 * SmartFix mark: a house outline with a wrench integrated into the body (home + repair), flat colours only.
 * `tile` draws the mark in white on a teal rounded tile (favicon / headers); otherwise the house is teal on the page.
 * Static copies live in `public/brand/` and `public/favicon.svg` — keep the geometry in sync when changing it.
 */
export function LogoMark({ size = 32, tile = true, tone = 'auto', title }: { size?: number; tile?: boolean; tone?: LogoTone; title?: string }) {
  const theme = useTheme();
  const dark = tone === 'dark' || (tone === 'auto' && theme.palette.mode === 'dark');
  const house = tile ? '#FFFFFF' : dark ? '#E6EEF0' : BRAND_PRIMARY;
  return (
    <svg width={size} height={size} viewBox="0 0 48 48" role={title ? 'img' : undefined} aria-hidden={title ? undefined : true} aria-label={title} focusable="false">
      {tile && <rect width="48" height="48" rx="11" fill={BRAND_PRIMARY} />}
      <path d="M9 25.5 24 11l15 14.5" fill="none" stroke={house} strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
      <path d="M13.5 22v15h21V22" fill="none" stroke={house} strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
      <path d="M34 20.5a4.5 4.5 0 1 1-4.5-4.5" fill="none" stroke={BRAND_ACCENT} strokeWidth="3" strokeLinecap="round" />
      <path d="M26.3 23.7 19 31" fill="none" stroke={BRAND_ACCENT} strokeWidth="3" strokeLinecap="round" />
    </svg>
  );
}

/** Horizontal lockup (mark + "SmartFix" wordmark) or icon-only. The wordmark follows the theme text colour; "Fix" uses the brand colour. */
export function AppLogo({ size = 32, withText = true, variant, tone = 'auto' }: { size?: number; withText?: boolean; variant?: LogoVariant; tone?: LogoTone }) {
  const theme = useTheme();
  const showText = variant ? variant === 'horizontal' : withText;
  const dark = tone === 'dark' || (tone === 'auto' && theme.palette.mode === 'dark');
  const fontSize = Math.round(size * 0.66);
  return (
    <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 1, lineHeight: 1 }} data-testid="app-logo">
      <LogoMark size={size} tone={tone} title={showText ? undefined : 'SmartFix'} />
      {showText && (
        <Typography component="span" sx={{ fontWeight: 700, letterSpacing: 0.2, fontSize, lineHeight: 1, whiteSpace: 'nowrap', color: dark ? '#E6EEF0' : 'text.primary' }} dir="ltr">
          Smart
          <Box component="span" sx={{ color: dark ? BRAND_ACCENT : BRAND_PRIMARY }}>
            Fix
          </Box>
        </Typography>
      )}
    </Box>
  );
}
