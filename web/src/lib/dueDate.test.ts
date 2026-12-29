import { addDaysIso, isOverdue, todayIso } from './dueDate';

describe('isOverdue', () => {
  const today = '2026-12-29';

  it('is false when there is no due date', () => {
    expect(isOverdue({ dueDate: null, status: 'Todo' }, today)).toBe(false);
  });

  it('is true for a past due date on an unfinished task', () => {
    expect(isOverdue({ dueDate: '2026-12-28', status: 'Todo' }, today)).toBe(true);
    expect(isOverdue({ dueDate: '2026-12-28', status: 'InProgress' }, today)).toBe(true);
  });

  it('is false when the due date is today', () => {
    expect(isOverdue({ dueDate: today, status: 'Todo' }, today)).toBe(false);
  });

  it('is false for a future due date', () => {
    expect(isOverdue({ dueDate: '2027-01-05', status: 'Todo' }, today)).toBe(false);
  });

  it('is false for a done task even when past due', () => {
    expect(isOverdue({ dueDate: '2026-12-01', status: 'Done' }, today)).toBe(false);
  });
});

describe('todayIso', () => {
  it('formats a date as a zero-padded local ISO day', () => {
    expect(todayIso(new Date(2026, 0, 3))).toBe('2026-01-03');
  });
});

describe('addDaysIso', () => {
  it('adds days within a month', () => {
    expect(addDaysIso('2026-12-20', 7)).toBe('2026-12-27');
  });

  it('rolls over a month and year boundary', () => {
    expect(addDaysIso('2026-12-29', 7)).toBe('2027-01-05');
  });
});
