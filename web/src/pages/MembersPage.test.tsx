import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MembersPage } from './MembersPage';
import { api } from '../lib/api';
import { useAuth } from '../auth/AuthContext';
import { ToastProvider } from '../toast/ToastContext';
import type { MemberDto } from '../types';

vi.mock('../lib/api', () => ({
  api: {
    get: vi.fn(),
    post: vi.fn().mockResolvedValue({}),
    put: vi.fn().mockResolvedValue({}),
    del: vi.fn().mockResolvedValue(undefined),
  },
  ApiError: class ApiError extends Error {
    status = 0;
  },
}));

vi.mock('../auth/AuthContext', () => ({ useAuth: vi.fn() }));

const members: MemberDto[] = [
  { userId: 'owner-1', email: 'owner@x.test', displayName: 'Owner', role: 'Owner' },
  { userId: 'admin-1', email: 'admin@x.test', displayName: 'Admin User', role: 'Admin' },
  { userId: 'dev-1', email: 'dev@x.test', displayName: 'Dev', role: 'Member' },
];

function renderAs(role: 'Admin' | 'Viewer', userId = 'admin-1') {
  vi.mocked(useAuth).mockReturnValue({
    currentUser: { userId, role },
    logout: vi.fn(),
    isAuthenticated: true,
    login: vi.fn(),
    register: vi.fn(),
  });
  vi.mocked(api.get).mockResolvedValue(members);

  const client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter>
          <MembersPage />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  );
}

afterEach(() => vi.clearAllMocks());

describe('MembersPage', () => {
  it('lists every member', async () => {
    renderAs('Admin');
    expect(await screen.findByText('owner@x.test')).toBeTruthy();
    expect(screen.getByText('admin@x.test')).toBeTruthy();
    expect(screen.getByText('dev@x.test')).toBeTruthy();
  });

  it('shows manage controls only for a manageable member (not Owner, not self)', async () => {
    renderAs('Admin');
    await screen.findByText('dev@x.test');

    // The Member (dev) can be managed.
    expect(screen.getByLabelText('Role for dev@x.test')).toBeTruthy();
    // The Owner and the current user (self) cannot.
    expect(screen.queryByLabelText('Role for owner@x.test')).toBeNull();
    expect(screen.queryByLabelText('Role for admin@x.test')).toBeNull();
    // Exactly one Remove button (for dev).
    expect(screen.getAllByRole('button', { name: /remove/i })).toHaveLength(1);
  });

  it('adds a member via POST with the numeric role', async () => {
    const user = userEvent.setup();
    renderAs('Admin');
    await screen.findByText('dev@x.test');

    await user.type(screen.getByLabelText('Email'), 'new@x.test');
    await user.type(screen.getByLabelText('Temporary password'), 'Str0ng!Pass1');
    await user.selectOptions(screen.getByLabelText('Role'), 'Admin');
    await user.click(screen.getByRole('button', { name: /add member/i }));

    await waitFor(() =>
      expect(api.post).toHaveBeenCalledWith('/api/members', {
        email: 'new@x.test',
        password: 'Str0ng!Pass1',
        displayName: undefined,
        role: 2,
      }),
    );
  });

  it('changes a member role via PUT with the numeric role', async () => {
    const user = userEvent.setup();
    renderAs('Admin');
    await screen.findByText('dev@x.test');

    await user.selectOptions(screen.getByLabelText('Role for dev@x.test'), 'Admin');

    await waitFor(() =>
      expect(api.put).toHaveBeenCalledWith('/api/members/dev-1/role', { role: 2 }),
    );
  });

  it('removes a member after the user confirms', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const user = userEvent.setup();
    renderAs('Admin');
    await screen.findByText('dev@x.test');

    await user.click(screen.getByRole('button', { name: /remove/i }));

    await waitFor(() => expect(api.del).toHaveBeenCalledWith('/api/members/dev-1'));
  });

  it('hides all management UI from a non-admin', async () => {
    renderAs('Viewer', 'dev-1');
    await screen.findByText('dev@x.test');

    expect(screen.queryByText('Add member')).toBeNull();
    expect(screen.queryByRole('button', { name: /remove/i })).toBeNull();
    expect(screen.queryByLabelText('Role for dev@x.test')).toBeNull();
  });
});
