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
  createdAtUtc: string;
  updatedAtUtc: string;
}

/** RFC 7807 error body the API returns for failures. */
export interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  /** Field-level validation errors, present on a 400 validation problem. */
  errors?: Record<string, string[]>;
}
