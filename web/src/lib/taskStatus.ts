import type { TaskStatusName } from '../types';

// The server's TaskItemStatus enum is numeric; the API returns the name and
// accepts the number. This keeps the two representations in one place.
export const TASK_STATUS_VALUE: Record<TaskStatusName, number> = {
  Todo: 0,
  InProgress: 1,
  Done: 2,
};

export const TASK_STATUS_ORDER: TaskStatusName[] = ['Todo', 'InProgress', 'Done'];

export const TASK_STATUS_LABEL: Record<TaskStatusName, string> = {
  Todo: 'To do',
  InProgress: 'In progress',
  Done: 'Done',
};
