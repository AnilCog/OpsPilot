import { afterEach, beforeEach, expect, test, vi } from 'vitest';
let createProject, deleteProject, getProjects;
beforeEach(async () => {
  vi.resetModules();
  vi.stubEnv('VITE_API_BASE_URL', 'http://localhost:5080/api');
  ({ createProject, deleteProject, getProjects } = await import('./projectService'));
});
afterEach(() => { vi.unstubAllGlobals(); vi.unstubAllEnvs(); });
test('surfaces ASP.NET field validation without raw JSON', async () => {
  vi.stubEnv('VITE_API_BASE_URL', 'http://localhost:5080/api');
  vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({ ok: true, status: 200, json: async () => ({ token: 'csrf-test-token' }) }).mockResolvedValue({ ok: false, status: 400, json: async () => ({ errors: { Name: ['Name is required.'] } }) }));
  await expect(createProject({})).rejects.toThrow('Name is required.');
});
test('handles DELETE 204 without attempting to parse an empty body', async () => {
  vi.stubEnv('VITE_API_BASE_URL', 'http://localhost:5080/api');
  const json = vi.fn();
  vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({ ok: true, status: 200, json: async () => ({ token: 'csrf-test-token' }) }).mockResolvedValue({ ok: true, status: 204, json }));
  await expect(deleteProject(3)).resolves.toBeNull();
  expect(json).not.toHaveBeenCalled();
});
test('reports non-JSON server failures using the status', async () => {
  vi.stubEnv('VITE_API_BASE_URL', 'http://localhost:5080/api');
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false, status: 503, json: async () => { throw new Error('not JSON'); } }));
  await expect(getProjects()).rejects.toThrow('Request failed (503)');
});


