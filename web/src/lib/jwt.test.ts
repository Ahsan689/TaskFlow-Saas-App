import { decodeToken } from './jwt';

function makeToken(payload: object): string {
  const b64 = btoa(JSON.stringify(payload))
    .replace(/=/g, '')
    .replace(/\+/g, '-')
    .replace(/\//g, '_');
  return `header.${b64}.signature`;
}

describe('decodeToken', () => {
  it('reads the payload claims from a JWT', () => {
    const token = makeToken({ sub: 'user-1', role: 'Admin', email: 'a@b.test' });
    const claims = decodeToken(token);
    expect(claims?.sub).toBe('user-1');
    expect(claims?.role).toBe('Admin');
    expect(claims?.email).toBe('a@b.test');
  });

  it('returns null for an absent or malformed token', () => {
    expect(decodeToken(null)).toBeNull();
    expect(decodeToken('not-a-jwt')).toBeNull(); // only one part
    expect(decodeToken('x.%%%.y')).toBeNull(); // payload is not valid base64/json
  });
});
