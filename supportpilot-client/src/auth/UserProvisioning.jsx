import { useState } from 'react';
import { createUser } from '../services/authService';
export default function UserProvisioning() {
  const [form, setForm] = useState({ email: '', password: '', role: 'Developer' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  function change(event) { setForm(current => ({ ...current, [event.target.name]: event.target.value })); }
  async function submit(event) {
    event.preventDefault(); setBusy(true); setError(''); setNotice('');
    try { await createUser({ ...form, email: form.email.trim() }); setNotice('User created. Share credentials through your approved secure channel.'); setForm({ email: '', password: '', role: 'Developer' }); }
    catch (err) { setError(err.message); setForm(current => ({ ...current, password: '' })); }
    finally { setBusy(false); }
  }
  return <main className="provisioning-page form-panel"><header className="topbar"><div><p className="eyebrow">USER ADMINISTRATION</p><h1>Create a user</h1><p>Administrator access</p></div></header><div className="page-scroll" id="page-content" role="region" aria-label="User administration content" tabIndex={0}>
    <form className="panel provisioning-form" onSubmit={submit}><fieldset disabled={busy}>
      <label htmlFor="new-email">Email</label><input id="new-email" type="email" name="email" value={form.email} onChange={change} maxLength={256} autoComplete="off" required />
      <label htmlFor="new-password">Initial password</label><input id="new-password" type="password" name="password" value={form.password} onChange={change} minLength={12} maxLength={128} autoComplete="new-password" required />
      <p>Use at least 12 characters, including uppercase, lowercase, a number and a symbol.</p>
      <label htmlFor="new-role">Role</label><select id="new-role" name="role" value={form.role} onChange={change}>{['Admin','Project Manager','Developer','Tester'].map(role => <option key={role}>{role}</option>)}</select>
      <button className="primary-button" type="submit">{busy ? 'Creating user…' : 'Create user'}</button>
    </fieldset></form>{error && <p role="alert" className="message error-message">{error}</p>}{notice && <p role="status">{notice}</p>}</div></main>;
}
