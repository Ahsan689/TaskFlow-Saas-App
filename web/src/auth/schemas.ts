import { z } from 'zod';

// Client-side shapes. These mirror the server validators so the user gets fast
// feedback, but the server stays the source of truth and re-validates everything.

export const loginSchema = z.object({
  email: z.string().min(1, 'Email is required').email('Enter a valid email'),
  password: z.string().min(1, 'Password is required'),
});
export type LoginForm = z.infer<typeof loginSchema>;

// Mirrors the server's ASP.NET Identity password policy so the user gets
// instant feedback instead of a round-trip rejection.
const passwordSchema = z
  .string()
  .min(8, 'Password must be at least 8 characters')
  .regex(/[A-Z]/, 'Add at least one uppercase letter')
  .regex(/[a-z]/, 'Add at least one lowercase letter')
  .regex(/[0-9]/, 'Add at least one digit')
  .regex(/[^A-Za-z0-9]/, 'Add at least one special character');

export const registerSchema = z.object({
  organizationName: z.string().min(1, 'Organization name is required').max(200),
  email: z.string().min(1, 'Email is required').email('Enter a valid email'),
  password: passwordSchema,
  displayName: z.string().max(200).optional(),
});
export type RegisterForm = z.infer<typeof registerSchema>;

export const createProjectSchema = z.object({
  name: z.string().min(1, 'Name is required').max(200, 'Name is too long'),
  description: z.string().max(2000, 'Description is too long').optional(),
});
export type CreateProjectForm = z.infer<typeof createProjectSchema>;

// Mirrors the server's AddMemberValidator. Role is restricted to the assignable
// roles (Owner cannot be granted through member management); password reuses the
// Identity policy so the user gets instant feedback.
export const addMemberSchema = z.object({
  email: z.string().min(1, 'Email is required').email('Enter a valid email'),
  password: passwordSchema,
  displayName: z.string().max(200).optional(),
  role: z.enum(['Viewer', 'Member', 'Admin']),
});
export type AddMemberForm = z.infer<typeof addMemberSchema>;

// Lengths match the server validator (CreateTaskValidator).
export const createTaskSchema = z.object({
  title: z.string().min(1, 'Title is required').max(300, 'Title is too long'),
  description: z.string().max(4000, 'Description is too long').optional(),
});
export type CreateTaskForm = z.infer<typeof createTaskSchema>;
