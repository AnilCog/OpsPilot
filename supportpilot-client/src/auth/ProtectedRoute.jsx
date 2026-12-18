import { Navigate, useLocation, Link } from 'react-router-dom';
import { useAuth } from './AuthContext';
export default function ProtectedRoute({ roles, children }) {
  const { user, loading } = useAuth();
  const location = useLocation();
  if (loading) return <p role="status" className="auth-status">Checking your session…</p>;
  if (!user) return <Navigate to="/login" state={{ from: location.pathname + location.search + location.hash }} replace />;
  if (roles && !roles.some(role => user.roles.includes(role))) return <main className="auth-card"><h1>Access denied</h1><p>Your role does not allow this page.</p><Link to="/projects">Return to projects</Link></main>;
  return children;
}
