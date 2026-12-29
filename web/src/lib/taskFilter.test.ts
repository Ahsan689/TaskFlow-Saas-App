import { UNASSIGNED, filterTasksByAssignee } from './taskFilter';
import type { TaskDto } from '../types';

function task(id: string, assigneeUserId: string | null): TaskDto {
  return {
    id,
    projectId: 'p1',
    title: id,
    description: null,
    status: 'Todo',
    assigneeUserId,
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
