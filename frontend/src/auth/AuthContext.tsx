import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { authApi } from '@/api/endpoints';
import { SESSION_EXPIRED_EVENT, ensureCsrfToken } from '@/api/client';
import type { AuthUserDto, RegisterCustomerRequest, RegisterTechnicianRequest, UserRole } from '@/api/types';

interface AuthContextValue {
  user: AuthUserDto | null;
  loading: boolean;
  login: (email: string, password: string, role: UserRole) => Promise<AuthUserDto>;
  registerCustomer: (body: RegisterCustomerRequest) => Promise<AuthUserDto>;
  registerTechnician: (body: RegisterTechnicianRequest) => Promise<AuthUserDto>;
  logout: () => Promise<void>;
  refreshUser: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUserDto | null>(null);
  const [loading, setLoading] = useState(true);
  const queryClient = useQueryClient();
  const { i18n } = useTranslation();

  const applyUser = useCallback(
    (u: AuthUserDto | null) => {
      setUser(u);
      if (u?.preferredLanguage && u.preferredLanguage !== i18n.resolvedLanguage) void i18n.changeLanguage(u.preferredLanguage);
    },
    [i18n],
  );

  // Restore the session from the HttpOnly cookies on first load (401 → refresh → me, handled by the interceptor).
  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        await ensureCsrfToken();
        const me = await authApi.me();
        if (!cancelled) applyUser(me);
      } catch {
        if (!cancelled) setUser(null);
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    const onExpired = () => {
      setUser(null);
      queryClient.clear();
    };
    window.addEventListener(SESSION_EXPIRED_EVENT, onExpired);
    return () => {
      cancelled = true;
      window.removeEventListener(SESSION_EXPIRED_EVENT, onExpired);
    };
  }, [applyUser, queryClient]);

  const login = useCallback(
    async (email: string, password: string, role: UserRole) => {
      const u = await authApi.login(email, password, role);
      queryClient.clear();
      applyUser(u);
      return u;
    },
    [applyUser, queryClient],
  );

  const registerCustomer = useCallback(
    async (body: RegisterCustomerRequest) => {
      const u = await authApi.registerCustomer(body);
      queryClient.clear();
      applyUser(u);
      return u;
    },
    [applyUser, queryClient],
  );

  const registerTechnician = useCallback(
    async (body: RegisterTechnicianRequest) => {
      const u = await authApi.registerTechnician(body);
      queryClient.clear();
      applyUser(u);
      return u;
    },
    [applyUser, queryClient],
  );

  const logout = useCallback(async () => {
    try {
      await authApi.logout();
    } finally {
      setUser(null);
      queryClient.clear();
    }
  }, [queryClient]);

  const refreshUser = useCallback(async () => {
    try {
      applyUser(await authApi.me());
    } catch {
      setUser(null);
    }
  }, [applyUser]);

  const value = useMemo(
    () => ({ user, loading, login, registerCustomer, registerTechnician, logout, refreshUser }),
    [user, loading, login, registerCustomer, registerTechnician, logout, refreshUser],
  );
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}

export function homePathFor(role: UserRole | null | undefined): string {
  switch (role) {
    case 'Customer':
      return '/customer';
    case 'Technician':
      return '/technician';
    case 'Admin':
      return '/admin';
    default:
      return '/';
  }
}
