import { useCallback, useEffect, useRef, useState } from 'react';
import { listRecords, getRiskScale } from '../services/recordService';
import { getTasks } from '../services/taskService';
export function useProjectRecords(kind, filters) {
  const [records, setRecords] = useState([]); const [loading, setLoading] = useState(true); const [error, setError] = useState('');
  const version = useRef(0); const current = useRef({ kind, filters });
  const reload = useCallback(async () => {
    const request = ++version.current; setLoading(true); setError('');
    try { const data = await listRecords(current.current.kind, current.current.filters); if (request === version.current) setRecords(data); }
    catch (err) { if (request === version.current) { setRecords([]); setError(err.message); } }
    finally { if (request === version.current) setLoading(false); }
  }, []);
  useEffect(() => {
    current.current = { kind, filters }; reload();
    return () => { version.current++; };
  }, [kind, filters, reload]);
  return { records, loading, error, reload };
}
export function useProjectTaskOptions(projectId) {
  const [tasks, setTasks] = useState([]); const [loading, setLoading] = useState(false); const [error, setError] = useState('');
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    let active = true; setTasks([]); setError('');
    if (!projectId) { setLoading(false); return; }
    setLoading(true);
    getTasks({ projectId }).then(data => { if (active) setTasks(data); }).catch(err => { if (active) setError(err.message); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [projectId, revision]);
  return { tasks, loading, error, reload: () => setRevision(r => r + 1) };
}
export function useRiskScale(enabled) {
  const [scale, setScale] = useState(null); const [error, setError] = useState(''); const [loading, setLoading] = useState(enabled);
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    if (!enabled) return;
    let active = true; setLoading(true); setError('');
    getRiskScale().then(data => { if (active) setScale(data); }).catch(err => { if (active) { setScale(null); setError(err.message); } })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [enabled, revision]);
  return { scale, error, loading, reload: () => setRevision(r => r + 1) };
}
export function previewRisk(probability, impact, scale) {
  const p = Number(probability); const i = Number(impact);
  if (!scale || !Number.isInteger(p) || !Number.isInteger(i) || p < scale.min || p > scale.max || i < scale.min || i > scale.max) return null;
  const score = p * i;
  return { score, riskLevel: scale.levels.find(level => score >= level.min && score <= level.max)?.name };
}
