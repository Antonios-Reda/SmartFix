import { CacheProvider } from '@emotion/react';
import { CssBaseline, ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, type RenderOptions } from '@testing-library/react';
import { SnackbarProvider } from 'notistack';
import type { ReactElement, ReactNode } from 'react';
import { MemoryRouter } from 'react-router-dom';
import { createAppTheme } from '@/app/theme';
import { ltrCache, rtlCache } from '@/app/rtlCache';
import { AuthProvider } from '@/auth/AuthContext';
import i18n, { isRtl } from '@/i18n';

interface Options extends Omit<RenderOptions, 'wrapper'> {
  route?: string;
  withAuth?: boolean;
}

/** Renders UI with the same providers as the app (theme, RTL cache, query client, router, optional auth). */
export function renderWithProviders(ui: ReactElement, { route = '/', withAuth = false, ...options }: Options = {}) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const rtl = isRtl(i18n.language);
  function Wrapper({ children }: { children: ReactNode }) {
    const content = withAuth ? <AuthProvider>{children}</AuthProvider> : children;
    return (
      <CacheProvider value={rtl ? rtlCache : ltrCache}>
        <ThemeProvider theme={createAppTheme('light', rtl ? 'rtl' : 'ltr', i18n.language)}>
          <CssBaseline />
          <QueryClientProvider client={queryClient}>
            <SnackbarProvider>
              <MemoryRouter initialEntries={[route]}>{content}</MemoryRouter>
            </SnackbarProvider>
          </QueryClientProvider>
        </ThemeProvider>
      </CacheProvider>
    );
  }
  return { queryClient, ...render(ui, { wrapper: Wrapper, ...options }) };
}
