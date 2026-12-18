import { useCallback, useEffect, useRef, useState } from 'react';
import { createProject, getProjects, updateProject, deleteProject } from '../services/projectService';

export function useProjects() {
  const [projects, setProjects] = useState([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const requestVersion = useRef(0);
  const loadProjects = useCallback(async () => {
    const version = ++requestVersion.current;
    setIsLoading(true);
    setError('');
    try {
      const data = await getProjects();
      if (version === requestVersion.current) setProjects(data);
    } catch (err) {
      if (version === requestVersion.current) setError(`Could not load projects. ${err.message}`);
    } finally {
      if (version === requestVersion.current) setIsLoading(false);
    }
  }, []);
  useEffect(() => {
    loadProjects();
    return () => { requestVersion.current++; };
  }, [loadProjects]);
  async function saveProject(form, id) {
    const saved = await (id ? updateProject(id, form) : createProject(form));
    setError('');
    requestVersion.current++;
    setIsLoading(false);
    setProjects(current => id ? current.map(p => p.id === id ? saved : p) : [saved, ...current]);
  }
  async function removeProject(id) {
    await deleteProject(id);
    setError('');
    requestVersion.current++;
    setIsLoading(false);
    setProjects(current => current.filter(p => p.id !== id));
  }
  return { projects, isLoading, error, loadProjects, saveProject, removeProject };
}

