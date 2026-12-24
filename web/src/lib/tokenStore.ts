import type { AuthResult } from '../types';

// Tokens live in localStorage: they persist across reloads and are simple to
// reason about. For a learning app this is an acceptable trade-off; a hardened
// app would prefer an httpOnly refresh cookie to reduce XSS exposure.
const ACCESS_KEY = 'tf_access_token';
const REFRESH_KEY = 'tf_refresh_token';

export const tokenStore = {
  getAccess(): string | null {
    return localStorage.getItem(ACCESS_KEY);
  },
  getRefresh(): string | null {
    return localStorage.getItem(REFRESH_KEY);
  },
  set(tokens: AuthResult): void {
    localStorage.setItem(ACCESS_KEY, tokens.accessToken);
    localStorage.setItem(REFRESH_KEY, tokens.refreshToken);
  },
  clear(): void {
    localStorage.removeItem(ACCESS_KEY);
    localStorage.removeItem(REFRESH_KEY);
  },
};
