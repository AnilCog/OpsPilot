import { initialListFilters } from '../services/listFilters';
import { useRef, useState } from 'react';
import { useAuth } from '../auth/AuthContext';
import { useProjects } from '../hooks/useProjects';
import { useTasks, useMembers } from '../hooks/useTasks';
import { getTask, createTask, updateTask, archiveTask } from '../services/taskService';

const statuses = ['To Do', 'In Progress', 'Ready for Test', 'Testing', 'Done'];
const priorities = ['Low', 'Medium', 'High', 'Critical'];
const blank = project => ({ projectItemId: String(project || ''), title: '', description: '', assigneeId: '', status: 'To Do', priority: 'Medium', dueDate: '', testingNotes: '' });
function fromTask(task) { return { ...blank(task.projectItemId), title: task.title, description: task.description, assigneeId: task.assigneeId || '', status: task.status, priority: task.priority, dueDate: task.dueDate || '', testingNotes: task.testingNotes || '' }; }

export default function TasksPage() {
  const { user } = useAuth();
  const { projects, isLoading: projectsLoading, error: projectsError } = useProjects();
  const [filters, setFilters] = useState(() => initialListFilters({ projectId: '', assigneeId: '', status: '', priority: '', includeArchived: false }));
  const { tasks, loading, error: listError, reload } = useTasks(filters);
  const [selected, setSelected] = useState(null);
  const [formOpen, setFormOpen] = useState(false);
  const [form, setForm] = useState(blank());
  const [busy, setBusy] = useState(false);
  const [detailLoading, setDetailLoading] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const selection = useRef(0);
  const roster = useMembers(formOpen ? form.projectItemId : '');
  const filterRoster = useMembers(filters.projectId);
  const manageable = projects.filter(p => p.status !== 'Archived' && (user.roles.includes('Admin') || p.canManage));
  const permissions = selected?.permissions || { canManage: true, canEditContent: true, canTest: true, allowedStatuses: statuses };
  const editable = !selected || permissions.canManage || permissions.canEditContent || permissions.canTest;
  function filter(event) {
    const { name, value, checked, type } = event.target;
    setFilters(current => ({ ...current, [name]: type === 'checkbox' ? checked : value, ...(name === 'projectId' ? { assigneeId: '' } : {}) }));
  }
  function change(event) { setForm(current => ({ ...current, [event.target.name]: event.target.value, ...(event.target.name === 'projectItemId' ? { assigneeId: '' } : {}) })); }
  function newTask() { selection.current++; setSelected(null); setForm(blank(manageable[0]?.id)); setFormOpen(true); setError(''); setNotice(''); }
  async function showTask(id) {
    const current = ++selection.current; setDetailLoading(true); setError(''); setNotice(''); setFormOpen(false); setSelected(null);
    try {
      const task = await getTask(id);
      if (current === selection.current) { setSelected(task); setForm(fromTask(task)); setFormOpen(true); }
    } catch (err) { if (current === selection.current) setError(err.message); }
    finally { if (current === selection.current) setDetailLoading(false); }
  }
  async function submit(event) {
    event.preventDefault(); setError(''); setNotice('');
    if (!form.title.trim()) { setError('Task title cannot be blank.'); return; }
    if (!form.projectItemId) { setError('Choose a project.'); return; }
    setBusy(true);
    const body = { ...form, title: form.title.trim(), description: form.description.trim(), testingNotes: form.testingNotes.trim(),
      projectItemId: Number(form.projectItemId), assigneeId: form.assigneeId || null, dueDate: form.dueDate || null,
      ...(selected ? { rowVersion: selected.rowVersion } : {}) };
    try {
      const task = await (selected ? updateTask(selected.id, body) : createTask(body));
      setSelected(task); setForm(fromTask(task)); setNotice(selected ? 'Task updated.' : 'Task created.'); await reload();
    } catch (err) { setError(err.status === 409 ? `${err.message} Your draft is kept. Use Reload task to load current values before retrying.` : err.message); }
    finally { setBusy(false); }
  }
  async function archive() {
    setBusy(true); setError(''); setNotice('');
    try { const task = await archiveTask(selected.id, selected.rowVersion); setSelected(task); setForm(fromTask(task)); setNotice('Task archived.'); await reload(); }
    catch (err) { setError(err.message); }
    finally { setBusy(false); }
  }
  return <main className="task-page">
    <header className="topbar"><div><p className="eyebrow">PROJECT OPERATIONS</p><h1>Tasks</h1><p>Only projects you are authorized to access appear here.</p></div><button type="button" className="primary-button" disabled={projectsLoading || !manageable.length || busy || detailLoading} onClick={newTask}>New task</button></header><div className="page-scroll" id="page-content" role="region" aria-label="Tasks content" tabIndex={0}>
    {!projectsLoading && !manageable.length && <p>Task creation requires an active project you manage. Existing authorized tasks may still be viewed.</p>}
    <section className="panel task-filters" aria-label="Task filters">
      <label>Filter by project<select name="projectId" value={filters.projectId} onChange={filter}><option value="">All authorized projects</option>{projects.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select></label>
      <label>Filter by assignee<select name="assigneeId" value={filters.assigneeId} onChange={filter}><option value="">All assignees</option><option value="unassigned">Unassigned</option><option value={user.id}>Assigned to me</option>{filterRoster.members.filter(m => m.userId !== user.id).map(m => <option key={m.userId} value={m.userId}>{m.email}</option>)}</select></label>
      <label>Filter by status<select name="status" value={filters.status} onChange={filter}><option value="">All statuses</option>{statuses.map(s => <option key={s}>{s}</option>)}</select></label>
      <label>Filter by priority<select name="priority" value={filters.priority} onChange={filter}><option value="">All priorities</option>{priorities.map(p => <option key={p}>{p}</option>)}</select></label>
      <label className="checkbox-label"><input type="checkbox" name="includeArchived" checked={filters.includeArchived} onChange={filter} />Include archived</label>
      <button type="button" onClick={reload} disabled={loading || busy}>Refresh tasks</button>
    </section>
    {(projectsError || listError || error || filterRoster.error) && <p role="alert" className="message error-message">{error || listError || projectsError || filterRoster.error}</p>}
    {notice && <p role="status" className="message success-message">{notice}</p>}
    <div className="tasks-layout">
      <section className="panel" aria-label="Task list"><h2>Authorized tasks</h2>
        {loading ? <p role="status">Loading tasks…</p> : listError ? <p>Tasks are unavailable. Refresh to retry.</p> : tasks.length === 0 ? <p>No tasks match these filters.</p> : tasks.map(task => <article className="task-row" key={task.id}><h3>{task.title}</h3><p>{task.projectName} · {task.status} · {task.priority}{task.isArchived ? ' · Archived' : ''}</p><p>Assignee: {task.assigneeEmail || 'Unassigned'} · Due: {task.dueDate || 'Not set'}</p><button type="button" disabled={busy || detailLoading} onClick={() => showTask(task.id)} aria-label={`View task: ${task.title}`}>View details</button></article>)}
      </section>
      <section className="panel form-panel" aria-label="Task details">
        <h2>{selected ? 'Task details' : formOpen ? 'Create task' : 'Select a task'}</h2>
        {detailLoading && <p role="status">Loading task details…</p>}
        {!formOpen && !detailLoading && <p>Select View details, or create a task if you manage a project.</p>}
        {formOpen && <>
          {selected && <><p>Created by {selected.creatorEmail || 'Legacy record'} · {selected.createdAtUtc}</p><p>Updated {selected.updatedAtUtc}{selected.isArchived ? ' · Archived' : ''}</p><button type="button" onClick={() => showTask(selected.id)} disabled={busy}>Reload task</button></>}
          {roster.loading && <p role="status">Loading project members…</p>}{roster.error && <><p role="alert">{roster.error}</p><button type="button" onClick={roster.reload}>Retry members</button></>}
          <form onSubmit={submit}><fieldset disabled={busy || detailLoading}>
            <label htmlFor="task-project">Project</label><select id="task-project" name="projectItemId" value={form.projectItemId} onChange={change} disabled={!!selected} required><option value="">Choose a project</option>{(selected ? projects : manageable).map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select>
            <label htmlFor="task-title">Title</label><input id="task-title" name="title" value={form.title} onChange={change} maxLength={160} required disabled={!permissions.canEditContent} />
            <label htmlFor="task-description">Description</label><textarea id="task-description" name="description" value={form.description} onChange={change} maxLength={1000} disabled={!permissions.canEditContent} />
            <label htmlFor="task-assignee">Assignee</label><select id="task-assignee" name="assigneeId" value={form.assigneeId} onChange={change} disabled={!permissions.canManage || roster.loading || !!roster.error}><option value="">Unassigned</option>{roster.members.map(m => <option value={m.userId} key={m.userId} disabled={!m.assignable}>{m.email}{m.assignable ? '' : ' (not eligible)'}</option>)}{form.assigneeId && !roster.members.some(m => m.userId === form.assigneeId) && <option value={form.assigneeId} disabled>{selected?.assigneeEmail || 'Historical assignee'}</option>}</select>
            <label htmlFor="task-status">Status</label><select id="task-status" name="status" value={form.status} onChange={change} disabled={!editable}>{permissions.allowedStatuses.map(s => <option key={s}>{s}</option>)}</select>
            <label htmlFor="task-priority">Priority</label><select id="task-priority" name="priority" value={form.priority} onChange={change} disabled={!permissions.canManage}>{priorities.map(p => <option key={p}>{p}</option>)}</select>
            <label htmlFor="task-due">Due date</label><input id="task-due" type="date" name="dueDate" value={form.dueDate} onChange={change} disabled={!permissions.canManage} />
            <label htmlFor="task-testing">Testing notes</label><textarea id="task-testing" name="testingNotes" value={form.testingNotes} onChange={change} maxLength={2000} disabled={!permissions.canTest} />
            <div className="action-group form-actions">{editable && <button className="primary-button" type="submit" disabled={roster.loading || !!roster.error}>{busy ? 'Saving…' : selected ? 'Save task' : 'Create task'}</button>}
            {selected?.permissions.canManage && <button className="danger-button" type="button" disabled={busy} onClick={archive}>Archive task</button>}</div>
          </fieldset></form>
        </>}
      </section>
    </div>
  </div></main>;
}


