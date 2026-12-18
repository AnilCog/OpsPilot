import { afterEach, beforeEach, expect, test, vi } from 'vitest';
let request, onUnauthorized;
beforeEach(async () => {
  vi.resetModules(); vi.stubEnv('VITE_API_BASE_URL', '/api');
  ({ request, onUnauthorized } = await import('./apiClient'));
});
afterEach(() => { vi.unstubAllGlobals(); vi.unstubAllEnvs(); });
test('unsafe requests include cookies and an antiforgery header', async () => {
  const fetch = vi.fn().mockResolvedValueOnce({ ok: true, status: 200, json: async () => ({ token: 'csrf-only-test' }) })
    .mockResolvedValueOnce({ ok: true, status: 204 });
  vi.stubGlobal('fetch', fetch);
  await request('/projects/1', { method: 'DELETE' });
  expect(fetch).toHaveBeenNthCalledWith(1, '/api/auth/csrf', expect.objectContaining({ credentials: 'include' }));
  expect(fetch).toHaveBeenNthCalledWith(2, '/api/projects/1', expect.objectContaining({ credentials: 'include', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf-only-test' }) }));
});
test('403 reports insufficient role without logging the user out', async () => {
  const expired = vi.fn(); const unsubscribe = onUnauthorized(expired);
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false, status: 403, json: async () => ({}) }));
  await expect(request('/projects')).rejects.toMatchObject({ status: 403, message: 'Your role does not allow this action.' });
  expect(expired).not.toHaveBeenCalled(); unsubscribe();
});
