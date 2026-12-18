import { afterEach,expect,test,vi } from 'vitest';
import { loadEnv } from 'vite';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
const root=fileURLToPath(new URL('../../',import.meta.url));
afterEach(()=>vi.unstubAllEnvs());
test.each(['development','production'])('%s client environment exposes only public configuration',mode=>{
 vi.stubEnv('SERVER_ONLY_SECRET_TEST','synthetic-server-only-marker');const env=loadEnv(mode,root,'VITE_');expect(env.VITE_API_BASE_URL).toBe('/api');expect(env).not.toHaveProperty('SERVER_ONLY_SECRET_TEST');expect(JSON.stringify(env)).not.toContain('synthetic-server-only-marker');const file=readFileSync(new URL(`../../.env.${mode}`,import.meta.url),'utf8');expect(file.trim()).toBe('VITE_API_BASE_URL=/api');
});
