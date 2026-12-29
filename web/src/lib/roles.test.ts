import { ASSIGNABLE_ROLES, ROLE_VALUE, isAtLeast } from './roles';

describe('roles', () => {
  it('maps role names to the server enum values', () => {
    expect(ROLE_VALUE.Viewer).toBe(0);
    expect(ROLE_VALUE.Member).toBe(1);
    expect(ROLE_VALUE.Admin).toBe(2);
    expect(ROLE_VALUE.Owner).toBe(3);
  });

  it('excludes Owner from the assignable roles', () => {
    expect(ASSIGNABLE_ROLES).toEqual(['Viewer', 'Member', 'Admin']);
    expect(ASSIGNABLE_ROLES).not.toContain('Owner');
  });

  it('treats the hierarchy as inclusive (a higher role satisfies a lower one)', () => {
    expect(isAtLeast('Admin', 'Member')).toBe(true);
    expect(isAtLeast('Owner', 'Admin')).toBe(true);
    expect(isAtLeast('Admin', 'Admin')).toBe(true);
    expect(isAtLeast('Member', 'Admin')).toBe(false);
    expect(isAtLeast('Viewer', 'Member')).toBe(false);
  });
});
