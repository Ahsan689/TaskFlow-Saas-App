import type { TaskStatusName } from '../types';
import { TASK_STATUS_LABEL, TASK_STATUS_ORDER, TASK_STATUS_VALUE } from './taskStatus';

describe('taskStatus', () => {
  it('maps each status name to the server enum value', () => {
    expect(TASK_STATUS_VALUE.Todo).toBe(0);
    expect(TASK_STATUS_VALUE.InProgress).toBe(1);
    expect(TASK_STATUS_VALUE.Done).toBe(2);
  });

  it('orders statuses Todo -> InProgress -> Done', () => {
    expect(TASK_STATUS_ORDER).toEqual(['Todo', 'InProgress', 'Done']);
  });

  it('has a human label for every status in the order list', () => {
    for (const status of TASK_STATUS_ORDER) {
      expect(TASK_STATUS_LABEL[status]).toBeTruthy();
    }
  });

  it('has a value for every ordered status and no extras', () => {
    const valueKeys = Object.keys(TASK_STATUS_VALUE) as TaskStatusName[];
    expect(valueKeys.sort()).toEqual([...TASK_STATUS_ORDER].sort());
  });
});
