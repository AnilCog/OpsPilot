import { request } from './apiClient';
const base = '/governance/reviews';
export function listReviews(filters = {}) {
  const query = new URLSearchParams(); Object.entries(filters).forEach(([key,value]) => { if (value !== '' && value !== false && value != null) query.set(key,String(value)); });
  return request(`${base}${query.size ? `?${query}` : ''}`);
}
export const getReview = id => request(`${base}/${id}`);
export const getGovernanceHistory = id => request(`${base}/${id}/history`);
export const createReview = body => request(base,{method:'POST',body:JSON.stringify(body)});
export const updateReview = (id,body) => request(`${base}/${id}`,{method:'PUT',body:JSON.stringify(body)});
export const recordDecision = (id,body) => request(`${base}/${id}/decisions`,{method:'POST',body:JSON.stringify(body)});
export const createGovernanceAction = (id,body) => request(`${base}/${id}/actions`,{method:'POST',body:JSON.stringify(body)});
export const updateGovernanceAction = (id,actionId,body) => request(`${base}/${id}/actions/${actionId}`,{method:'PUT',body:JSON.stringify(body)});
