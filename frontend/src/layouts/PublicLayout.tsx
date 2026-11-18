import { AppBar, Box, Button, Container, Stack, Toolbar } from '@mui/material';
import { Link as RouterLink, Outlet } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AppLogo } from '@/components/AppLogo';
import { LanguageSwitcher } from '@/components/LanguageSwitcher';
import { ThemeToggle } from '@/components/ThemeToggle';
import { homePathFor, useAuth } from '@/auth/AuthContext';

export function PublicLayout() {
  const { t } = useTranslation();
  const { user } = useAuth();
  return (
    <Box sx={{ minHeight: '100vh', display: 'flex', flexDirection: 'column' }}>
      <AppBar position="sticky" sx={{ bgcolor: 'background.paper', borderBottom: 1, borderColor: 'divider' }}>
        <Toolbar sx={{ gap: 1 }}>
          <RouterLink to="/" style={{ textDecoration: 'none', color: 'inherit' }}>
            <AppLogo />
          </RouterLink>
          <Box sx={{ flex: 1 }} />
          <LanguageSwitcher />
          <ThemeToggle />
          {user ? (
            <Button component={RouterLink} to={homePathFor(user.role)} variant="contained">
              {t('nav.goToPortal')}
            </Button>
          ) : (
            <Stack direction="row" spacing={1}>
              <Button component={RouterLink} to="/login">
                {t('auth.login')}
              </Button>
              <Button component={RouterLink} to="/register" variant="contained">
                {t('auth.register')}
              </Button>
            </Stack>
          )}
        </Toolbar>
      </AppBar>
      <Container maxWidth="lg" sx={{ flex: 1, py: 4 }}>
        <Outlet />
      </Container>
    </Box>
  );
}
