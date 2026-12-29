import type { TaskDto } from '../types';

/**
 * Today as a local ISO date ("YYYY-MM-DD"). Due dates are calendar days, so we
 * compare against the user's local day, not a UTC instant.
 */
export function todayIso(now: Date = new Date()): string {
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

/**
 * An ISO date (`YYYY-MM-DD`) shifted by `days` from `from`. Uses UTC math purely to
 * step calendar days without time-zone drift, then formats the date part.
 */
export function addDaysIso(from: string, days: number): string {
  const base = new Date(`${from}T00:00:00Z`);
  base.setUTCDate(base.getUTCDate() + days);
  return base.toISOString().slice(0, 10);
}

/**
 * A task is overdue when it has a due date strictly before today and is not yet
 * Done. ISO date strings compare correctly with `<`, so no Date parsing is needed.
 * Pure (today is injectable) so it can be unit-tested.
 */
export function isOverdue(
  task: Pick<TaskDto, 'dueDate' | 'status'>,
  today: string = todayIso(),
): boolean {
  if (task.dueDate === null || task.status === 'Done') return false;
  return task.dueDate < today;
}
