import { request } from './apiClient';
export function getDashboard(filters={}){const query=new URLSearchParams();Object.entries(filters).forEach(([key,value])=>{if(value!==''&&value!=null)query.set(key,String(value));});return request(`/dashboard${query.size?`?${query}`:''}`);}
