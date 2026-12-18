import { Component, useState } from 'react';
export function PracticeValue({ render }) {
  const [count, setCount] = useState(0);
  return render({ practiceCount: count, advancePractice: () => setCount(n => n + 1) });
}
export class ClassPracticeValue extends Component {
  state = { count: 0 };
  render() { return this.props.render({ practiceCount: this.state.count, advancePractice: () => this.setState(state => ({ count: state.count + 1 })) }); }
}
export function withPracticeCounter(Wrapped) {
  function WithPracticeCounter(props) {
    const [count, setCount] = useState(0);
    return <Wrapped {...props} practiceCount={count} advancePractice={() => setCount(n => n + 1)} />;
  }
  WithPracticeCounter.displayName = `withPracticeCounter(${Wrapped.displayName || Wrapped.name || 'Component'})`;
  return WithPracticeCounter;
}
export class ClassReadout extends Component {
  render() { const { label, practiceCount, advancePractice } = this.props; return <article><h3>{label}</h3><output aria-label={`${label} count`}>{practiceCount}</output><button type="button" onClick={advancePractice}>Advance {label}</button></article>; }
}
export function FunctionalReadout({ label, practiceCount, advancePractice }) {
  return <article><h3>{label}</h3><output aria-label={`${label} count`}>{practiceCount}</output><button type="button" onClick={advancePractice}>Advance {label}</button></article>;
}
export class ClassRenderPropsExample extends Component {
  render() { return <ClassPracticeValue render={values => <ClassReadout label="Class render prop" {...values} />} />; }
}
export function FunctionalRenderPropsExample() { return <PracticeValue render={values => <FunctionalReadout label="Function render prop" {...values} />} />; }
// Construct wrappers once, not during render (which would replace component identity/state).
export const ClassHOCExample = withPracticeCounter(ClassReadout);
export const FunctionalHOCExample = withPracticeCounter(FunctionalReadout);
export default function CompositionExamples() {
  return <section className="panel learning-stack"><h2>Render props and higher-order components</h2><p>Isolated class/function comparisons. A render prop passes a function to a state owner; an HOC returns a component that injects behavior. Each example owns its own counter.</p><div className="learning-grid"><ClassRenderPropsExample /><FunctionalRenderPropsExample /><ClassHOCExample label="Class HOC" /><FunctionalHOCExample label="Function HOC" /></div><p>Injected practiceCount/advancePractice names belong to the HOC contract. Neither pattern grants permissions or contacts the API. Prefer hooks/composition for ordinary new business components; classes here satisfy the learning comparison.</p></section>;
}

