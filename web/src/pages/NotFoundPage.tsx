import { Link } from 'react-router-dom';

/** Shown for any route that does not match (a mistyped or stale URL). */
export function NotFoundPage() {
  return (
    <div className="page center">
      <h1>404 — Page not found</h1>
      <p className="muted">The page you’re looking for doesn’t exist.</p>
      <Link to="/projects">Go to your projects</Link>
    </div>
  );
}
