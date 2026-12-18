import { useEffect, useState } from 'react';
import { useParams } from 'react-router-dom';
import { getMembers, getUsers, saveMember, removeMember } from '../services/taskService';
export default function ProjectMembers() {
  const { projectId } = useParams();
  const [revision, setRevision] = useState(0);
  const [members, setMembers] = useState([]); const [users, setUsers] = useState([]);
  const [userId, setUserId] = useState(''); const [canManage, setCanManage] = useState(false);
  const [loading, setLoading] = useState(true); const [busy, setBusy] = useState(false);
  const [error, setError] = useState(''); const [notice, setNotice] = useState('');
  useEffect(() => {
    let active = true; setLoading(true); setError(''); setMembers([]); setUsers([]);
    Promise.all([getMembers(projectId), getUsers()]).then(([roster, directory]) => { if (active) { setMembers(roster); setUsers(directory); } })
      .catch(err => { if (active) setError(err.message); }).finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [projectId, revision]);
  async function save(event) {
    event.preventDefault(); setBusy(true); setError(''); setNotice('');
    try { await saveMember(projectId, userId, canManage); setMembers(await getMembers(projectId)); setNotice('Membership saved.'); setUserId(''); setCanManage(false); }
    catch (err) { setError(err.message); } finally { setBusy(false); }
  }
  async function remove(id) {
    setBusy(true); setError(''); setNotice('');
    try { await removeMember(projectId, id); setMembers(await getMembers(projectId)); setNotice('Membership removed.'); }
    catch (err) { setError(err.message); } finally { setBusy(false); }
  }
  const selected = users.find(u => u.id === userId);
  return <main className="task-page"><header className="topbar"><div><p className="eyebrow">PROJECT ADMINISTRATION</p><h1>Project membership</h1><p>Project #{projectId}. Only Admins can grant or revoke access. Reassign or archive active assignments before removal.</p></div></header><div className="page-scroll" id="page-content" role="region" aria-label="Project membership content" tabIndex={0}>
    <button type="button" disabled={loading || busy} onClick={() => setRevision(current => current + 1)}>Refresh membership</button>{loading && <p role="status">Loading membership…</p>}{error && <p role="alert" className="message error-message">{error}</p>}{notice && <p role="status">{notice}</p>}
    {!loading && <div className="tasks-layout"><section className="panel"><h2>Current members</h2>{members.length ? members.map(m => <article key={m.userId} className="task-row"><strong>{m.email}</strong><p>{m.canManage ? 'Management membership' : 'Member'}</p><div className="action-group"><button type="button" disabled={busy} onClick={() => { setUserId(m.userId); setCanManage(m.canManage); }}>Edit {m.email}</button><button className="danger-button" type="button" disabled={busy} onClick={() => remove(m.userId)}>Remove {m.email}</button></div></article>) : <p>No members. Admin access remains available.</p>}</section>
      <section className="panel form-panel"><h2>Add or update membership</h2><form onSubmit={save}><fieldset disabled={busy}><label htmlFor="member-user">User</label><select id="member-user" value={userId} onChange={e => { setUserId(e.target.value); setCanManage(false); }} required><option value="">Choose a user</option>{users.map(u => <option key={u.id} value={u.id}>{u.email} ({u.roles.join(', ')})</option>)}</select><label className="checkbox-label"><input type="checkbox" checked={canManage} onChange={e => setCanManage(e.target.checked)} disabled={!selected?.roles.includes('Project Manager')} />Can manage this project</label><button type="submit" className="primary-button">{busy ? 'Saving…' : 'Save membership'}</button></fieldset></form></section></div>}
  </div></main>;
}

