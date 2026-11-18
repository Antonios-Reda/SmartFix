import { useEffect, useMemo, type ReactNode } from 'react';
import { CacheProvider } from '@emotion/react';
import { CssBaseline, ThemeProvider } from '@mui/material';
import { QueryClientProvider } from '@tanstack/react-query';
import { SnackbarProvider } from 'notistack';
import { useTranslation } from 'react-i18next';
import { createAppTheme } from './theme';
import { ltrCache, rtlCache } from './rtlCache';
import { queryClient } from './queryClient';
import { ThemeModeProvider, useThemeMode } from './ThemeModeContext';
import { AuthProvider } from '@/auth/AuthContext';
import { isRtl } from '@/i18n';

function ThemedApp({ children }: { children: ReactNode }) {
  const { i18n } = useTranslation();
  const { mode } = useThemeMode();
  const language = i18n.resolvedLanguage ?? i18n.language ?? 'ar';
  const direction = isRtl(language) ? 'rtl' : 'ltr';
  const theme = useMemo(() => createAppTheme(mode, direction, language), [mode, direction, language]);

  useEffect(() => {
    document.documentElement.setAttribute('dir', direction);
    document.documentElement.setAttribute('lang', language);
  }, [direction, language]);

  return (
    <CacheProvider value={direction === 'rtl' ? rtlCache : ltrCache}>
      <ThemeProvider theme={theme}>
        <CssBaseline />
        <SnackbarProvider
          maxSnack={3}
          autoHideDuration={4000}
          anchorOrigin={{ vertical: 'bottom', horizontal: direction === 'rtl' ? 'left' : 'right' }}
        >
          {children}
        </SnackbarProvider>
      </ThemeProvider>
    </CacheProvider>
  );
}

export function AppProviders({ children }: { children: ReactNode }) {
  return (
    <QueryClientProvider client={queryClient}>
      <ThemeModeProvider>
        <ThemedApp>
          <AuthProvider>{children}</AuthProvider>
        </ThemedApp>
      </ThemeModeProvider>
    </QueryClientProvider>
  );
}
