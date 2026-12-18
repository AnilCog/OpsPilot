import RouteContent from './components/RouteContent';
import { Component, Suspense } from 'react';
import { Link, useLocation } from 'react-router-dom';
import ProtectedRoute from './auth/ProtectedRoute';
export class RouteErrorBoundary extends Component {
  state = { failed: false };
  static getDerivedStateFromError() { return { failed: true }; }
  render() {
    if (this.state.failed) return <main className="auth-card"><h1>Page unavailable</h1><p role="alert">The feature could not load or render. Reload the page to retry.</p><button type="button" onClick={() => window.location.reload()}>Reload page</button><Link to="/projects">Return to projects</Link></main>;
    return this.props.children;
  }
}
export default function FeatureRoute({ roles, label, children }) {
  const location = useLocation();
  return <ProtectedRoute roles={roles}><RouteErrorBoundary key={location.pathname + location.search}><Suspense fallback={<p role="status" className="auth-status" aria-live="polite">Loading {label}…</p>}><RouteContent>{children}</RouteContent></Suspense></RouteErrorBoundary></ProtectedRoute>;
}
