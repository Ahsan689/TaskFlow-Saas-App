// Shapes returned by the TaskFlow API. Kept in sync with the server DTOs.

export interface AuthResult {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
}

export interface ProjectDto {
  id: string;
  name: string;
  description: string | null;
  status: string;
  /** Total tasks in the project (current tenant). */
  taskCount: number;
  /** Tasks with status Done. */
  doneCount: number;
  /** Tasks past due and not Done. */
  overdueCount: number;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface TaskDto {
  id: string;
  projectId: string;
  title: string;
  description: string | null;
  status: TaskStatusName;
  assigneeUserId: string | null;
  /** Optional day the task is due, as an ISO date ("2026-12-31"), or null. */
  dueDate: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

/** Task workflow states, as the API returns them (TaskItemStatus enum names). */
export type TaskStatusName = 'Todo' | 'InProgress' | 'Done';

export interface MemberDto {
  userId: string;
  email: string;
  displayName: string | null;
  /** Tenant role name (TenantRole enum): "Viewer" | "Member" | "Admin" | "Owner". */
  role: string;
}

/** RFC 7807 error body the API returns for failures. */
export interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  /** Field-level validation errors, present on a 400 validation problem. */
  errors?: Record<string, string[]>;
}
