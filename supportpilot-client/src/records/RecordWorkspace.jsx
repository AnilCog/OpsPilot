import { initialListFilters } from '../services/listFilters';
import { useEffect, useRef, useState } from 'react';
import { useAuth } from '../auth/AuthContext';
import { useProjects } from '../hooks/useProjects';
import { useMembers } from '../hooks/useTasks';
import { useProjectRecords, useProjectTaskOptions, useRiskScale, previewRisk } from '../hooks/useProjectRecords';
import { getRecord, createRecord, updateRecord } from '../services/recordService';

const ranks = ['Low', 'Medium', 'High', 'Critical'];
const categories = ['Bug', 'Incident', 'Improvement', 'Other'];
const statuses = { issues: ['Open', 'In Progress', 'Resolved', 'Closed'], risks: ['Open', 'Mitigating', 'Accepted', 'Closed'] };
function blank(projectId) {
  return { projectItemId: String(projectId || ''), workTaskId: '', title: '', description: '', status: 'Open', category: 'Bug', severity: 'Medium', priority: 'Medium',
    assigneeId: '', targetResolutionDate: '', resolutionNotes: '', probability: '1', impact: '1', ownerId: '', mitigationPlan: '', contingencyPlan: '', closureNotes: '', reviewDate: '' };
}
function draft(record) {
  const result = blank(record.projectItemId);
  Object.keys(result).forEach(key => { if (record[key] != null) result[key] = String(record[key]); });
  return result;
}
// The two screens share request/form lifecycle; their fields and permissions remain explicit below.
export default function RecordWorkspace({ kind }) {
  const risk = kind === 'risks'; const singular = risk ? 'Risk' : 'Issue'; const plural = risk ? 'Risks' : 'Issues'; const person = risk ? 'ownerId' : 'assigneeId';
  const { user } = useAuth();
  const { projects, isLoading: projectsLoading, error: projectError } = useProjects();
  const [filters, setFilters] = useState(() => initialListFilters({ projectId: '', status: '', [person]: '', ...(risk ? { riskLevel: '' } : { severity: '', priority: '' }), includeClosed: false }));
  const { records, loading, error: listError, reload } = useProjectRecords(kind, filters);
  const [selected, setSelected] = useState(null); const [open, setOpen] = useState(false); const [form, setForm] = useState(blank());
  const [busy, setBusy] = useState(false); const [detailLoading, setDetailLoading] = useState(false);
  const [error, setError] = useState(''); const [notice, setNotice] = useState(''); const selection = useRef(0);
  const roster = useMembers(open ? form.projectItemId : ''); const filterRoster = useMembers(filters.projectId);
  const taskOptions = useProjectTaskOptions(open ? form.projectItemId : ''); const scaleState = useRiskScale(risk);
  useEffect(() => () => { selection.current++; }, []);
  const canManageProject = project => user.roles.includes('Admin') || project?.canManage;
  const available = projects.filter(project => project.status !== 'Archived' && (!risk || canManageProject(project)));
  const managingNew = !!projects.find(project => String(project.id) === form.projectItemId && canManageProject(project));
  const permissions = selected?.permissions || { canManage: managingNew, canEditContent: true, canEditNotes: true, canEditPlans: true, allowedStatuses: ['Open'] };
  const editable = !selected || permissions.canManage || permissions.canEditContent || (risk ? permissions.canEditPlans : permissions.canEditNotes);
  const metadata = !selected || permissions.canManage;
  const preview = risk ? previewRisk(form.probability, form.impact, scaleState.scale) : null;
  const refsBusy = roster.loading || taskOptions.loading; const refsError = roster.error || taskOptions.error;
  function change(event) {
    const { name, value } = event.target;
    setForm(current => ({ ...current, [name]: value, ...(name === 'projectItemId' ? { workTaskId: '', ownerId: '', assigneeId: '' } : {}) }));
  }
  function filter(event) {
    const { name, value, type, checked } = event.target;
    setFilters(current => ({ ...current, [name]: type === 'checkbox' ? checked : value, ...(name === 'projectId' ? { [person]: '' } : {}) }));
  }
  function start() { selection.current++; setSelected(null); setForm(blank(available[0]?.id)); setOpen(true); setError(''); setNotice(''); }
  async function show(id) {
    const current = ++selection.current; setOpen(false); setSelected(null); setDetailLoading(true); setError(''); setNotice('');
    try { const record = await getRecord(kind, id); if (current === selection.current) { setSelected(record); setForm(draft(record)); setOpen(true); } }
    catch (err) { if (current === selection.current) setError(err.message); }
    finally { if (current === selection.current) setDetailLoading(false); }
  }
  async function submit(event) {
    event.preventDefault(); setError(''); setNotice('');
    if (!form.title.trim()) { setError('Title cannot be blank.'); return; }
    if (!form.projectItemId) { setError('Choose a project.'); return; }
    if (risk && (!preview || !form.ownerId)) { setError('Choose an eligible owner and probability/impact from the documented scale.'); return; }
    if (!risk && ['Resolved', 'Closed'].includes(form.status) && !form.resolutionNotes.trim()) { setError('Resolution notes are required to resolve or close an issue.'); return; }
    if (risk && form.status === 'Closed' && !form.closureNotes.trim()) { setError('Closure notes are required to close a risk.'); return; }
    const common = { projectItemId: Number(form.projectItemId), workTaskId: form.workTaskId ? Number(form.workTaskId) : null,
      title: form.title.trim(), description: form.description.trim(), status: form.status, ...(selected ? { rowVersion: selected.rowVersion } : {}) };
    const body = risk ? { ...common, probability: Number(form.probability), impact: Number(form.impact), ownerId: form.ownerId,
      mitigationPlan: form.mitigationPlan.trim(), contingencyPlan: form.contingencyPlan.trim(), closureNotes: form.closureNotes.trim(), reviewDate: form.reviewDate || null }
      : { ...common, category: form.category, severity: form.severity, priority: form.priority, assigneeId: form.assigneeId || null,
        targetResolutionDate: form.targetResolutionDate || null, resolutionNotes: form.resolutionNotes.trim() };
    setBusy(true);
    try {
      const saved = await (selected ? updateRecord(kind, selected.id, body) : createRecord(kind, body));
      setSelected(saved); setForm(draft(saved)); setNotice(`${singular} ${saved.status === 'Closed' ? 'closed' : selected ? 'updated' : 'created'}.`); await reload();
    } catch (err) { setError(err.status === 409 ? `${err.message} Your draft is kept. Use Reload record to review current data before retrying.` : err.message); }
    finally { setBusy(false); }
  }
  function choices(label, name, values, disabled = false) {
    return <><label htmlFor={`record-${name}`}>{label}</label><select id={`record-${name}`} name={name} value={form[name]} onChange={change} disabled={disabled}>{values.map(value => <option key={value}>{value}</option>)}</select></>;
  }
  function notes(label, name, disabled = false, required = false) {
    return <><label htmlFor={`record-${name}`}>{label}</label><textarea id={`record-${name}`} name={name} value={form[name]} onChange={change} maxLength={2000} disabled={disabled} required={required} /></>;
  }
  return <main className="task-page">
    <header className="topbar"><div><p className="eyebrow">PROJECT OPERATIONS</p><h1>{plural}</h1><p>{risk ? 'Assess and manage risks within authorized projects.' : 'Report and resolve issues within authorized projects.'}</p></div><button className="primary-button" type="button" onClick={start} disabled={projectsLoading || !available.length || busy || detailLoading || (risk && !scaleState.scale)}>New {singular.toLowerCase()}</button></header><div className="page-scroll" id="page-content" role="region" aria-label="Issues and risks content" tabIndex={0}>
    {risk && <section className="panel risk-scale" aria-label="Risk assessment scale"><h2>Risk assessment</h2><p>Score = probability × impact. Both use integers from 1 to 5.</p>{scaleState.loading ? <p role="status">Loading risk scale…</p> : scaleState.error ? <><p role="alert">{scaleState.error}</p><button type="button" onClick={scaleState.reload}>Retry risk scale</button></> : <p>{scaleState.scale?.levels.map(level => `${level.name}: ${level.min}–${level.max}`).join(' · ')}</p>}</section>}
    <section className="panel task-filters" aria-label={`${plural} filters`}>
      <label>Filter by project<select name="projectId" value={filters.projectId} onChange={filter}><option value="">All authorized projects</option>{projects.map(project => <option key={project.id} value={project.id}>{project.name}</option>)}</select></label>
      <label>Filter by status<select name="status" value={filters.status} onChange={filter}><option value="">All statuses</option>{statuses[kind].map(status => <option key={status}>{status}</option>)}</select></label>
      <label>Filter by {risk ? 'owner' : 'assignee'}<select name={person} value={filters[person]} onChange={filter}><option value="">All</option>{!risk && <option value="unassigned">Unassigned</option>}<option value={user.id}>Me</option>{filterRoster.members.filter(m => m.userId !== user.id).map(m => <option key={m.userId} value={m.userId}>{m.email}</option>)}</select></label>
      {risk ? <label>Filter by risk level<select name="riskLevel" value={filters.riskLevel} onChange={filter}><option value="">All levels</option>{scaleState.scale?.levels.map(level => <option key={level.name}>{level.name}</option>)}</select></label> : <>
        <label>Filter by severity<select name="severity" value={filters.severity} onChange={filter}><option value="">All severities</option>{ranks.map(rank => <option key={rank}>{rank}</option>)}</select></label>
        <label>Filter by priority<select name="priority" value={filters.priority} onChange={filter}><option value="">All priorities</option>{ranks.map(rank => <option key={rank}>{rank}</option>)}</select></label></>}
      <label className="checkbox-label"><input type="checkbox" name="includeClosed" checked={filters.includeClosed} onChange={filter} />Include closed</label><button type="button" onClick={reload} disabled={busy || loading}>Refresh list</button>
    </section>
    {(error || listError || projectError || filterRoster.error) && <p className="message error-message" role="alert">{error || listError || projectError || filterRoster.error}</p>}
    {notice && <p role="status" className="message success-message">{notice}</p>}
    <div className="tasks-layout"><section className="panel" aria-label={`${plural} list`}><h2>Authorized {plural.toLowerCase()}</h2>
      {loading ? <p role="status">Loading {plural.toLowerCase()}…</p> : listError ? <p>Records are unavailable. Refresh to retry.</p> : !records.length ? <p>No {plural.toLowerCase()} match these filters.</p> : records.map(record => <article className="task-row" key={record.id}><h3>{record.title}</h3><p>{record.projectName} · {record.status} · {risk ? `${record.score} (${record.riskLevel})` : `${record.severity} severity / ${record.priority} priority`}</p><p>{risk ? record.ownerEmail : record.assigneeEmail || 'Unassigned'}{record.taskTitle ? ` · Task: ${record.taskTitle}` : ''}</p><button type="button" disabled={busy || detailLoading} onClick={() => show(record.id)} aria-label={`View ${singular.toLowerCase()}: ${record.title}`}>View details</button></article>)}
    </section><section className="panel form-panel" aria-label={`${singular} details`}><h2>{selected ? `${singular} details` : open ? `Create ${singular.toLowerCase()}` : 'Select a record'}</h2>
      {detailLoading && <p role="status">Loading record…</p>}
      {open && <>
        {selected && <><p>{risk ? 'Created by' : 'Reported by'} {risk ? selected.creatorEmail : selected.reporterEmail} · {selected.createdAtUtc}</p><p>Updated {selected.updatedAtUtc}{selected.closedAtUtc ? ` · Closed ${selected.closedAtUtc}` : ''}</p>{!risk && selected.resolvedAtUtc && <p>Resolved {selected.resolvedAtUtc}</p>}<button type="button" disabled={busy} onClick={() => show(selected.id)}>Reload record</button></>}
        {refsBusy && <p role="status">Loading project references…</p>}{refsError && <><p role="alert">{refsError}</p><button type="button" onClick={() => { roster.reload(); taskOptions.reload(); }}>Retry references</button></>}
        <form onSubmit={submit}><fieldset disabled={busy || detailLoading}>
          <label htmlFor="record-project">Project</label><select id="record-project" name="projectItemId" value={form.projectItemId} onChange={change} required disabled={!!selected}><option value="">Choose a project</option>{(selected ? projects : available).map(project => <option key={project.id} value={project.id}>{project.name}</option>)}</select>
          <label htmlFor="record-task">Linked task (optional)</label><select id="record-task" name="workTaskId" value={form.workTaskId} onChange={change} disabled={!metadata || taskOptions.loading}><option value="">No linked task</option>{taskOptions.tasks.map(task => <option key={task.id} value={task.id}>{task.title}</option>)}{form.workTaskId && !taskOptions.tasks.some(task => String(task.id) === form.workTaskId) && <option value={form.workTaskId} disabled>{selected?.taskTitle || 'Historical task'}</option>}</select>
          <label htmlFor="record-title">Title</label><input id="record-title" name="title" value={form.title} onChange={change} maxLength={160} required disabled={!permissions.canEditContent} />
          <label htmlFor="record-description">Description</label><textarea id="record-description" name="description" value={form.description} onChange={change} maxLength={1000} disabled={!permissions.canEditContent} />
          {risk ? <>
            <label htmlFor="record-probability">Probability</label><select id="record-probability" name="probability" value={form.probability} onChange={change} disabled={!metadata} required>{scaleState.scale?.probabilityLabels.map((label, index) => <option key={index} value={index + scaleState.scale.min}>{index + scaleState.scale.min} — {label}</option>)}</select>
            <label htmlFor="record-impact">Impact</label><select id="record-impact" name="impact" value={form.impact} onChange={change} disabled={!metadata} required>{scaleState.scale?.impactLabels.map((label, index) => <option key={index} value={index + scaleState.scale.min}>{index + scaleState.scale.min} — {label}</option>)}</select>
            <p role="status">{preview ? `Score preview: ${preview.score} · ${preview.riskLevel}` : 'Select a valid assessment.'}</p>{selected && <p>Saved assessment: {selected.score} · {selected.riskLevel}</p>}
          </> : <>{choices('Category', 'category', categories, !metadata)}{choices('Severity', 'severity', ranks, !metadata)}{choices('Priority', 'priority', ranks, !metadata)}</>}
          <label htmlFor="record-person">{risk ? 'Owner' : 'Assignee'}</label><select id="record-person" name={person} value={form[person]} onChange={change} required={risk} disabled={!permissions.canManage || roster.loading}><option value="">{risk ? 'Choose an owner' : 'Unassigned'}</option>{roster.members.map(member => <option key={member.userId} value={member.userId} disabled={!member.assignable}>{member.email}{member.assignable ? '' : ' (not eligible)'}</option>)}{form[person] && !roster.members.some(member => member.userId === form[person]) && <option value={form[person]} disabled>{(risk ? selected?.ownerEmail : selected?.assigneeEmail) || 'Historical member'}</option>}</select>
          {choices('Status', 'status', permissions.allowedStatuses, !editable)}
          <label htmlFor="record-date">{risk ? 'Review date' : 'Target resolution date'}</label><input id="record-date" name={risk ? 'reviewDate' : 'targetResolutionDate'} type="date" value={form[risk ? 'reviewDate' : 'targetResolutionDate']} onChange={change} disabled={risk ? !permissions.canEditPlans : !metadata} />
          {risk ? <>{notes('Mitigation plan', 'mitigationPlan', !permissions.canEditPlans)}{notes('Contingency plan', 'contingencyPlan', !permissions.canEditPlans)}{notes('Closure notes', 'closureNotes', !permissions.canManage, form.status === 'Closed')}</> : notes('Resolution notes', 'resolutionNotes', !permissions.canEditNotes, ['Resolved','Closed'].includes(form.status))}
          {editable && <button type="submit" className="primary-button" disabled={refsBusy || !!refsError || (risk && !scaleState.scale)}>{busy ? 'Saving…' : selected ? 'Save record' : `Create ${singular.toLowerCase()}`}</button>}
        </fieldset></form>
      </>}
      {!open && !detailLoading && <p>View details or create a record in an authorized active project.</p>}
    </section></div>
  </div></main>;
}

