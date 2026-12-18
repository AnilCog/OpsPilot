import { expect, test } from 'vitest';
import { safeReturnPath } from './returnPath';
test('preserves known workspace routes and their filters', () => {
 for (const path of ['/projects', '/projects/7/members', '/tasks?projectId=7', '/issues', '/risks', '/governance', '/releases', '/dashboard', '/learning?topic=14#practice', '/admin/users']) expect(safeReturnPath(path)).toBe(path);
});
test('rejects external, malformed and unknown return destinations', () => {
 for (const path of [undefined, null, {}, '/login', '/unknown', '//example.com', 'https://example.com', '/projects/../login', '/tasks/extra', '/projects\\example.com']) expect(safeReturnPath(path)).toBe('/projects');
});
