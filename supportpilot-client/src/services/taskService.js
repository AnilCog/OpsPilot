import { request } from './apiClient';
export function getTasks(filters = {}) {
  const query = new URLSearchParams();
  Object.entries(filters).forEach(([name, value]) => { if (value !== '' && value !== false && value != null) query.set(name, String(value)); });
  return request(`/tasks${query.size ? `?${query}` : ''}`);
}
export const getTask = id => request(`/tasks/${id}`);
export const createTask = task => request('/tasks', { method: 'POST', body: JSON.stringify(task) });
export const updateTask = (id, task) => request(`/tasks/${id}`, { method: 'PUT', body: JSON.stringify(task) });
export const archiveTask = (id, rowVersion) => request(`/tasks/${id}/archive`, { method: 'POST', body: JSON.stringify({ rowVersion }) });
export const getMembers = projectId => request(`/projects/${projectId}/members`);
export const getUsers = () => request('/users');
export const saveMember = (projectId, userId, canManage) => request(`/projects/${projectId}/members/${encodeURIComponent(userId)}`, { method: 'PUT', body: JSON.stringify({ canManage }) });
export const removeMember = (projectId, userId) => request(`/projects/${projectId}/members/${encodeURIComponent(userId)}`, { method: 'DELETE' });
