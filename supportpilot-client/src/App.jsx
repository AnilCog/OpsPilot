import { Link } from 'react-router-dom';
import { useAuth, canManageProjects } from './auth/AuthContext';
import { useRef, useState } from 'react';
import { useProjects } from './hooks/useProjects';
import './App.css';

const initialForm = { name: '', description: '', ownerName: '', status: 'Active' };

function formatDate(value) {
  if (!value) return 'Not available';
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' }).format(new Date(value));
}

export default function App() {
  const { user, signOut } = useAuth();
  const canWrite = canManageProjects(user);
  const [logoutError, setLogoutError] = useState('');
  const [loggingOut, setLoggingOut] = useState(false);
  async function handleLogout() {
    setLoggingOut(true); setLogoutError('');
    try { await signOut(); } catch (err) { setLogoutError(`Could not sign out. ${err.message}`); }
    finally { setLoggingOut(false); }
  }
  const { projects, isLoading, error: loadError, loadProjects, saveProject, removeProject } = useProjects();
  const [form, setForm] = useState(initialForm);
  const [editingId, setEditingId] = useState(null);
  const nameInput = useRef(null);
  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  function editProject(project) {
    setEditingId(project.id);
    setForm({ name: project.name, description: project.description, ownerName: project.ownerName, status: project.status });
    setNotice('');
    nameInput.current?.focus();
  }
  async function handleDelete(project) {
    if (!window.confirm(`Delete ${project.name} and its tasks?`)) return;
    setIsSaving(true);
    setError('');
    try { await removeProject(project.id); if (editingId === project.id) { setEditingId(null); setForm(initialForm); } setNotice('Project deleted.'); }
    catch (err) { setError(err.message); }
    finally { setIsSaving(false); }
  }
  function handleChange(event) {
    const { name, value } = event.target;
    setForm((current) => ({ ...current, [name]: value }));
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setError('');
    setNotice('');
    setIsSaving(true);

    try {
      await saveProject({
        name: form.name.trim(),
        description: form.description.trim(),
        ownerName: form.ownerName.trim(),
        status: form.status,
      }, editingId);
      setForm(initialForm);
      setNotice(editingId ? 'Project updated successfully.' : 'Project created successfully.');
      setEditingId(null);

    } catch (err) {
      setError(`Could not save project. ${err.message}`);
    } finally {
      setIsSaving(false);
    }
  }

  const activeCount = projects.filter((project) => project.status === 'Active').length;

  return (
    <>

      <main className="project-workspace" id="overview">
        <header className="topbar"><div><p className="eyebrow">PROJECT OPERATIONS</p><h1>Workspace overview</h1></div><div className="topbar-right"><span className="environment-pill"><span /> Development</span><div className="account-controls"><span>{user?.email} · {user?.roles.join(', ')}</span>{user?.roles.includes('Admin') && <Link to="/admin/users">Create user</Link>}<button type="button" disabled={loggingOut} onClick={handleLogout}>{loggingOut ? 'Signing out…' : 'Sign out'}</button></div></div></header><div className="page-scroll" id="page-content" role="region" aria-label="Projects content" tabIndex={0}>

        <section className="welcome-panel">
          <div><p className="eyebrow light">YOUR DELIVERY WORKSPACE</p><h2>Plan clearly. Deliver confidently.</h2><p>Start by creating your first project. Your role controls project access. Open Tasks to plan assignments and track delivery within your projects.</p></div>
          <div className="welcome-decoration" aria-hidden="true"><span>✓</span><span>↗</span><span>＋</span></div>
        </section>

        <section className="metrics-grid" aria-label="Project summary">
          <article className="metric-card"><div className="metric-top"><span>Total projects</span><span className="metric-icon blue">▦</span></div><strong>{projects.length}</strong><small>Projects in this workspace</small></article>
          <article className="metric-card"><div className="metric-top"><span>Active projects</span><span className="metric-icon green">↗</span></div><strong>{activeCount}</strong><small>Currently in progress</small></article>
          <article className="metric-card"><div className="metric-top"><span>Tasks tracked</span><span className="metric-icon purple">✓</span></div><strong><Link to="/tasks">View tasks</Link></strong><small>Filter tasks you can access</small></article>
          <article className="metric-card"><div className="metric-top"><span>Project health</span><span className="metric-icon amber">◇</span></div><strong><Link to="/dashboard">Open dashboard</Link></strong><small>Recorded metrics and scoped activity</small></article>
        </section>

        {(error || loadError || logoutError) && <p className="message error-message" role="alert">{error || loadError || logoutError}</p>}
        {!canWrite && <p role="status">You have read-only access. Contact a Project Manager or Admin to change projects.</p>}
        <section className="content-grid">
          <article className="panel project-panel" id="projects">
            <div className="panel-heading"><div><p className="eyebrow">PORTFOLIO</p><h2>Projects</h2></div><button type="button" onClick={loadProjects} disabled={isLoading}>Refresh</button><span className="count-pill">{projects.length} total</span></div>
            {loadError ? <div className="empty-state">Projects are unavailable. Use Refresh to retry.</div> : isLoading ? <div className="empty-state"><span className="spinner" />Loading projects…</div> : projects.length === 0 ? <div className="empty-state"><span className="empty-icon">▦</span><strong>No projects yet</strong><span>{canWrite ? 'Create your first project using the form.' : 'Ask an Admin to add you to a project.'}</span></div> : <div className="project-list">{projects.map((project) => <article className="project-row" key={project.id}><span className="project-symbol">{project.name?.slice(0, 1).toUpperCase() || 'P'}</span><div className="project-info"><strong>{project.name}</strong><p>{project.description || 'No description provided'}</p><small>Owner: {project.ownerName} · Created {formatDate(project.createdAtUtc)}</small></div><span className={`status-pill ${(project.status || 'Active').toLowerCase()}`}>{project.status || 'Active'}</span><>{(user?.roles.includes('Admin') || project.canManage) && <><button type="button" disabled={isSaving} onClick={() => editProject(project)}>Edit</button><button className="danger-button" type="button" disabled={isSaving} onClick={() => handleDelete(project)}>Delete</button></>}{user?.roles.includes('Admin') && <Link className="button-link" to={`/projects/${project.id}/members`}>Members</Link>}</></article>)}</div>}
          </article>

          {canWrite && <article className="panel form-panel">
            <div className="panel-heading"><div><p className="eyebrow">GET STARTED</p><h2>{editingId ? 'Edit project' : 'Create a project'}</h2></div><span className="form-icon">＋</span></div>
            <form onSubmit={handleSubmit}>
              <label htmlFor="name">Project name <span>*</span></label>
              <input ref={nameInput} id="name" name="name" value={form.name} onChange={handleChange} placeholder="e.g. Customer Portal" maxLength={120} required />
              <label htmlFor="description">Description</label>
              <textarea id="description" name="description" value={form.description} onChange={handleChange} placeholder="What is this project about?" rows={3} maxLength={1000} />
              <label htmlFor="ownerName">Project owner <span>*</span></label>
              <input id="ownerName" name="ownerName" value={form.ownerName} onChange={handleChange} placeholder="Enter owner's name" maxLength={120} required />
              <label htmlFor="status">Status</label>
              <select id="status" name="status" value={form.status} onChange={handleChange}>{['Planning', 'Active', 'Completed', 'Archived'].map(status => <option key={status}>{status}</option>)}</select>

              {notice && <p className="message success-message" role="status">{notice}</p>}
              <div className="action-group form-actions"><button className="primary-button" type="submit" disabled={isSaving}>{isSaving ? 'Saving…' : editingId ? 'Save changes' : 'Create project'}</button>
                          {editingId && <button type="button" disabled={isSaving} onClick={() => { setEditingId(null); setForm(initialForm); }}>Cancel editing</button>}</div>
            </form>
            <p className="form-footnote">Your project will be saved to SQL Server through the API.</p>
          </article>}
        </section>
        <footer className="page-footer"><span>OpsPilot · Learning project</span><span>Tasks and membership</span></footer>
      </div></main>
    </>
  );
}













