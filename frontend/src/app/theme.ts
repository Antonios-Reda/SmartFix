import { createTheme, type PaletteMode, type Theme } from '@mui/material/styles';

export const BRAND_PRIMARY = '#0F4C5C';
export const BRAND_ACCENT = '#E0A526';

/**
 * Calm, professional palette on an 8px grid. Direction and language drive the font stack:
 * Cairo for Arabic, Inter for English (both self-hosted via @fontsource, no external requests).
 */
export function createAppTheme(mode: PaletteMode, direction: 'rtl' | 'ltr', language: string): Theme {
  const isDark = mode === 'dark';
  const fontFamily = language.startsWith('ar')
    ? '"Cairo", "Inter", system-ui, -apple-system, "Segoe UI", Roboto, sans-serif'
    : '"Inter", "Cairo", system-ui, -apple-system, "Segoe UI", Roboto, sans-serif';

  return createTheme({
    direction,
    spacing: 8,
    shape: { borderRadius: 10 },
    palette: {
      mode,
      primary: { main: BRAND_PRIMARY, light: '#3F7A89', dark: '#083540', contrastText: '#FFFFFF' },
      secondary: { main: BRAND_ACCENT, light: '#F0C25E', dark: '#B4811A', contrastText: '#1C1C1C' },
      success: { main: '#2E7D32' },
      warning: { main: '#C77700' },
      error: { main: '#B3261E' },
      info: { main: '#1F6F8B' },
      background: isDark ? { default: '#0F1719', paper: '#17232A' } : { default: '#F4F6F7', paper: '#FFFFFF' },
      text: isDark ? { primary: '#E6ECEE', secondary: '#A9B6BB' } : { primary: '#1B2A30', secondary: '#4F6168' },
      divider: isDark ? 'rgba(255,255,255,0.10)' : 'rgba(15,76,92,0.14)',
    },
    typography: {
      fontFamily,
      fontSize: 14,
      h1: { fontSize: '2rem', fontWeight: 700, lineHeight: 1.25 },
      h2: { fontSize: '1.6rem', fontWeight: 700, lineHeight: 1.3 },
      h3: { fontSize: '1.35rem', fontWeight: 600, lineHeight: 1.3 },
      h4: { fontSize: '1.15rem', fontWeight: 600 },
      h5: { fontSize: '1rem', fontWeight: 600 },
      h6: { fontSize: '0.95rem', fontWeight: 600 },
      subtitle2: { fontWeight: 600 },
      button: { textTransform: 'none', fontWeight: 600 },
    },
    components: {
      MuiCssBaseline: {
        styleOverrides: {
          body: { minHeight: '100vh' },
          '.leaflet-container': { fontFamily },
        },
      },
      MuiButton: {
        defaultProps: { disableElevation: true },
        styleOverrides: { root: { borderRadius: 8, minHeight: 40, paddingInline: 16 } },
      },
      MuiCard: {
        defaultProps: { elevation: 0 },
        styleOverrides: {
          root: ({ theme }) => ({ border: `1px solid ${theme.palette.divider}`, borderRadius: 12 }),
        },
      },
      MuiPaper: { styleOverrides: { rounded: { borderRadius: 12 } } },
      MuiTextField: { defaultProps: { size: 'small', fullWidth: true } },
      MuiFormControl: { defaultProps: { size: 'small', fullWidth: true } },
      MuiChip: { styleOverrides: { root: { fontWeight: 600 } } },
      MuiTableCell: { styleOverrides: { head: { fontWeight: 700 } } },
      MuiAppBar: { defaultProps: { elevation: 0, color: 'inherit' } },
      MuiDrawer: { styleOverrides: { paper: { borderInlineEnd: 'none' } } },
      MuiTooltip: { defaultProps: { arrow: true } },
    },
  });
}
