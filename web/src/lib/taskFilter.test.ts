import {
  UNASSIGNED,
  filterTasksByAssignee,
  filterTasksByDue,
  filterTasksByStatus,
  sortTasksByDue,
} from './taskFilter';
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

function dueTask(id: string, dueDate: string | null, status: TaskStatusName = 'Todo'): TaskDto {
  return { ...task(id, null, status), dueDate };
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

describe('filterTasksByDue', () => {
  const today = '2026-12-29';
  const dated = [
    dueTask('none', null),
    dueTask('past', '2026-12-20'),
    dueTask('pastDone', '2026-12-20', 'Done'),
    dueTask('today', today),
    dueTask('soon', '2027-01-02'),
    dueTask('far', '2027-03-01'),
  ];

  it('returns everything for an empty filter', () => {
    expect(filterTasksByDue(dated, '', today)).toHaveLength(6);
  });

  it('keeps only tasks with no due date for "none"', () => {
    expect(filterTasksByDue(dated, 'none', today).map((t) => t.id)).toEqual(['none']);
  });

  it('keeps only unfinished past-due tasks for "overdue"', () => {
    expect(filterTasksByDue(dated, 'overdue', today).map((t) => t.id)).toEqual(['past']);
  });

  it('keeps tasks due from today through the next week for "week"', () => {
    expect(filterTasksByDue(dated, 'week', today).map((t) => t.id)).toEqual(['today', 'soon']);
  });
});

describe('sortTasksByDue', () => {
  const unsorted = [
    dueTask('mid', '2027-02-01'),
    dueTask('none', null),
    dueTask('early', '2027-01-01'),
    dueTask('late', '2027-03-01'),
  ];

  it('returns the input order for an empty sort', () => {
    expect(sortTasksByDue(unsorted, '').map((t) => t.id)).toEqual(['mid', 'none', 'early', 'late']);
  });

  it('sorts ascending with undated tasks last', () => {
    expect(sortTasksByDue(unsorted, 'dueAsc').map((t) => t.id)).toEqual([
      'early',
      'mid',
      'late',
      'none',
    ]);
  });

  it('sorts descending with undated tasks last', () => {
    expect(sortTasksByDue(unsorted, 'dueDesc').map((t) => t.id)).toEqual([
      'late',
      'mid',
      'early',
      'none',
    ]);
  });

  it('does not mutate the input array', () => {
    const copy = [...unsorted];
    sortTasksByDue(unsorted, 'dueAsc');
    expect(unsorted).toEqual(copy);
  });
});
