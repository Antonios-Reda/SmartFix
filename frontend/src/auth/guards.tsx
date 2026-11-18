import { Navigate, Outlet, useLocation } from 'react-router-dom';
import type { UserRole } from '@/api/types';
import { LoadingScreen } from '@/components/LoadingScreen';
import { homePathFor, useAuth } from './AuthContext';

/** Protects a portal route tree: unauthenticated → login (with return url); wrong role → own portal. */
export function RequireRole({ role }: { role: UserRole }) {
  const { user, loading } = useAuth();
  const location = useLocation();
  if (loading) return <LoadingScreen />;
  if (!user) return <Navigate to={`/login?role=${role}&returnUrl=${encodeURIComponent(location.pathname + location.search)}`} replace />;
  if (user.role !== role) return <Navigate to={homePathFor(user.role)} replace />;
  return <Outlet />;
}

/** Public auth pages: already signed-in users are sent to their portal. */
export function RedirectIfAuthenticated() {
  const { user, loading } = useAuth();
  if (loading) return <LoadingScreen />;
  if (user) return <Navigate to={homePathFor(user.role)} replace />;
  return <Outlet />;
}
