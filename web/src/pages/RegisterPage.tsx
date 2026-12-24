import { useState } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { registerSchema } from '../auth/schemas';
import { ApiError } from '../lib/api';

export function RegisterPage() {
  const { isAuthenticated, register } = useAuth();
  const navigate = useNavigate();

  const [organizationName, setOrganizationName] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  if (isAuthenticated) return <Navigate to="/projects" replace />;

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    setFormError(null);

    const parsed = registerSchema.safeParse({
      organizationName,
      email,
      password,
      displayName: displayName.trim() === '' ? undefined : displayName,
    });
    if (!parsed.success) {
      const errors: Record<string, string> = {};
      for (const issue of parsed.error.issues) {
        errors[issue.path.join('.')] = issue.message;
      }
      setFieldErrors(errors);
      return;
    }
    setFieldErrors({});

    setSubmitting(true);
    try {
      await register(parsed.data);
      navigate('/projects', { replace: true });
    } catch (err) {
      if (err instanceof ApiError && err.status === 409) {
        setFormError('An account with that email already exists.');
      } else if (err instanceof ApiError) {
        // Surface the server's own message (e.g. password policy) when present.
        setFormError(
          err.firstFieldError ?? err.problem?.detail ?? 'Something went wrong. Please try again.',
        );
      } else {
        setFormError('Something went wrong. Please try again.');
      }
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className="auth-card">
      <h1>Create your TaskFlow workspace</h1>
      <form onSubmit={handleSubmit} noValidate>
        <label>
          Organization name
          <input
            value={organizationName}
            onChange={(e) => setOrganizationName(e.target.value)}
            autoComplete="organization"
          />
          {fieldErrors.organizationName && (
            <span className="field-error">{fieldErrors.organizationName}</span>
          )}
        </label>
        <label>
          Your name <span className="optional">(optional)</span>
          <input
            value={displayName}
            onChange={(e) => setDisplayName(e.target.value)}
            autoComplete="name"
          />
          {fieldErrors.displayName && <span className="field-error">{fieldErrors.displayName}</span>}
        </label>
        <label>
          Email
          <input
            type="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            autoComplete="email"
          />
          {fieldErrors.email && <span className="field-error">{fieldErrors.email}</span>}
        </label>
        <label>
          Password <span className="optional">(8+ chars, upper, lower, digit, symbol)</span>
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="new-password"
          />
          {fieldErrors.password && <span className="field-error">{fieldErrors.password}</span>}
        </label>

        {formError && <p className="form-error">{formError}</p>}

        <button type="submit" disabled={submitting}>
          {submitting ? 'Creating…' : 'Create workspace'}
        </button>
      </form>
      <p className="auth-switch">
        Already have an account? <Link to="/login">Sign in</Link>
      </p>
    </div>
  );
}
