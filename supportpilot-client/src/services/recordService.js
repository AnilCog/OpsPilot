import { request } from './apiClient';
export function listRecords(kind, filters = {}) {
  const query = new URLSearchParams();
  Object.entries(filters).forEach(([key, value]) => { if (value !== '' && value !== false && value != null) query.set(key, String(value)); });
  return request(`/${kind}${query.size ? `?${query}` : ''}`);
}
export const getRecord = (kind, id) => request(`/${kind}/${id}`);
export const createRecord = (kind, body) => request(`/${kind}`, { method: 'POST', body: JSON.stringify(body) });
export const updateRecord = (kind, id, body) => request(`/${kind}/${id}`, { method: 'PUT', body: JSON.stringify(body) });
export const getRiskScale = () => request('/risks/scale');
