// Tenant roles mirror the server's TenantRole enum (hierarchical): a higher value
// includes every permission of the ones below it. The API returns the role name and
// accepts the number, so both representations live here in one place.

export type TenantRoleName = 'Viewer' | 'Member' | 'Admin' | 'Owner';

export const ROLE_VALUE: Record<TenantRoleName, number> = {
  Viewer: 0,
  Member: 1,
  Admin: 2,
  Owner: 3,
};

/**
 * Roles an admin may assign through member management. Owner is excluded on
 * purpose — it cannot be granted, changed, or removed, so a tenant always keeps
 * exactly one Owner (mirrors the server rule).
 */
export const ASSIGNABLE_ROLES: TenantRoleName[] = ['Viewer', 'Member', 'Admin'];

/** True when `role` is at least `min` in the hierarchy (e.g. Admin satisfies Member). */
export function isAtLeast(role: TenantRoleName, min: TenantRoleName): boolean {
  return ROLE_VALUE[role] >= ROLE_VALUE[min];
}
