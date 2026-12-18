import { createContext, useCallback, useContext, useEffect, useState } from 'react';
import * as api from '../services/authService';
import { clearCsrf, onUnauthorized } from '../services/apiClient';

const AuthContext = createContext(null);
export function AuthProvider({ children }) {
  const [session, setSession] = useState(null);
  const [loading, setLoading] = useState(true);
  const [message, setMessage] = useState('');
  const expire = useCallback(() => {
    setSession(null); clearCsrf(); setMessage('Your session has ended. Please sign in again.');
  }, []);
  useEffect(() => onUnauthorized(expire), [expire]);
  useEffect(() => {
    let active = true;
    api.getSession().then(result => { if (active) setSession(result); }).catch(error => {
      if (active && error.status !== 401) setMessage('Could not check your session. Check the API connection and try signing in.');
    }).finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);
  useEffect(() => {
    if (!session) return;
    const remaining = new Date(session.expiresAtUtc).getTime() - Date.now();
    if (remaining <= 0) { expire(); return; }
    const timeout = setTimeout(expire, remaining);
    return () => clearTimeout(timeout);
  }, [session, expire]);
  async function signIn(email, password) {
    const result = await api.login(email, password);
    setMessage(''); setSession(result);
  }
  async function signOut() {
    await api.logout(); // Keep the UI signed in if revocation fails; show the error and permit retry.
    setSession(null); setMessage('You have signed out.');
  }
  const value = { user: session?.user ?? null, loading, message, signIn, signOut };
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
export function useAuth() {
  const auth = useContext(AuthContext);
  if (!auth) throw new Error('useAuth must be used inside AuthProvider');
  return auth;
}
export const canManageProjects = user => user?.roles?.some(role => ['Admin', 'Project Manager'].includes(role)) ?? false;
