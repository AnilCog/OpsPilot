import { Component, useState } from 'react';
export class PracticeErrorBoundary extends Component {
  state = { failed: false };
  static getDerivedStateFromError() { return { failed: true }; }
  render() { return this.state.failed ? <section><p role="alert">Intentional practice render failure was caught.</p><button type="button" onClick={() => { this.props.onReset(); this.setState({ failed: false }); }}>Reset practice preview</button></section> : this.props.children; }
}
function PracticePreview({ fail }) { if (fail) throw new Error('Intentional learning preview failure'); return <p>Practice preview is healthy.</p>; }
export default function DebugExamples() {
  const [fail, setFail] = useState(false); const [response, setResponse] = useState('200'); const [loading, setLoading] = useState(false); const [result, setResult] = useState(null);
  async function runSimulation() {
    // Set a DevTools breakpoint here. No API is contacted and the real session is not changed.
    setLoading(true); setResult(null); const requestedStatus = response;
    await Promise.resolve();
    setResult({ status: requestedStatus, message: requestedStatus === '200' ? 'Simulated preview succeeded.' : `Simulated ${requestedStatus}: inspect status, input and state. Real authentication is unchanged.` }); setLoading(false);
  }
  return <section className="panel learning-stack"><h2>Debugging practice</h2><p>Use DevTools Sources breakpoints, Network and React Developer Tools. These deterministic failures affect only the practice panel; they never bypass or alter real authorization.</p><button type="button" onClick={() => setFail(true)}>Trigger practice render error</button><PracticeErrorBoundary onReset={() => setFail(false)}><PracticePreview fail={fail} /></PracticeErrorBoundary><label>Simulated response<select value={response} onChange={e => setResponse(e.target.value)}>{['200', '400', '401', '403', '500'].map(value => <option key={value}>{value}</option>)}</select></label><button type="button" disabled={loading} onClick={runSimulation}>Run response simulation</button>{loading && <p role="status">Running simulation…</p>}{result && <p role={result.status === '200' ? 'status' : 'alert'}>{result.message}</p>}<p>Real route/HTTP failures remain covered by existing authentication and API tests. Error boundaries catch descendant render errors, not event-handler or arbitrary async exceptions; this async exercise handles its result explicitly.</p></section>;
}

