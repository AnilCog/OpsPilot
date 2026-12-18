import { Link } from 'react-router-dom';
import { useState } from 'react';
import { Provider, useDispatch, useSelector } from 'react-redux';
import { useAuth } from '../auth/AuthContext';
import FormsAndRefs from './FormsAndRefs';
import CompositionExamples from './CompositionExamples';
import MemoExamples from './MemoExamples';
import StorageExamples from './StorageExamples';
import DebugExamples from './DebugExamples';
import { createLearningStore, TOPICS, selectTopic, markPracticed, resetLearning, selectPracticeCount } from './learningStore';
import './learning.css';
export function PracticeSummary() {
  const count = useSelector(selectPracticeCount); const dispatch = useDispatch();
  return <section className="panel"><h2>Shared practice checklist</h2><p role="status">Practiced {count} of {TOPICS.length} topics</p><p>Self-reported practice only, not application verification. Redux holds only lesson selection and these flags in memory. Leaving this route resets them; API records and authentication stay in their existing hooks/context.</p><button type="button" onClick={() => dispatch(resetLearning())}>Reset practice checklist</button></section>;
}
export function TopicNavigator() {
  const selected = useSelector(state => state.learning.selected); const practiced = useSelector(state => state.learning.practiced); const dispatch = useDispatch();
  return <nav className="panel learning-topics" aria-label="React learning topics"><h2>Fourteen topics</h2><ol>{TOPICS.map((topic, index) => <li key={topic}><button type="button" aria-pressed={selected === index + 1} onClick={() => dispatch(selectTopic(index + 1))}>{index + 1}. {topic}</button><label><input type="checkbox" checked={!!practiced[index + 1]} onChange={e => dispatch(markPracticed({ id: index + 1, done: e.target.checked }))} />Practiced topic {index + 1}</label></li>)}</ol></nav>;
}
export function EnvironmentLesson() {
  return <section className="panel"><h2>Public environment configuration</h2><dl><dt>Build mode</dt><dd>{import.meta.env.MODE}</dd><dt>Public API base</dt><dd>{import.meta.env.VITE_API_BASE_URL || 'Not configured'}</dd></dl><p>Only the approved public API path and mode are displayed. VITE_ variables are compiled into downloadable JavaScript. .env.development uses the Vite proxy; .env.production needs a deployed same-origin API proxy. Changing build-time values requires a rebuild/restart.</p><p>JWT signing keys, connection strings and bootstrap credentials belong to ASP.NET server user-secrets/environment/production secret management, never VITE_ values. No secret is read by this panel.</p></section>;
}
function ProtectionLesson() {
  const { user } = useAuth();
  return <section className="panel"><h2>Protected routes and backend authorization</h2><p>Your public session role labels: {user.roles.join(', ')}.</p><p>The learning route waits for AuthProvider session restoration. FeatureRoute guards before mounting the lazy child. Direct API requests still require backend role/membership policies and CSRF on writes.</p><Link to="/admin/users">Try the Admin-only provisioning route</Link><p>As Developer/Tester/PM, expect Access denied. Do not edit roles or storage to simulate approval; the backend uses current role/membership rules. A real API401 ends the UI session;403 is an authorization failure, not a logout.</p></section>;
}
function ReduxLesson() {
  const dispatch = useDispatch(); const count = useSelector(selectPracticeCount);
  return <section className="panel"><h2>Redux Toolkit client state</h2><p>The navigator, practice summary and this panel share a route-local configureStore/createSlice store through Provider/useSelector/useDispatch. Local input drafts and server data are not duplicated in Redux.</p><p>Shared practiced count: {count}</p><button type="button" onClick={() => dispatch(markPracticed({ id: 10, done: true }))}>Mark Redux practice complete</button><p>Inspect learning/markPracticed in Redux DevTools (development only). This is a useful shared UI example, not a reason to migrate every form or fetch into a global store. The store is discarded on unmount/logout; no persistence middleware or auth data is present.</p></section>;
}
function SplittingLesson() {
  return <section className="panel"><h2>Lazy feature routes</h2><p>Feature components use React.lazy with dynamic import. The authenticated FeatureRoute supplies Suspense loading and a render/chunk error boundary. Unauthenticated or wrong-role visitors never mount the lazy feature.</p><Link to="/risks">Open the split risk feature</Link><p>In browser Network, filter JavaScript, disable cache and throttle before opening a feature. Production build assets show separate feature chunks; import failures show Reload page. A reload is necessary because lazy caches a rejected import. These are reproducible steps, not a claim a full browser walkthrough was run.</p></section>;
}
function TopicContent() {
  const selected = useSelector(state => state.learning.selected);
  let lesson;
  if (selected === 1) lesson = <EnvironmentLesson />;
  else if ([2, 3, 4, 5, 7].includes(selected)) lesson = <FormsAndRefs key={selected} />;
  else if (selected === 6) lesson = <CompositionExamples />;
  else if (selected === 8) lesson = <ProtectionLesson />;
  else if (selected === 9) lesson = <StorageExamples />;
  else if (selected === 10) lesson = <ReduxLesson />;
  else if ([11, 12].includes(selected)) lesson = <MemoExamples key={selected} />;
  else if (selected === 13) lesson = <SplittingLesson />;
  else lesson = <DebugExamples />;
  return <div className="learning-stack"><header className="panel"><h2>Topic {selected}: {TOPICS[selected - 1]}</h2><p>See docs/REACT_LEARNING_GUIDE.md for source locations, exercises, trade-offs and interview questions.</p></header>{lesson}</div>;
}
export function LearningWorkspace() {
  return <><PracticeSummary /><div className="learning-layout"><TopicNavigator /><TopicContent /></div></>;
}
export default function LearningPage() {
  const [store] = useState(createLearningStore);
  return <main className="task-page learning-page"><header className="topbar"><div><p className="eyebrow">PROJECT OPERATIONS</p><h1>React learning workspace</h1><p>Isolated practice; business modules and backend security remain authoritative.</p></div></header><div className="page-scroll" id="page-content" role="region" aria-label="React learning content" tabIndex={0}><Provider store={store}><LearningWorkspace /></Provider></div></main>;
}
