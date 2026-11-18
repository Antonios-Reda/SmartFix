import { AppBar, Avatar, Box, Divider, Drawer, IconButton, List, ListItemButton, ListItemIcon, ListItemText, Menu, MenuItem, Toolbar, Typography, useMediaQuery, useTheme } from '@mui/material';
import MenuIcon from '@mui/icons-material/Menu';
import LogoutOutlinedIcon from '@mui/icons-material/LogoutOutlined';
import { useState, type ReactNode } from 'react';
import { Link as RouterLink, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AppLogo } from '@/components/AppLogo';
import { LanguageSwitcher } from '@/components/LanguageSwitcher';
import { ThemeToggle } from '@/components/ThemeToggle';
import { NotificationsMenu } from '@/components/NotificationsMenu';
import { useAuth } from '@/auth/AuthContext';
import type { UserRole } from '@/api/types';

export interface NavItem {
  to: string;
  label: string;
  icon: ReactNode;
  end?: boolean;
}

const DRAWER_WIDTH = 248;

/** Shared shell for the three portals: responsive drawer navigation + top bar with language/theme/notifications. */
export function PortalLayout({ role, items, title, profilePath }: { role: UserRole; items: NavItem[]; title: string; profilePath: string }) {
  const theme = useTheme();
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'));
  const [mobileOpen, setMobileOpen] = useState(false);
  const [menuAnchor, setMenuAnchor] = useState<HTMLElement | null>(null);
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { t } = useTranslation();

  const drawer = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      {/* On desktop the fixed AppBar covers this strip, so the brand lives in the AppBar; the mobile drawer shows it here. */}
      <Toolbar sx={{ px: 2 }}>
        {!isDesktop && (
          <RouterLink to={items[0]?.to ?? '/'} style={{ textDecoration: 'none', color: 'inherit' }} onClick={() => setMobileOpen(false)}>
            <AppLogo />
          </RouterLink>
        )}
      </Toolbar>
      <Typography variant="overline" color="text.secondary" sx={{ px: 3 }}>
        {title}
      </Typography>
      <List sx={{ px: 1 }}>
        {items.map((item) => (
          <ListItemButton
            key={item.to}
            component={NavLink}
            to={item.to}
            end={item.end}
            onClick={() => setMobileOpen(false)}
            sx={{ borderRadius: 2, mb: 0.5, '&.active': { bgcolor: 'primary.main', color: 'primary.contrastText', '& .MuiListItemIcon-root': { color: 'inherit' } } }}
          >
            <ListItemIcon sx={{ minWidth: 40 }}>{item.icon}</ListItemIcon>
            <ListItemText primary={item.label} primaryTypographyProps={{ variant: 'body2', fontWeight: 600 }} />
          </ListItemButton>
        ))}
      </List>
      <Box sx={{ flex: 1 }} />
      <Divider />
      <Box sx={{ p: 2 }}>
        <Typography variant="caption" color="text.secondary">
          © {new Date().getFullYear()} SmartFix
        </Typography>
      </Box>
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      <AppBar position="fixed" sx={{ zIndex: theme.zIndex.drawer + 1, borderBottom: 1, borderColor: 'divider', bgcolor: 'background.paper' }}>
        <Toolbar sx={{ gap: 1 }}>
          {!isDesktop && (
            <IconButton edge="start" onClick={() => setMobileOpen(true)} aria-label={t('common.menu')}>
              <MenuIcon />
            </IconButton>
          )}
          <RouterLink to={items[0]?.to ?? '/'} style={{ textDecoration: 'none', color: 'inherit', display: 'inline-flex', alignItems: 'center' }} aria-label="SmartFix">
            <AppLogo size={isDesktop ? 34 : 30} withText={isDesktop} />
          </RouterLink>
          {isDesktop && (
            <Typography variant="body2" color="text.secondary" sx={{ ms: 2, borderInlineStart: 1, borderColor: 'divider', ps: 2, display: { xs: 'none', lg: 'block' } }}>
              {title}
            </Typography>
          )}
          <Box sx={{ flex: 1 }} />
          <LanguageSwitcher />
          <ThemeToggle />
          <NotificationsMenu role={role} />
          <IconButton onClick={(e) => setMenuAnchor(e.currentTarget)} aria-label={t('common.account')} sx={{ p: 0.5 }}>
            <Avatar sx={{ width: 32, height: 32, bgcolor: 'primary.main', fontSize: 14 }}>{(user?.fullName ?? user?.email ?? '?').charAt(0).toUpperCase()}</Avatar>
          </IconButton>
          <Menu open={Boolean(menuAnchor)} anchorEl={menuAnchor} onClose={() => setMenuAnchor(null)}>
            <Box sx={{ px: 2, py: 1 }}>
              <Typography variant="subtitle2">{user?.fullName}</Typography>
              <Typography variant="caption" color="text.secondary">
                {user?.email}
              </Typography>
            </Box>
            <Divider />
            <MenuItem
              onClick={() => {
                setMenuAnchor(null);
                navigate(profilePath);
              }}
            >
              {t('common.profile')}
            </MenuItem>
            <MenuItem
              onClick={async () => {
                setMenuAnchor(null);
                await logout();
                navigate('/login');
              }}
            >
              <ListItemIcon>
                <LogoutOutlinedIcon fontSize="small" />
              </ListItemIcon>
              {t('auth.logout')}
            </MenuItem>
          </Menu>
        </Toolbar>
      </AppBar>
      <Box component="nav" sx={{ width: { md: DRAWER_WIDTH }, flexShrink: { md: 0 } }}>
        {isDesktop ? (
          <Drawer variant="permanent" open sx={{ '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box', borderInlineEnd: 1, borderColor: 'divider' } }}>
            {drawer}
          </Drawer>
        ) : (
          <Drawer variant="temporary" open={mobileOpen} onClose={() => setMobileOpen(false)} ModalProps={{ keepMounted: true }} sx={{ '& .MuiDrawer-paper': { width: DRAWER_WIDTH } }}>
            {drawer}
          </Drawer>
        )}
      </Box>
      <Box component="main" sx={{ flex: 1, minWidth: 0, p: { xs: 2, md: 3 }, pt: { xs: 10, md: 11 } }}>
        <Box sx={{ maxWidth: 1200, mx: 'auto' }}>
          <Outlet />
        </Box>
      </Box>
    </Box>
  );
}
