// Minimal client-side read of a JWT's payload. This does NOT verify the signature
// — only the server can do that — so the claims are used solely to tailor the UI
// (e.g. show admin controls). Every action is still authorized by the API.

export interface TokenClaims {
  /** Subject: the user's id. */
  sub?: string;
  /** Tenant role name ("Viewer" | "Member" | "Admin" | "Owner"). */
  role?: string;
  email?: string;
  tenant_id?: string;
  exp?: number;
}

function base64UrlDecode(input: string): string {
  const base64 = input.replace(/-/g, '+').replace(/_/g, '/');
  const padded = base64 + '='.repeat((4 - (base64.length % 4)) % 4);
  const binary = atob(padded);
  const bytes = Uint8Array.from(binary, (c) => c.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}

/** Decodes a JWT's payload, or returns null if the token is absent or malformed. */
export function decodeToken(token: string | null): TokenClaims | null {
  if (!token) return null;
  const parts = token.split('.');
  if (parts.length < 2) return null;
  try {
    return JSON.parse(base64UrlDecode(parts[1])) as TokenClaims;
  } catch {
    return null;
  }
}
