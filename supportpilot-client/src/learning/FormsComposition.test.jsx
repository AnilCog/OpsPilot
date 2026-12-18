// @vitest-environment jsdom
import { afterEach, expect, test } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom/vitest';
import { createRef } from 'react';
import FormsAndRefs, { FragmentSummary, PracticeInput } from './FormsAndRefs';
import CompositionExamples from './CompositionExamples';
afterEach(cleanup);
test('controlled preview follows state and whitespace validation focuses the forwarded input', async () => {
 render(<FormsAndRefs />);const input=screen.getByLabelText('Controlled practice title');await userEvent.type(input,'   ');await userEvent.click(screen.getByRole('button',{name:'Submit controlled preview'}));expect(screen.getByRole('alert')).toHaveTextContent('3–80');expect(input).toHaveFocus();await userEvent.clear(input);await userEvent.type(input,'Release checklist');expect(screen.getByText('Live state: Release checklist')).toBeInTheDocument();await userEvent.click(screen.getByRole('button',{name:'Submit controlled preview'}));expect(screen.getByText('Controlled preview: Release checklist')).toBeInTheDocument();
});
test('uncontrolled form reads FormData only on submit and native reset restores defaultValue',async()=>{
 render(<FormsAndRefs/>);const input=screen.getByLabelText('Uncontrolled practice title');await userEvent.clear(input);await userEvent.type(input,'New evidence');expect(screen.queryByText('Uncontrolled preview: New evidence')).not.toBeInTheDocument();await userEvent.click(screen.getByRole('button',{name:'Submit uncontrolled preview'}));expect(screen.getByText('Uncontrolled preview: New evidence')).toBeInTheDocument();await userEvent.click(screen.getByRole('button',{name:'Reset uncontrolled form'}));expect(input).toHaveValue('Review evidence');expect(screen.queryByText('Uncontrolled preview: New evidence')).not.toBeInTheDocument();
});
test('custom-hook instances keep independent submissions and errors',async()=>{
 render(<FormsAndRefs/>);await userEvent.type(screen.getByLabelText('Controlled practice title'),'Controlled evidence');await userEvent.click(screen.getByRole('button',{name:'Submit controlled preview'}));await userEvent.clear(screen.getByLabelText('Uncontrolled practice title'));await userEvent.click(screen.getByRole('button',{name:'Submit uncontrolled preview'}));expect(screen.getByRole('alert')).toHaveTextContent('3–80');expect(screen.getByText('Controlled preview: Controlled evidence')).toBeInTheDocument();
});
test('forwarded ref points to the DOM input and clears when unmounted',()=>{
 const ref=createRef();const view=render(<PracticeInput ref={ref} id="forwarded-test" label="Forwarded sample" defaultValue="Evidence"/>);expect(ref.current).toBe(screen.getByLabelText('Forwarded sample'));ref.current.focus();expect(ref.current).toHaveFocus();view.unmount();expect(ref.current).toBeNull();
});
test('focus/select button safely manipulates only the existing forwarded input',async()=>{
 render(<FormsAndRefs/>);await userEvent.click(screen.getByRole('button',{name:'Focus and select forwarded input'}));const input=screen.getByLabelText('Uncontrolled practice title');expect(input).toHaveFocus();expect(input.selectionStart).toBe(0);expect(input.selectionEnd).toBe(input.value.length);
});
test('keyed fragments produce semantic siblings without wrapper nodes and retain row mapping',()=>{
 const rows=[{id:'a',label:'First',value:'A'},{id:'b',label:'Second',value:'B'}];const view=render(<FragmentSummary rows={rows}/>);const dl=screen.getAllByRole('definition')[0].parentElement;expect(dl.tagName).toBe('DL');expect([...dl.children].map(n=>n.tagName)).toEqual(['DT','DD','DT','DD']);view.rerender(<FragmentSummary rows={[rows[1],rows[0]]}/>);expect(dl.children[0]).toHaveTextContent('Second');expect(dl.children[1]).toHaveTextContent('B');
});
test.each(['Class render prop','Function render prop','Class HOC','Function HOC'])('%s owns working reusable counter behavior',async(label)=>{
 render(<CompositionExamples/>);expect(screen.getByLabelText(`${label} count`)).toHaveTextContent('0');await userEvent.click(screen.getByRole('button',{name:`Advance ${label}`}));expect(screen.getByLabelText(`${label} count`)).toHaveTextContent('1');for(const other of ['Class render prop','Function render prop','Class HOC','Function HOC'].filter(v=>v!==label))expect(screen.getByLabelText(`${other} count`)).toHaveTextContent('0');
});

