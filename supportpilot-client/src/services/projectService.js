import { request } from './apiClient';
export const getProjects = () => request('/projects');
export const createProject = project => request('/projects', { method: 'POST', body: JSON.stringify(project) });
export const updateProject = (id, project) => request(`/projects/${id}`, { method: 'PUT', body: JSON.stringify(project) });
export const deleteProject = id => request(`/projects/${id}`, { method: 'DELETE' });
