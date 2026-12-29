import type { TaskDto, TaskStatusName } from '../types';

/** Sentinel filter value for "tasks with no assignee". */
export const UNASSIGNED = 'unassigned';

/** Filter value: '' (all), UNASSIGNED, or a member's user id. */
export type AssigneeFilter = string;

/**
 * Filters tasks by assignee. An empty filter returns everything; `UNASSIGNED`
 * returns tasks with no assignee; any other value is treated as a user id. Pure so
 * it can be unit-tested without rendering the page.
 */
export function filterTasksByAssignee(tasks: TaskDto[], filter: AssigneeFilter): TaskDto[] {
  if (filter === '') return tasks;
  if (filter === UNASSIGNED) return tasks.filter((t) => t.assigneeUserId === null);
  return tasks.filter((t) => t.assigneeUserId === filter);
}

/** Filter value: '' (all statuses) or a specific status name. */
export type StatusFilter = '' | TaskStatusName;

/**
 * Filters tasks by status. An empty filter returns everything; any other value
 * keeps only tasks with that status. Pure so it can be unit-tested without
 * rendering the page.
 */
export function filterTasksByStatus(tasks: TaskDto[], filter: StatusFilter): TaskDto[] {
  if (filter === '') return tasks;
  return tasks.filter((t) => t.status === filter);
}
