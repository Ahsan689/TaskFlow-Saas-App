import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from '../auth/AuthContext';
import { addMemberSchema } from '../auth/schemas';
import { api, ApiError } from '../lib/api';
import { ASSIGNABLE_ROLES, ROLE_VALUE, isAtLeast } from '../lib/roles';
import type { TenantRoleName } from '../lib/roles';
import type { MemberDto } from '../types';

export function MembersPage() {
  const { currentUser, logout } = useAuth();
  const queryClient = useQueryClient();

  // Only Admin+ may add, change roles, or remove. Viewers/Members see a read-only list.
  const canManage = currentUser ? isAtLeast(currentUser.role, 'Admin') : false;

  const membersQuery = useQuery({
    queryKey: ['members'],
    queryFn: () => api.get<MemberDto[]>('/api/members'),
  });

  // ---- Add member form ----
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [role, setRole] = useState<TenantRoleName>('Member');
  const [formError, setFormError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  function invalidate() {
    queryClient.invalidateQueries({ queryKey: ['members'] });
  }

  const addMember = useMutation({
    mutationFn: (body: { email: string; password: string; displayName?: string; role: number }) =>
      api.post<MemberDto>('/api/members', body),
    onSuccess: () => {
      setEmail('');
      setPassword('');
      setDisplayName('');
      setRole('Member');
      setFormError(null);
      invalidate();
    },
    onError: (err) => {
      if (err instanceof ApiError) {
        if (err.status === 409) {
          setFormError('That email address is already registered.');
          return;
        }
        // 400: plan-limit (DomainException) or a field/password error.
        setFormError(err.firstFieldError ?? err.problem?.detail ?? err.message);
      } else {
        setFormError('Could not add the member. Please try again.');
      }
    },
  });

  const changeRole = useMutation({
    mutationFn: (vars: { userId: string; role: TenantRoleName }) =>
      api.put<MemberDto>(`/api/members/${vars.userId}/role`, { role: ROLE_VALUE[vars.role] }),
    onSuccess: () => {
      setActionError(null);
      invalidate();
    },
    onError: (err) => setActionError(roleActionError(err, 'change this member’s role')),
  });

  const removeMember = useMutation({
    mutationFn: (userId: string) => api.del<void>(`/api/members/${userId}`),
    onSuccess: () => {
      setActionError(null);
      invalidate();
    },
    onError: (err) => setActionError(roleActionError(err, 'remove this member')),
  });

  function handleAdd(event: React.FormEvent) {
    event.preventDefault();
    setFormError(null);

    const parsed = addMemberSchema.safeParse({
      email,
      password,
      displayName: displayName.trim() === '' ? undefined : displayName,
      role,
    });
    if (!parsed.success) {
      setFormError(parsed.error.issues[0]?.message ?? 'Invalid member');
      return;
    }

    addMember.mutate({
      email: parsed.data.email,
      password: parsed.data.password,
      displayName: parsed.data.displayName,
      role: ROLE_VALUE[parsed.data.role],
    });
  }

  function handleRemove(member: MemberDto) {
    if (window.confirm(`Remove ${member.email} from this organization?`)) {
      removeMember.mutate(member.userId);
    }
  }

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <Link to="/projects" className="back-link">
            ← Projects
          </Link>
          <h1>Members</h1>
        </div>
        <button type="button" className="secondary" onClick={logout}>
          Sign out
        </button>
      </header>

      {canManage && (
        <section className="card">
          <h2>Add member</h2>
          <form onSubmit={handleAdd} noValidate className="inline-form">
            <label>
              Email
              <input value={email} onChange={(e) => setEmail(e.target.value)} />
            </label>
            <label>
              Temporary password
              <input
                type="password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            </label>
            <label>
              Display name <span className="optional">(optional)</span>
              <input value={displayName} onChange={(e) => setDisplayName(e.target.value)} />
            </label>
            <label>
              Role
              <select value={role} onChange={(e) => setRole(e.target.value as TenantRoleName)}>
                {ASSIGNABLE_ROLES.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </select>
            </label>
            {formError && <p className="form-error">{formError}</p>}
            <button type="submit" disabled={addMember.isPending}>
              {addMember.isPending ? 'Adding…' : 'Add member'}
            </button>
          </form>
          <p className="muted">
            The new member signs in with this email and password; share them securely.
          </p>
        </section>
      )}

      <section className="card">
        <h2>Your team</h2>
        {membersQuery.isLoading && <p>Loading…</p>}
        {membersQuery.isError && <p className="form-error">Could not load members.</p>}
        {actionError && <p className="form-error">{actionError}</p>}
        {membersQuery.data && (
          <ul className="task-list">
            {membersQuery.data.map((member) => {
              const isSelf = member.userId === currentUser?.userId;
              const isOwner = member.role === 'Owner';
              // Owner is immutable here, and no one can act on their own membership.
              const rowManageable = canManage && !isOwner && !isSelf;
              const rowBusy =
                (changeRole.isPending && changeRole.variables?.userId === member.userId) ||
                (removeMember.isPending && removeMember.variables === member.userId);

              return (
                <li key={member.userId}>
                  <div className="task-main">
                    <span className="task-title">
                      {member.displayName ?? member.email}
                      {isSelf && <span className="muted"> (you)</span>}
                    </span>
                    <span className="task-desc">{member.email}</span>
                  </div>
                  <div className="task-actions">
                    {rowManageable ? (
                      <label className="status-select">
                        <span className="sr-only">Role for {member.email}</span>
                        <select
                          value={member.role}
                          disabled={rowBusy}
                          onChange={(e) =>
                            changeRole.mutate({
                              userId: member.userId,
                              role: e.target.value as TenantRoleName,
                            })
                          }
                        >
                          {ASSIGNABLE_ROLES.map((r) => (
                            <option key={r} value={r}>
                              {r}
                            </option>
                          ))}
                        </select>
                      </label>
                    ) : (
                      <span className="badge">{member.role}</span>
                    )}
                    {rowManageable && (
                      <button
                        type="button"
                        className="secondary"
                        disabled={rowBusy}
                        onClick={() => handleRemove(member)}
                      >
                        Remove
                      </button>
                    )}
                  </div>
                </li>
              );
            })}
          </ul>
        )}
      </section>
    </div>
  );
}

/** Maps an action failure to a friendly message (403 is a permission problem). */
function roleActionError(err: unknown, action: string): string {
  if (err instanceof ApiError) {
    if (err.status === 403) return `You do not have permission to ${action}.`;
    return err.problem?.detail ?? err.firstFieldError ?? err.message;
  }
  return `Could not ${action}. Please try again.`;
}
