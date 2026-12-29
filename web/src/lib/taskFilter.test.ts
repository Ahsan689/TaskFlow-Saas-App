import { UNASSIGNED, filterTasksByAssignee, filterTasksByStatus } from './taskFilter';
import type { TaskDto, TaskStatusName } from '../types';

function task(id: string, assigneeUserId: string | null, status: TaskStatusName = 'Todo'): TaskDto {
  return {
    id,
    projectId: 'p1',
    title: id,
    description: null,
    status,
    assigneeUserId,
    dueDate: null,
    createdAtUtc: '',
    updatedAtUtc: '',
  };
}

const tasks = [task('a', 'u1'), task('b', null), task('c', 'u2'), task('d', 'u1')];

describe('filterTasksByAssignee', () => {
  it('returns everything for an empty filter', () => {
    expect(filterTasksByAssignee(tasks, '')).toHaveLength(4);
  });

  it('returns only unassigned tasks for UNASSIGNED', () => {
    const result = filterTasksByAssignee(tasks, UNASSIGNED);
    expect(result.map((t) => t.id)).toEqual(['b']);
  });

  it('returns only tasks assigned to the given user id', () => {
    const result = filterTasksByAssignee(tasks, 'u1');
    expect(result.map((t) => t.id)).toEqual(['a', 'd']);
  });

  it('returns nothing when no task matches the user id', () => {
    expect(filterTasksByAssignee(tasks, 'nobody')).toEqual([]);
  });
});

const mixed = [
  task('a', 'u1', 'Todo'),
  task('b', null, 'InProgress'),
  task('c', 'u2', 'Done'),
  task('d', 'u1', 'InProgress'),
];

describe('filterTasksByStatus', () => {
  it('returns everything for an empty filter', () => {
    expect(filterTasksByStatus(mixed, '')).toHaveLength(4);
  });

  it('returns only tasks with the given status', () => {
    const result = filterTasksByStatus(mixed, 'InProgress');
    expect(result.map((t) => t.id)).toEqual(['b', 'd']);
  });

  it('returns nothing when no task has the status', () => {
    expect(filterTasksByStatus([task('a', 'u1', 'Todo')], 'Done')).toEqual([]);
  });

  it('composes with the assignee filter', () => {
    const result = filterTasksByStatus(filterTasksByAssignee(mixed, 'u1'), 'InProgress');
    expect(result.map((t) => t.id)).toEqual(['d']);
  });
});
