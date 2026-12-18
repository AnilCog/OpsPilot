import { memo, PureComponent, useMemo, useState } from 'react';
import { PracticeReadout } from './PracticeReadout';
export class PurePracticeCard extends PureComponent {
  render() { return <PracticeReadout label="PureComponent class" card={this.props.card} />; }
}
export const MemoPracticeCard = memo(function MemoPracticeCard({ card }) { return <PracticeReadout label="React.memo function" card={card} />; });
export default function MemoExamples() {
  const [counter, setCounter] = useState(0); const [ready, setReady] = useState(false); const [fresh, setFresh] = useState(false);
  const stableCard = useMemo(() => ({ title: 'Practice review', status: ready ? 'Ready' : 'Draft' }), [ready]);
  const card = fresh ? { ...stableCard } : stableCard;
  return <section className="panel learning-stack"><h2>Shallow comparison and immutable props</h2><p>These small cards are teaching samples, not a measured application bottleneck. Use React DevTools Profiler to compare updates; development StrictMode may invoke render more than once.</p><p>Unrelated parent counter: {counter}</p><button type="button" onClick={() => setCounter(n => n + 1)}>Update unrelated parent state</button><button type="button" onClick={() => setReady(v => !v)}>Change immutable card status</button><label><input type="checkbox" checked={fresh} onChange={e => setFresh(e.target.checked)} />Pass fresh object props</label><div className="learning-grid"><PurePracticeCard card={card} /><MemoPracticeCard card={card} /></div><p>PureComponent shallowly compares props/state; memo shallowly compares props. Fresh objects defeat both comparisons. Immutable changed data updates both; never mutate a stable object to hide changes. Local state/context can still cause updates, and memo is an optimization rather than a correctness guarantee.</p></section>;
}
