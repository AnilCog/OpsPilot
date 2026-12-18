export class ApiError extends Error {
  constructor(message, status) { super(message); this.name = 'ApiError'; this.status = status; }
}
let csrfToken;
const listeners = new Set();
export function clearCsrf() { csrfToken = undefined; }
export function onUnauthorized(listener) { listeners.add(listener); return () => listeners.delete(listener); }

async function send(path, options = {}) {
  const base = import.meta.env.VITE_API_BASE_URL;
  if (!base) throw new Error('VITE_API_BASE_URL is not configured. Restart Vite after configuring it.');
  const response = await fetch(`${base.replace(/\/$/, '')}${path}`, {
    ...options, credentials: 'include', cache: 'no-store',
    headers: { Accept: 'application/json', ...(options.body ? { 'Content-Type': 'application/json' } : {}), ...options.headers },
  });
  if (!response.ok) {
    const details = await response.json().catch(() => null);
    if (response.status === 401 && !['/auth/login', '/auth/me'].includes(path)) {
      clearCsrf(); listeners.forEach(listener => listener());
    }
    const messages = details?.errors ? Object.values(details.errors).flat().join(' ') : null;
    const fallback = response.status === 401 ? 'Your session has ended. Please sign in again.'
      : response.status === 403 ? 'Your role does not allow this action.'
      : response.status === 429 ? 'Too many sign-in attempts. Please try again later.' : `Request failed (${response.status})`;
    throw new ApiError(messages || details?.message || ([401,403,429].includes(response.status) ? fallback : details?.title) || fallback, response.status);
  }
  return response.status === 204 ? null : response.json();
}
export async function request(path, options = {}) {
  if (!['GET', 'HEAD', 'OPTIONS'].includes((options.method || 'GET').toUpperCase())) {
    csrfToken ??= (await send('/auth/csrf')).token;
    try { return await send(path, { ...options, headers: { ...options.headers, 'X-CSRF-TOKEN': csrfToken } }); }
    catch (error) { if (error.status === 400) clearCsrf(); throw error; }
  }
  return send(path, options);
}

