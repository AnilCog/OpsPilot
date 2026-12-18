import { request, clearCsrf } from './apiClient';
export const getSession = () => request('/auth/me');
export async function login(email, password) {
  const result = await request('/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) });
  clearCsrf();
  return result;
}
export async function logout() {
  await request('/auth/logout', { method: 'POST' });
  clearCsrf();
}
export const createUser = user => request('/users', { method: 'POST', body: JSON.stringify(user) });
