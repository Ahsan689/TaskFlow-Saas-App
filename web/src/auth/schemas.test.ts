import { createProjectSchema, createTaskSchema, loginSchema, registerSchema } from './schemas';

describe('loginSchema', () => {
  it('rejects an invalid email', () => {
    expect(loginSchema.safeParse({ email: 'nope', password: 'x' }).success).toBe(false);
  });

  it('accepts a valid email and non-empty password', () => {
    expect(loginSchema.safeParse({ email: 'a@b.com', password: 'x' }).success).toBe(true);
  });
});

describe('registerSchema password policy', () => {
  const base = { organizationName: 'Acme', email: 'a@b.com' };

  it('rejects a password missing a digit/upper/symbol', () => {
    expect(registerSchema.safeParse({ ...base, password: 'password' }).success).toBe(false);
  });

  it('rejects a password shorter than 8 characters', () => {
    expect(registerSchema.safeParse({ ...base, password: 'Aa1!' }).success).toBe(false);
  });

  it('accepts a password with upper, lower, digit, and symbol', () => {
    expect(registerSchema.safeParse({ ...base, password: 'DemoPass123!' }).success).toBe(true);
  });

  it('treats displayName as optional', () => {
    const result = registerSchema.safeParse({ ...base, password: 'DemoPass123!' });
    expect(result.success).toBe(true);
  });
});

describe('createProjectSchema / createTaskSchema', () => {
  it('requires a project name', () => {
    expect(createProjectSchema.safeParse({ name: '' }).success).toBe(false);
  });

  it('requires a task title', () => {
    expect(createTaskSchema.safeParse({ title: '' }).success).toBe(false);
  });

  it('rejects a task title over 300 characters', () => {
    expect(createTaskSchema.safeParse({ title: 'x'.repeat(301) }).success).toBe(false);
  });

  it('accepts a valid task with no description', () => {
    expect(createTaskSchema.safeParse({ title: 'Write docs' }).success).toBe(true);
  });
});
