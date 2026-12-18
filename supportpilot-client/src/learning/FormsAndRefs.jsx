import { Fragment, forwardRef, useRef, useState } from 'react';
// Compatibility lesson only: React19 also accepts ref as a normal function-component prop.
export const PracticeInput = forwardRef(function PracticeInput({ id, label, ...props }, ref) {
  return <><label htmlFor={id}>{label}</label><input id={id} ref={ref} maxLength={80} {...props} /></>;
});
export function usePracticeSubmission() {
  const [result, setResult] = useState({ error: '', saved: '' });
  function submit(value) {
    const clean = value.trim();
    if (clean.length < 3 || clean.length > 80) { setResult({ error: 'Use 3–80 nonblank characters.', saved: '' }); return false; }
    setResult({ error: '', saved: clean }); return true;
  }
  return { ...result, submit, clear: () => setResult({ error: '', saved: '' }) };
}
export function FragmentSummary({ rows }) {
  return <dl aria-label="Practice form comparison">{rows.map(row => <Fragment key={row.id}><dt>{row.label}</dt><dd>{row.value || 'Nothing submitted'}</dd></Fragment>)}</dl>;
}
export default function FormsAndRefs() {
  const [controlled, setControlled] = useState('');
  const controlledRef = useRef(null); const uncontrolledRef = useRef(null); const formRef = useRef(null);
  const first = usePracticeSubmission(); const second = usePracticeSubmission();
  function submitControlled(event) { event.preventDefault(); if (!first.submit(controlled)) controlledRef.current?.focus(); }
  function submitUncontrolled(event) {
    event.preventDefault(); const value = String(new FormData(event.currentTarget).get('practiceTitle') || '');
    if (!second.submit(value)) uncontrolledRef.current?.focus();
  }
  return <section className="panel learning-stack"><h2>Forms, fragments, custom hooks and refs</h2><p>Practice-only previews; no project or task is saved. The same custom hook has two independent instances.</p>
    <div className="learning-grid"><form aria-label="Controlled practice form" onSubmit={submitControlled} noValidate><h3>Controlled value</h3><PracticeInput id="controlled-practice" label="Controlled practice title" ref={controlledRef} value={controlled} onChange={e => setControlled(e.target.value)} required minLength={3} aria-invalid={!!first.error} /><p>Live state: {controlled || 'Empty'}</p><button type="submit">Submit controlled preview</button>{first.error && <p role="alert">{first.error}</p>}{first.saved && <p role="status">Controlled preview: {first.saved}</p>}</form>
    <form ref={formRef} aria-label="Uncontrolled practice form" onSubmit={submitUncontrolled} noValidate><h3>DOM-owned value</h3><PracticeInput id="uncontrolled-practice" label="Uncontrolled practice title" name="practiceTitle" ref={uncontrolledRef} defaultValue="Review evidence" required minLength={3} aria-invalid={!!second.error} /><p>No value/onChange state binding. FormData reads the DOM at submission.</p><button type="submit">Submit uncontrolled preview</button><button type="button" onClick={() => { formRef.current?.reset(); second.clear(); }}>Reset uncontrolled form</button>{second.error && <p role="alert">{second.error}</p>}{second.saved && <p role="status">Uncontrolled preview: {second.saved}</p>}</form></div>
    <button type="button" onClick={() => { uncontrolledRef.current?.focus(); uncontrolledRef.current?.select(); }}>Focus and select forwarded input</button><p>Refs focus/select an existing input; they do not replace React state or authorization. forwardRef is isolated here to teach compatibility, not required for new React19 components.</p>
    <FragmentSummary rows={[{ id: 'controlled', label: 'Controlled submission', value: first.saved }, { id: 'uncontrolled', label: 'Uncontrolled submission', value: second.saved }]} /><p>The keyed Fragment returns sibling dt/dd elements without an extra wrapper. Short fragments cannot receive keys.</p>
  </section>;
}
