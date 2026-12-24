import { z } from 'zod';

// Client-side shapes. These mirror the server validators so the user gets fast
// feedback, but the server stays the source of truth and re-validates everything.

export const loginSchema = z.object({
  email: z.string().min(1, 'Email is required').email('Enter a valid email'),
  password: z.string().min(1, 'Password is required'),
});
export type LoginForm = z.infer<typeof loginSchema>;

export const registerSchema = z.object({
  organizationName: z.string().min(1, 'Organization name is required').max(200),
  email: z.string().min(1, 'Email is required').email('Enter a valid email'),
  password: z.string().min(8, 'Password must be at least 8 characters'),
  displayName: z.string().max(200).optional(),
});
export type RegisterForm = z.infer<typeof registerSchema>;

export const createProjectSchema = z.object({
  name: z.string().min(1, 'Name is required').max(200, 'Name is too long'),
  description: z.string().max(2000, 'Description is too long').optional(),
});
export type CreateProjectForm = z.infer<typeof createProjectSchema>;
