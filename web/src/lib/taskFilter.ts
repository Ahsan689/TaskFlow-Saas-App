import type { TaskDto, TaskStatusName } from '../types';
import { addDaysIso, isOverdue, todayIso } from './dueDate';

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

/** Number of days ahead that counts as "due this week". */
export const DUE_SOON_DAYS = 7;

/** Filter value: '' (any), or one of the due-date buckets. */
export type DueFilter = '' | 'overdue' | 'week' | 'none';

/**
 * Filters tasks by due date. '' keeps everything; 'overdue' keeps unfinished tasks
 * past due; 'week' keeps tasks due from today through the next {@link DUE_SOON_DAYS}
 * days; 'none' keeps tasks with no due date. Pure (today is injectable) so it can be
 * unit-tested; ISO date strings compare correctly with `<=`.
 */
export function filterTasksByDue(
  tasks: TaskDto[],
  filter: DueFilter,
  today: string = todayIso(),
): TaskDto[] {
  if (filter === '') return tasks;
  if (filter === 'none') return tasks.filter((t) => t.dueDate === null);
  if (filter === 'overdue') return tasks.filter((t) => isOverdue(t, today));

  // 'week': due from today through the next DUE_SOON_DAYS days (inclusive).
  const horizon = addDaysIso(today, DUE_SOON_DAYS);
  return tasks.filter((t) => t.dueDate !== null && t.dueDate >= today && t.dueDate <= horizon);
}
