import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { api, setUnauthorizedHandler } from '../lib/api';
import { tokenStore } from '../lib/tokenStore';
import { decodeToken } from '../lib/jwt';
import type { TenantRoleName } from '../lib/roles';
import type { AuthResult } from '../types';
import type { LoginForm, RegisterForm } from './schemas';

/** The signed-in user, read from the access token (for tailoring the UI only). */
export interface CurrentUser {
  userId: string;
  role: TenantRoleName;
}

interface AuthContextValue {
  isAuthenticated: boolean;
  currentUser: CurrentUser | null;
  login: (form: LoginForm) => Promise<void>;
  register: (form: RegisterForm) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

/** Reads the current user from the stored access token's claims. */
function userFromToken(): CurrentUser | null {
  const claims = decodeToken(tokenStore.getAccess());
  if (!claims?.sub || !claims.role) return null;
  return { userId: claims.sub, role: claims.role as TenantRoleName };
}

export function AuthProvider({ children }: { children: ReactNode }) {
  // Seed from storage so a reload keeps the user signed in.
  const [isAuthenticated, setIsAuthenticated] = useState(() => tokenStore.getAccess() !== null);
  const [currentUser, setCurrentUser] = useState<CurrentUser | null>(() => userFromToken());

  const logout = useCallback(() => {
    const refreshToken = tokenStore.getRefresh();
    tokenStore.clear();
    setIsAuthenticated(false);
    setCurrentUser(null);
    // Best-effort server-side revocation; the local session is already gone.
    if (refreshToken) {
      api.post('/api/auth/logout', { refreshToken }, false).catch(() => {});
    }
  }, []);

  // When a refresh fails deep inside an API call, drop the session so the
  // protected routes send the user back to login.
  useEffect(() => {
    setUnauthorizedHandler(() => {
      tokenStore.clear();
      setIsAuthenticated(false);
      setCurrentUser(null);
    });
  }, []);

  const login = useCallback(async (form: LoginForm) => {
    const tokens = await api.post<AuthResult>('/api/auth/login', form, false);
    tokenStore.set(tokens);
    setIsAuthenticated(true);
    setCurrentUser(userFromToken());
  }, []);

  const register = useCallback(async (form: RegisterForm) => {
    const tokens = await api.post<AuthResult>('/api/auth/register', form, false);
    tokenStore.set(tokens);
    setIsAuthenticated(true);
    setCurrentUser(userFromToken());
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({ isAuthenticated, currentUser, login, register, logout }),
    [isAuthenticated, currentUser, login, register, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within an AuthProvider');
  return ctx;
}
