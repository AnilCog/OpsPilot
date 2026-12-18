import { useCallback, useEffect, useRef, useState } from 'react';
import { getTasks, getMembers } from '../services/taskService';
export function useTasks(filters) {
  const [tasks, setTasks] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const version = useRef(0);
  const latestFilters = useRef(filters);
  latestFilters.current = filters;
  const reload = useCallback(async () => {
    const current = ++version.current;
    setLoading(true); setError('');
    try { const data = await getTasks(latestFilters.current); if (current === version.current) setTasks(data); }
    catch (err) { if (current === version.current) { setTasks([]); setError(err.message); } }
    finally { if (current === version.current) setLoading(false); }
  }, []);
  useEffect(() => { reload(); return () => { version.current++; }; }, [filters, reload]);
  return { tasks, loading, error, reload };
}
export function useMembers(projectId) {
  const [revision, setRevision] = useState(0);
  const [members, setMembers] = useState([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  useEffect(() => {
    let active = true; setMembers([]); setError('');
    if (!projectId) { setLoading(false); return; }
    setLoading(true);
    getMembers(projectId).then(data => { if (active) setMembers(data); }).catch(err => { if (active) setError(err.message); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [projectId, revision]);
  return { members, loading, error, reload: () => setRevision(current => current + 1) };
}


