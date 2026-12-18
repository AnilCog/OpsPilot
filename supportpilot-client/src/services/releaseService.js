import { request } from './apiClient';
export function listReleases(filters={}){const query=new URLSearchParams();Object.entries(filters).forEach(([key,value])=>{if(value!==''&&value!=null)query.set(key,String(value));});return request(`/releases${query.size?`?${query}`:''}`);}
export const getRelease=id=>request(`/releases/${id}`);
export const getReleaseHistory=id=>request(`/releases/${id}/history`);
export const getApproverOptions=id=>request(`/releases/${id}/approver-options`);
export const createRelease=body=>request('/releases',{method:'POST',body:JSON.stringify(body)});
export const updateRelease=(id,body)=>request(`/releases/${id}`,{method:'PUT',body:JSON.stringify(body)});
export const releaseCommand=(id,action,body)=>request(`/releases/${id}/${action}`,{method:'POST',body:JSON.stringify(body)});
export const decideReleaseApproval=(id,approvalId,body)=>request(`/releases/${id}/approvals/${approvalId}/decision`,{method:'POST',body:JSON.stringify(body)});
