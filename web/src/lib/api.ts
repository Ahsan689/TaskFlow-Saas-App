import type { AuthResult, ProblemDetails } from '../types';
import { tokenStore } from './tokenStore';

// Base URL of the TaskFlow API. Override with VITE_API_BASE_URL in a .env file;
// defaults to the local dev server the backend prints on `dotnet run`.
const BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5080';

/** Thrown for any non-2xx response, carrying the parsed ProblemDetails body. */
export class ApiError extends Error {
  readonly status: number;
  readonly problem: ProblemDetails | null;

  constructor(status: number, problem: ProblemDetails | null) {
    super(problem?.title ?? problem?.detail ?? `Request failed (${status})`);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }

  /** Flattened first validation message, if the body carried field errors. */
  get firstFieldError(): string | null {
    const errors = this.problem?.errors;
    if (!errors) return null;
    for (const messages of Object.values(errors)) {
      if (messages.length > 0) return messages[0];
    }
    return null;
  }
}

// Called when the session can no longer be recovered (refresh failed). The
// AuthContext registers a handler that clears state and sends the user to login.
let onUnauthorized: (() => void) | null = null;
export function setUnauthorizedHandler(handler: () => void): void {
  onUnauthorized = handler;
}

async function parseProblem(res: Response): Promise<ProblemDetails | null> {
  try {
    return (await res.json()) as ProblemDetails;
  } catch {
    return null;
  }
}

// Exchanges the stored refresh token for a fresh pair. Uses a raw fetch (not
// `request`) so a 401 here can never trigger another refresh attempt.
async function tryRefresh(): Promise<boolean> {
  const refreshToken = tokenStore.getRefresh();
  if (!refreshToken) return false;

  const res = await fetch(`${BASE_URL}/api/auth/refresh`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken }),
  });

  if (!res.ok) return false;
  const tokens = (await res.json()) as AuthResult;
  tokenStore.set(tokens);
  return true;
}

interface RequestOptions {
  method?: string;
  body?: unknown;
  /** Set false for the auth endpoints that must not carry a bearer token. */
  auth?: boolean;
}

async function request<T>(path: string, options: RequestOptions = {}, isRetry = false): Promise<T> {
  const { method = 'GET', body, auth = true } = options;

  const headers: Record<string, string> = {};
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (auth) {
    const access = tokenStore.getAccess();
    if (access) headers['Authorization'] = `Bearer ${access}`;
  }

  const res = await fetch(`${BASE_URL}${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  // Access token likely expired: refresh once, then replay the request.
  if (res.status === 401 && auth && !isRetry) {
    if (await tryRefresh()) {
      return request<T>(path, options, true);
    }
    tokenStore.clear();
    onUnauthorized?.();
  }

  if (!res.ok) {
    throw new ApiError(res.status, await parseProblem(res));
  }

  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body?: unknown, auth = true) => request<T>(path, { method: 'POST', body, auth }),
  patch: <T>(path: string, body?: unknown) => request<T>(path, { method: 'PATCH', body }),
  put: <T>(path: string, body?: unknown) => request<T>(path, { method: 'PUT', body }),
  del: <T>(path: string) => request<T>(path, { method: 'DELETE' }),
};
