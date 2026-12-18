// @vitest-environment jsdom
import { afterEach,beforeEach,expect,test,vi } from 'vitest';
import { cleanup,render,screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom/vitest';
import MemoExamples,{PurePracticeCard} from './MemoExamples';
import { PracticeReadout } from './PracticeReadout';
vi.mock('./PracticeReadout',async importOriginal=>{const actual=await importOriginal();const observe=vi.fn(); return {PracticeReadout:Object.assign(function Readout(props){observe(props);return actual.PracticeReadout(props);},{observe})};});
beforeEach(()=>PracticeReadout.observe.mockClear());afterEach(()=>{cleanup();vi.restoreAllMocks();});
test('PureComponent and memo avoid child render work for stable props on unrelated parent updates',async()=>{
 const renderClass=vi.spyOn(PurePracticeCard.prototype,'render');render(<MemoExamples/>);expect(PracticeReadout.observe).toHaveBeenCalledTimes(2);expect(renderClass).toHaveBeenCalledTimes(1);await userEvent.click(screen.getByRole('button',{name:'Update unrelated parent state'}));expect(screen.getByText('Unrelated parent counter: 1')).toBeInTheDocument();expect(PracticeReadout.observe).toHaveBeenCalledTimes(2);expect(renderClass).toHaveBeenCalledTimes(1);
});
test('immutable changed props update both cards without hiding data changes',async()=>{
 render(<MemoExamples/>);await userEvent.click(screen.getByRole('button',{name:'Change immutable card status'}));expect(screen.getAllByText('Practice review · Ready')).toHaveLength(2);expect(PracticeReadout.observe).toHaveBeenCalledTimes(4);
});
test('fresh object identities defeat shallow memoization even with equal fields',async()=>{
 render(<MemoExamples/>);await userEvent.click(screen.getByLabelText('Pass fresh object props'));PracticeReadout.observe.mockClear();await userEvent.click(screen.getByRole('button',{name:'Update unrelated parent state'}));expect(PracticeReadout.observe).toHaveBeenCalledTimes(2);expect(screen.getAllByText('Practice review · Draft')).toHaveLength(2);
});

