import { safeReturnPath } from './returnPath';
import { useState } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from './AuthContext';
export default function Login() {
  const { user, loading, message, signIn } = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const navigate = useNavigate();
  const location = useLocation();
  if (loading) return <p role="status" className="auth-status">Checking your session…</p>;
  if (user) return <Navigate to={safeReturnPath(location.state?.from)} replace />;
  async function submit(event) {
    event.preventDefault(); setBusy(true); setError('');
    try {
      await signIn(email.trim(), password);
      const target = safeReturnPath(location.state?.from);
      navigate(target, { replace: true });
    } catch (err) { setError(err.message); }
    finally { setPassword(''); setBusy(false); }
  }
  return <main className="auth-card form-panel"><p className="eyebrow">OPSPILOT</p><h1>Sign in</h1><p>Use the account provided by your administrator.</p>
    {message && <p role="status">{message}</p>}
    <form onSubmit={submit}>
      <label htmlFor="email">Email</label><input id="email" type="email" value={email} onChange={e => setEmail(e.target.value)} autoComplete="username" maxLength={256} required disabled={busy} />
      <label htmlFor="password">Password</label><input id="password" type="password" value={password} onChange={e => setPassword(e.target.value)} autoComplete="current-password" maxLength={128} required disabled={busy} />
      {error && <p role="alert" className="message error-message">{error}</p>}
      <button type="submit" className="primary-button" disabled={busy}>{busy ? 'Signing in…' : 'Sign in'}</button>
    </form></main>;
}
