import { useState } from 'react';
export const PREFERENCE_KEY = 'opspilot.learning.density';
export const COOKIE_NAME = 'opspilot-learning-density';
const valid = value => ['comfortable', 'compact'].includes(value);
const attrs = () => `Path=/learning; SameSite=Strict${window.location.protocol === 'https:' ? '; Secure' : ''}`;
export function readPracticePreferences() {
  const result = { cookie: 'Not set', local: 'Not set', session: 'Not set', error: '' };
  try {
    const cookie = document.cookie.split(';').map(v => v.trim()).find(v => v.startsWith(`${COOKIE_NAME}=`))?.slice(COOKIE_NAME.length + 1);
    result.cookie = valid(cookie) ? cookie : 'Not set';
    const local = window.localStorage.getItem(PREFERENCE_KEY); result.local = valid(local) ? local : 'Not set';
    const session = window.sessionStorage.getItem(PREFERENCE_KEY); result.session = valid(session) ? session : 'Not set';
  } catch { result.error = 'Browser preference storage is unavailable. No credentials are needed for this exercise.'; }
  return result;
}
export function savePracticePreference(kind, value) {
  if (!valid(value)) throw new Error('Choose comfortable or compact.');
  if (kind === 'cookie') { document.cookie = `${COOKIE_NAME}=${value}; Max-Age=3600; ${attrs()}`; if (readPracticePreferences().cookie !== value) throw new Error('Demo cookie was blocked.'); }
  else if (kind === 'local') window.localStorage.setItem(PREFERENCE_KEY, value);
  else if (kind === 'session') window.sessionStorage.setItem(PREFERENCE_KEY, value);
  else throw new Error('Unsupported practice storage.');
}
export function clearPracticePreferences() {
  // Remove only our namespaced preference, never all browser storage or the API's authentication cookie.
  document.cookie = `${COOKIE_NAME}=; Max-Age=0; ${attrs()}`;
  window.localStorage.removeItem(PREFERENCE_KEY); window.sessionStorage.removeItem(PREFERENCE_KEY);
}
export function usePracticePreferences() {
  const [saved, setSaved] = useState(readPracticePreferences); const [message, setMessage] = useState('');
  function run(operation, notice) {
    setMessage(''); try { operation(); const next = readPracticePreferences(); setSaved(next); if (!next.error) setMessage(notice); }
    catch { setSaved(current => ({ ...current, error: 'Preference operation was blocked or unavailable. Retry after checking browser settings.' })); }
  }
  return { saved, message, save: (kind, value) => run(() => savePracticePreference(kind, value), 'Non-sensitive preference saved.'), refresh: () => run(() => {}, 'Saved preferences read.'), clear: () => run(clearPracticePreferences, 'Only learning preferences cleared.') };
}
export default function StorageExamples() {
  const [density, setDensity] = useState('comfortable'); const { saved, message, save, refresh, clear } = usePracticePreferences();
  return <section className="panel learning-stack"><h2>Cookies, localStorage and sessionStorage</h2><p>This example stores only a whitelisted comfortable/compact preference. Never enter credentials or tokens. The real JWT remains in its server-set HttpOnly cookie, outside this example.</p><label>Practice density<select value={density} onChange={e => setDensity(e.target.value)}><option>comfortable</option><option>compact</option></select></label><div className="record-nav"><button type="button" onClick={() => save('cookie', density)}>Save demo cookie</button><button type="button" onClick={() => save('local', density)}>Save local preference</button><button type="button" onClick={() => save('session', density)}>Save tab preference</button><button type="button" onClick={refresh}>Read saved preferences</button><button type="button" onClick={clear}>Clear learning preferences</button></div>{saved.error && <p role="alert">{saved.error}</p>}{message && <p role="status">{message}</p>}<table><caption>Non-sensitive practice preferences</caption><thead><tr><th scope="col">Storage</th><th scope="col">Saved value</th><th scope="col">Lifetime / scope</th></tr></thead><tbody><tr><th scope="row">JavaScript-visible demo cookie</th><td>{saved.cookie}</td><td>One hour, /learning path; sent on matching requests. This cookie cannot be HttpOnly because JavaScript creates it.</td></tr><tr><th scope="row">localStorage</th><td>{saved.local}</td><td>Origin scoped; persists until removal/eviction, generally shared across same-origin tabs.</td></tr><tr><th scope="row">sessionStorage</th><td>{saved.session}</td><td>Origin and tab scoped; survives reload; browser restore/opener behavior may affect lifetime/copying.</td></tr></tbody></table><p>Both Web Storage APIs and this demo cookie are JavaScript-readable and vulnerable to injected scripts. HttpOnly prevents direct cookie reads, not malicious requests. Cookie authentication still needs CSRF protection. The demo cookie path is not an XSS security boundary.</p></section>;
}
